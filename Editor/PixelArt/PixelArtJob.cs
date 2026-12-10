using System;
using System.Collections.Generic;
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
        public string Stats { get; private set; }
        public readonly double StartTime = UnityEditor.EditorApplication.timeSinceStartup;

        [Serializable] private class CliResult { public string result; public int duration_ms; public int num_turns; public CliUsage usage; }
        [Serializable] private class CliUsage { public int output_tokens; }

        private readonly PixelArtKind _kind;
        private readonly PixelArtContext _ctx;
        private readonly List<PixelArtAnim> _layout;
        private Task<(int exit, string output)> _cli;
        private UnityWebRequest _web;
        private Process _process;
        private static readonly string WorkDir = Path.Combine(Path.GetTempPath(), "VtcPixelArt");

        // không nạp MCP, hook, skill, CLAUDE.md của project: bớt token đầu vào và thời gian khởi động
        private const string LeanArgs = " --strict-mcp-config --setting-sources \"\" --disable-slash-commands --no-session-persistence";

        // bắt đầu sinh theo backend trong settings; ctx cấp frame đã có và frame thân gốc cho prompt và lúc dựng sheet
        public PixelArtJob(PixelArtKind kind, string subject, string slot, string variant, string refImage, string baseSheet, string baseRows, PixelArtBackend backend, PixelArtContext ctx)
        {
            _kind = kind;
            _ctx = ctx;
            _layout = PixelArtSheet.Layout(kind);
            var s = PixelArtSettings.instance;
            if (backend == PixelArtBackend.ClaudeCode)
            {
                var bodyAsText = ctx.Body != null && ctx.Body.ContainsKey(PixelArtSheet.Key(PixelArtSheet.All(kind)[0].name, 0));
                var prompt = PixelArtSheet.BuildPrompt(kind, subject, slot, variant, StageFile(refImage, "ref"), bodyAsText ? null : StageFile(baseSheet, "base"), baseRows, true, ctx);
                var args = "-p --output-format json --tools Read --allowedTools Read" + LeanArgs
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
            var size = PixelArtSheet.Size(kind, _layout);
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
                    Fail("Claude Code lỗi:\n" + Unwrap(output));
                    return;
                }
                var text = Unwrap(output);
                Complete(() => PixelArtSheet.FromGrid(text, _kind, _ctx));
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
                Complete(() => PixelArtSheet.FromImage(image, _kind, PixelArtSettings.instance.removeBackground, _ctx, _layout));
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
                _web = UnityWebRequestTexture.GetTexture(value.Replace("\\/", "/"));
                _web.SendWebRequest();
                return;
            }
            if (value.Length == 0)
            {
                Fail($"Không thấy trường \"{PixelArtSettings.instance.httpImageField}\" trong kết quả:\n{Raw}");
                return;
            }
            var data = (value.Contains(",") ? value.Substring(value.IndexOf(',') + 1) : value).Replace("\\/", "/");
            Complete(() => FromBase64(data));
        }

        // giải mã ảnh base64 rồi co về lưới sheet; dữ liệu hỏng thì ném lỗi để job dừng thay vì treo
        private Texture2D FromBase64(string data)
        {
            var src = new Texture2D(2, 2);
            try
            {
                if (!src.LoadImage(Convert.FromBase64String(data))) throw new FormatException("Trường ảnh không chứa ảnh PNG/JPG.");
                return PixelArtSheet.FromImage(src, _kind, PixelArtSettings.instance.removeBackground, _ctx, _layout);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(src);
            }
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

        // bóc câu trả lời khỏi phong bì JSON của claude -p, ghi lại thời gian và số token; không phải phong bì thì trả nguyên văn
        private string Unwrap(string output)
        {
            try
            {
                var cli = JsonUtility.FromJson<CliResult>(output);
                if (cli == null || string.IsNullOrEmpty(cli.result)) return output;
                Stats = $"{cli.duration_ms / 1000f:0}s · {cli.usage?.output_tokens ?? 0} token · {cli.num_turns} lượt · {cli.result.Length} ký tự";
                return cli.result;
            }
            catch (ArgumentException)
            {
                return output;
            }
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
