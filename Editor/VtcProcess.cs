using System.Diagnostics;

namespace Vtcong.Orther.Editor
{
    public static class VtcProcess
    {
        // Chạy lệnh ngoài và chờ xong, trả exit code (-1 nếu không chạy được) kèm toàn bộ output
        public static (int exit, string log) Run(string file, string args, string workingDir, int timeoutMs = 120000)
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8,
                    StandardErrorEncoding = System.Text.Encoding.UTF8,
                    WorkingDirectory = workingDir
                });
                var err = process.StandardError.ReadToEndAsync();
                var output = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit(timeoutMs))
                {
                    process.Kill();
                    return (-1, $"{file} quá {timeoutMs / 1000}s, đã dừng.");
                }
                return (process.ExitCode, (output.Result + err.Result).Trim());
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return (-1, $"Không chạy được '{file}'. Kiểm tra đã cài và có trong PATH chưa.");
            }
        }
    }
}
