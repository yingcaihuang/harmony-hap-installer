using System.Diagnostics;

namespace HapInstallerMac.Core;

public static class ProcessRunner
{
    // 用 ArgumentList 传参，路径里有空格或引号也不会被拆错
    public static string Run(string exe, IEnumerable<string> args, out int exitCode, int timeoutMs = 180000)
    {
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var soTask = p.StandardOutput.ReadToEndAsync();
            var seTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(true); } catch { }
                exitCode = -2;
                return "进程超时: " + Path.GetFileName(exe);
            }
            exitCode = p.ExitCode;
            return soTask.Result + seTask.Result;
        }
        catch (Exception ex)
        {
            exitCode = -1;
            return "启动进程失败: " + ex.Message;
        }
    }

    // 用系统默认程序打开网址或文件夹：Windows 走 Shell，macOS 用 open，Linux 用 xdg-open
    public static void OpenWithSystem(string target)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open")
                    { ArgumentList = { target }, UseShellExecute = false });
        }
        catch { }
    }
}
