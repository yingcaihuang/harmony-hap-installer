using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using HapInstallerMac.Core;
using Microsoft.Win32;

namespace HapInstallerMac.SetupWizard;

public class InstallOptions
{
    public string Dir = "";
    public bool Desktop = true, StartMenu = true, Launch = true;
}

// Windows 安装 / 卸载逻辑：只装给当前用户（%LocalAppData%\Programs + HKCU），不需要管理员权限
public static class Installer
{
    public const string AppName = "鸿蒙 HAP 安装助手";
    public const string ExeName = "HapInstaller.exe";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\HapInstaller";

    public static readonly string[] InstallSteps = { "准备", "复制程序文件", "创建快捷方式", "注册卸载信息" };
    public static readonly string[] UninstallSteps = { "关闭正在运行的程序", "删除快捷方式", "删除程序文件", "清理注册信息" };

    public static string Version
    {
        get
        {
            var v = typeof(Installer).Assembly.GetName().Version;
            return v == null ? "1.0.0" : v.Major + "." + v.Minor + "." + Math.Max(v.Build, 0);
        }
    }

    // 非 Windows 只用于截图预览，显示一个 Windows 风格的示例路径
    public static string DefaultDir => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "HapInstaller")
        : @"C:\Users\you\AppData\Local\Programs\HapInstaller";

    static string LnkName => AppName + ".lnk";
    public static string DesktopLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), LnkName);
    public static string StartMenuLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), LnkName);
    public static string SelfPath => Environment.ProcessPath ?? "";
    public static string CurrentDir => Path.GetDirectoryName(SelfPath) ?? "";

    // 要复制的就是安装程序自己（单文件 exe）；非 Windows 预览时给一个估计值
    public static long PayloadBytes => OperatingSystem.IsWindows() && File.Exists(SelfPath) ? new FileInfo(SelfPath).Length : 48L << 20;

    // 选的目录不叫 HapInstaller 时，在它下面建一个子目录，避免把文件散落到用户挑的文件夹里
    public static string NormalizeDir(string picked)
    {
        string input = (picked ?? "").Trim().Trim('"');
        if (input.Length == 0 || !Path.IsPathRooted(input)) throw new ArgumentException("安装位置无效");
        string full = Path.GetFullPath(input);
        string root = Path.GetPathRoot(full) ?? "";
        string t = full.TrimEnd('\\', '/');
        if (t.Length < root.Length) t = root;
        if (string.Equals(Path.GetFileName(t), "HapInstaller", StringComparison.OrdinalIgnoreCase)) return t;
        return Path.Combine(t, "HapInstaller");
    }

    // 已安装的版本（从卸载信息里读）；没有返回 (null, null)
    public static (string Dir, string Version) Existing()
    {
        if (!OperatingSystem.IsWindows()) return (null, null);
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(UninstallKey);
            if (k == null) return (null, null);
            string dir = k.GetValue("InstallLocation") as string;
            if (string.IsNullOrEmpty(dir) || !File.Exists(Path.Combine(dir, ExeName))) return (null, null);
            return (dir, k.GetValue("DisplayVersion") as string);
        }
        catch { return (null, null); }
    }

    // progress(步骤序号, 步骤内进度 0~1, 说明)；出错直接抛异常，非致命问题写进 warnings
    public static void Install(InstallOptions o, Action<int, double, string> progress, List<string> warnings)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("安装程序只能在 Windows 上运行");
        string dir = o.Dir, target = Path.Combine(dir, ExeName);

        progress(0, 0, "检查安装位置…");
        if (string.Equals(Path.GetFullPath(SelfPath), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("不能安装到安装程序自己所在的位置，请换一个目录");
        Directory.CreateDirectory(dir);
        progress(0, 0.5, "关闭正在运行的旧版本…");
        CloseRunning(target);

        // 先写临时文件再替换，复制到一半失败也不会留下损坏的程序
        string tmp = target + ".new";
        try
        {
            using (var src = File.OpenRead(SelfPath))
            using (var dst = File.Create(tmp))
            {
                long total = Math.Max(1, src.Length), done = 0;
                var buf = new byte[1 << 20];
                int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    dst.Write(buf, 0, n);
                    done += n;
                    progress(1, done / (double)total, "正在复制 " + ExeName + "（" + (done >> 20) + " / " + (total >> 20) + " MB）");
                }
            }
            File.Move(tmp, target, true);
        }
        catch (IOException ex)
        {
            TryDelete(tmp);
            throw new IOException("无法写入 " + target + "：" + ex.Message + "。请关闭正在运行的 HAP 安装助手后重试", ex);
        }
        catch { TryDelete(tmp); throw; }

        progress(2, 0, "创建快捷方式…");
        if (o.Desktop) TryShortcut(DesktopLnk, target, dir, warnings, "桌面"); else TryDelete(DesktopLnk);
        progress(2, 0.5, "添加到开始菜单…");
        if (o.StartMenu) TryShortcut(StartMenuLnk, target, dir, warnings, "开始菜单"); else TryDelete(StartMenuLnk);

        progress(3, 0, "写入卸载信息…");
        Register(dir, target);
        progress(3, 1, "完成");
    }

    public static void Uninstall(bool removeData, Action<int, double, string> progress, List<string> warnings)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("卸载只能在 Windows 上进行");
        string dir = CurrentDir;

        progress(0, 0, "关闭正在运行的程序…");
        CloseRunning(SelfPath);
        progress(1, 0, "删除快捷方式…");
        TryDelete(DesktopLnk);
        TryDelete(StartMenuLnk);
        progress(2, 0, "删除程序文件…");
        TryDelete(Path.Combine(dir, ExeName + ".new"));
        // 程序本身正在运行，点「完成」关闭窗口后再删（见 ScheduleSelfDelete）
        if (removeData)
        {
            progress(2, 0.5, "删除配置和签名材料…");
            try { if (Directory.Exists(Settings.AppDir)) Directory.Delete(Settings.AppDir, true); }
            catch (Exception ex) { warnings.Add("配置目录没有删干净：" + ex.Message); }
        }
        progress(3, 0, "清理注册信息…");
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); }
        catch (Exception ex) { warnings.Add("卸载信息没有删掉：" + ex.Message); }
        progress(3, 1, "完成");
    }

    // 「设置 → 应用」里的静默卸载：不弹界面，保留配置
    public static void QuietUninstall()
    {
        try { Uninstall(false, (_, _, _) => { }, new List<string>()); } catch { }
        ScheduleSelfDelete();
    }

    // 窗口关闭后删除程序本身；目录用不带 /s 的 rd，只在空了以后才删
    public static void ScheduleSelfDelete()
    {
        if (!OperatingSystem.IsWindows()) return;
        string self = SelfPath, dir = CurrentDir;
        if (!string.Equals(Path.GetFileName(self), ExeName, StringComparison.OrdinalIgnoreCase)) return;
        string cmd = "/c ping -n 3 127.0.0.1 >nul & del /f /q \"" + self + "\" & rd \"" + dir + "\"";
        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe", cmd)
            {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch { }
    }

    public static void Launch(string dir) =>
        Process.Start(new ProcessStartInfo(Path.Combine(dir, ExeName)) { UseShellExecute = true, WorkingDirectory = dir });

    // 关闭从这个路径启动的其他实例（覆盖安装 / 卸载前）
    static void CloseRunning(string exePath)
    {
        int me = Environment.ProcessId;
        string want = Path.GetFullPath(exePath);
        foreach (var p in Process.GetProcessesByName("HapInstaller"))
        {
            using (p)
            {
                try
                {
                    if (p.Id == me) continue;
                    string f = p.MainModule?.FileName;
                    if (f == null || !string.Equals(Path.GetFullPath(f), want, StringComparison.OrdinalIgnoreCase)) continue;
                    p.CloseMainWindow();
                    if (!p.WaitForExit(3000)) { p.Kill(); p.WaitForExit(3000); }
                }
                catch { }
            }
        }
    }

    // 用 PowerShell 调 WScript.Shell 建 .lnk；脚本用 -EncodedCommand 传，避免引号和中文路径的转义问题
    static void TryShortcut(string lnk, string target, string dir, List<string> warnings, string where)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lnk)!);
            static string Q(string s) => "'" + s.Replace("'", "''") + "'";
            string ps = "$s=(New-Object -ComObject WScript.Shell).CreateShortcut(" + Q(lnk) + ");" +
                        "$s.TargetPath=" + Q(target) + ";$s.WorkingDirectory=" + Q(dir) + ";" +
                        "$s.IconLocation=" + Q(target + ",0") + ";$s.Description=" + Q(AppName) + ";$s.Save()";
            RunHidden("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                Convert.ToBase64String(Encoding.Unicode.GetBytes(ps)), 20000);
            if (!File.Exists(lnk)) warnings.Add(where + "快捷方式没有创建成功");
        }
        catch (Exception ex) { warnings.Add(where + "快捷方式创建失败：" + ex.Message); }
    }

    [SupportedOSPlatform("windows")]
    static void Register(string dir, string exe)
    {
        using var k = Registry.CurrentUser.CreateSubKey(UninstallKey);
        k.SetValue("DisplayName", AppName);
        k.SetValue("DisplayVersion", Version);
        k.SetValue("Publisher", "HAP 安装助手");
        k.SetValue("DisplayIcon", exe + ",0");
        k.SetValue("InstallLocation", dir);
        k.SetValue("UninstallString", "\"" + exe + "\" --uninstall");
        k.SetValue("QuietUninstallString", "\"" + exe + "\" --uninstall --quiet");
        k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
        k.SetValue("EstimatedSize", (int)Math.Max(1, new FileInfo(exe).Length / 1024), RegistryValueKind.DWord);
        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    static int RunHidden(string exe, string args, int timeoutMs)
    {
        var psi = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        using var p = Process.Start(psi);
        if (p == null) return -1;
        _ = p.StandardOutput.ReadToEndAsync();
        _ = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return -1; }
        return p.ExitCode;
    }

    static void TryDelete(string f)
    {
        try { if (File.Exists(f)) File.Delete(f); } catch { }
    }
}
