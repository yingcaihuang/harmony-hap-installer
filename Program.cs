using Avalonia;

namespace HapInstallerMac;

internal static class Program
{
    // 自查用：--snapshot <输出前缀> [--pages install,device,...]，把各页面渲染成 PNG 后退出
    public static string SnapshotPrefix;
    // 自查/打包用：--render-icon <png 路径>，导出 1024px 应用图标后退出
    public static string IconOut;
    // 自查用：--demo-progress running|success|failed，截图时显示演示进度
    public static string DemoProgress;
    public static string[] SnapshotPages = { "install", "device", "sign", "account", "log" };

    // 启动模式：文件名含 Setup 或带 --setup 时打开安装向导；--uninstall 打开卸载向导（加 --quiet 静默卸载）
    public enum RunMode { App, Setup, Uninstall }
    public static RunMode Mode = RunMode.App;
    public static bool Demo;

    [STAThread]
    public static void Main(string[] args)
    {
        string self = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "");
        if (args.Contains("--uninstall")) Mode = RunMode.Uninstall;
        else if (args.Contains("--setup") || self.Contains("setup", StringComparison.OrdinalIgnoreCase)) Mode = RunMode.Setup;
        if (Mode == RunMode.Uninstall && args.Contains("--quiet")) { SetupWizard.Installer.QuietUninstall(); return; }

        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--snapshot") SnapshotPrefix = args[i + 1];
            if (args[i] == "--render-icon") IconOut = args[i + 1];
            if (args[i] == "--demo-progress") DemoProgress = args[i + 1];
            if (args[i] == "--pages") SnapshotPages = args[i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries);
        }
        // 演示模式：截图时自动开启，隐藏头像、昵称、用户 ID 和本机用户名路径
        Demo = args.Contains("--demo") || SnapshotPrefix != null;
        // 自查用：--callback-preview <目录>，导出登录回调页 HTML 后退出
        int cp = Array.IndexOf(args, "--callback-preview");
        if (cp >= 0 && cp < args.Length - 1)
        {
            Directory.CreateDirectory(args[cp + 1]);
            File.WriteAllText(Path.Combine(args[cp + 1], "callback_ok.html"), Core.CallbackPage.Build(true));
            File.WriteAllText(Path.Combine(args[cp + 1], "callback_fail.html"), Core.CallbackPage.Build(false));
            return;
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
