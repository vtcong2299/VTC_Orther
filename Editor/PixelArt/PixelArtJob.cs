using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace Vtcong.Orther.Editor
{
    // Một lần sinh ảnh chạy nền: Claude Code CLI trả lưới JSON, HTTP trả ảnh; gọi Poll mỗi frame tới khi IsDone
    public class PixelArtJob
    {
        public bool IsDone { get; private set; }
        public string Error { get; private set; }
        public Texture2D Result { get; private set; }
        public string Raw { get; private set; }
        public readonly double StartTime = UnityEditor.EditorApplication.timeSinceStartup;

        private readonly PixelArtKind _kind;
        private Task<(int exit, string output)> _cli;
        private UnityWebRequest _web;
        private Process _process;
        private static readonly string WorkDir = Path.Combine(Path.GetTempPath(), "VtcPixelArt");

        // không nạp MCP, hook, skill, CLAUDE.md của project: bớt token đầu vào và thời gian khởi động
        private const string LeanArgs = " --strict-mcp-config --setting-sources \"\" --disable-slash-commands --no-session-persistence";

        // bắt đầu sinh theo backend trong settings
        public PixelArtJob(PixelArtKind kind, string subject, string slot, string variant, string refImage, string baseSheet, string baseRows, PixelArtBackend backend)
        {
            _kind = kind;
            var s = PixelArtSettings.instance;
            if (backend == PixelArtBackend.ClaudeCode)
            {
                var prompt = PixelArtSheet.BuildPrompt(kind, subject, slot, variant, StageFile(refImage, "ref"), StageFile(baseSheet, "base"), baseRows, true);
                var args = "-p --output-format text --tools Read --allowedTools Read" + LeanArgs
                    + (string.IsNullOrWhiteSpace(s.claudeModel) ? "" : " --model " + s.claudeModel.Trim())
                    + (string.IsNullOrWhiteSpace(s.claudeEffort) ? "" : " --effort " + s.claudeEffort.Trim());
                _cli = Task.Run(() => RunClaude(args, prompt, s.timeoutSeconds * 1000));
                return;
            }
            if (string.IsNullOrEmpty(PixelArtSettings.ApiKey) && !string.IsNullOrEmpty(s.httpAuthHeader))
            {
                Fail("Chưa nhập API Key (VTC > Pixel Art > tab Cài đặt > Backend).");
                return;
            }
            var size = PixelArtSheet.Size(kind);
            var refBase64 = File.Exists(refImage) ? Convert.ToBase64String(File.ReadAllBytes(refImage)) : "";
            var body = s.httpBody.Replace("{prompt}", JsonEscape(PixelArtSheet.BuildPrompt(kind, subject, slot, variant, null, null, null, false)))
                .Replace("{width}", kind.width.ToString()).Replace("{height}", kind.height.ToString())
                .Replace("{sheet_width}", size.x.ToString()).Replace("{sheet_height}", size.y.ToString())
                .Replace("{ref_base64}", refBase64).Replace("{ref_data_url}", refBase64.Length > 0 ? "data:image/png;base64," + refBase64 : "");
            _web = new UnityWebRequest(s.httpUrl, "POST") { uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)), downloadHandler = new DownloadHandlerBuffer(), timeout = s.timeoutSeconds };
            _web.SetRequestHeader("Content-Type", "application/json");
            if (!string.IsNullOrEmpty(s.httpAuthHeader)) _web.SetRequestHeader(s.httpAuthHeader, s.httpAuthPrefix + PixelArtSettings.ApiKey);
            _web.SendWebRequest();
        }

        // kiểm tra tiến độ, xong thì dựng sheet
        public void Poll()
        {
            if (IsDone) return;
            if (_cli != null)
            {
                if (!_cli.IsCompleted) return;
                var (exit, output) = _cli.Result;
                Raw = output;
                if (exit != 0)
                {
                    Fail("Claude Code lỗi:\n" + output);
                    return;
                }
                Complete(() => PixelArtSheet.FromGrid(output, _kind));
                return;
            }
            if (_web == null || !_web.isDone) return;
            if (_web.result != UnityWebRequest.Result.Success)
            {
                Fail($"HTTP {_web.responseCode}: {_web.error}\n{_web.downloadHandler?.text}");
                return;
            }
            if (_web.downloadHandler is DownloadHandlerTexture)
            {
                var image = DownloadHandlerTexture.GetContent(_web);
                Complete(() => PixelArtSheet.FromImage(image, _kind, PixelArtSettings.instance.removeBackground));
                UnityEngine.Object.DestroyImmediate(image);
                _web?.Dispose();
                _web = null;
                return;
            }
            Raw = _web.downloadHandler.text;
            var value = Regex.Match(Raw, "\"" + Regex.Escape(PixelArtSettings.instance.httpImageField) + "\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
            _web.Dispose();
            _web = null;
            if (value.StartsWith("http"))
            {
                _web = UnityWebRequestTexture.GetTexture(value.Replace("\\/", "/"), true);
                _web.SendWebRequest();
                return;
            }
            if (value.Length == 0)
            {
                Fail($"Không thấy trường \"{PixelArtSettings.instance.httpImageField}\" trong kết quả:\n{Raw}");
                return;
            }
            var bytes = Convert.FromBase64String(value.Contains(",") ? value.Substring(value.IndexOf(',') + 1) : value);
            var src = new Texture2D(2, 2);
            src.LoadImage(bytes);
            Complete(() => PixelArtSheet.FromImage(src, _kind, PixelArtSettings.instance.removeBackground));
            UnityEngine.Object.DestroyImmediate(src);
        }

        // dừng tiến trình hoặc request đang chạy
        public void Cancel()
        {
            try
            {
                if (_process is { HasExited: false }) _process.Kill();
            }
            catch (InvalidOperationException) { }
            _web?.Abort();
            Fail("Đã huỷ.");
        }

        // dựng sheet, bắt lỗi định dạng
        private void Complete(Func<Texture2D> build)
        {
            try
            {
                Result = build();
                IsDone = true;
            }
            catch (Exception e)
            {
                Fail(e.Message + "\n" + Raw);
            }
        }

        // đánh dấu lỗi và dọn request
        private void Fail(string message)
        {
            Error = message;
            IsDone = true;
            _web?.Dispose();
            _web = null;
        }

        // chạy claude -p, prompt đưa qua stdin để không vướng giới hạn và dấu nháy của dòng lệnh
        private (int exit, string output) RunClaude(string args, string prompt, int timeoutMs)
        {
            try
            {
                var info = new ProcessStartInfo("claude", args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = WorkDir
                };
                info.Environment["CLAUDE_CODE_MAX_OUTPUT_TOKENS"] = "64000";
                _process = Process.Start(info);
                var stdin = new StreamWriter(_process.StandardInput.BaseStream, new UTF8Encoding(false));
                stdin.Write(prompt);
                stdin.Close();
                var err = _process.StandardError.ReadToEndAsync();
                var output = _process.StandardOutput.ReadToEndAsync();
                if (!_process.WaitForExit(timeoutMs))
                {
                    _process.Kill();
                    return (-1, $"Quá {timeoutMs / 1000}s, đã dừng.");
                }
                return (_process.ExitCode, _process.ExitCode == 0 ? output.Result : (output.Result + err.Result).Trim());
            }
            catch (Exception e)
            {
                return (-1, "Không chạy được 'claude'. Cài Claude Code và đăng nhập (claude trong terminal) trước.\n" + e.Message);
            }
        }

        // chép ảnh vào thư mục làm việc của claude (ngoài project) để Read được mà không cần quyền thêm
        private static string StageFile(string path, string name)
        {
            Directory.CreateDirectory(WorkDir);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var file = name + Path.GetExtension(path);
            File.Copy(path, Path.Combine(WorkDir, file), true);
            return file;
        }

        // thoát chuỗi để nhét vào body JSON
        private static string JsonEscape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
    }
}
