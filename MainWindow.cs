using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using HapInstallerMac.Core;
using HapInstallerMac.Ui;

namespace HapInstallerMac;

// 窗口框架：侧边栏 + 页面切换 + 日志 + 拖放；各页面内容在 MainWindow.Pages.cs
public partial class MainWindow : Window
{
    readonly Settings s;
    readonly Workflow wf;
    readonly TextBox logBox = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
    readonly List<Button> actionButtons = new();
    readonly Dictionary<string, Button> navButtons = new();
    readonly Dictionary<string, Control> pages = new();
    readonly ContentControl pageHost = new();
    Ellipse deviceDot;
    TextBlock deviceText;
    string connectedTarget;
    string currentPage;
    bool busy;

    record NavItem(string Key, string Title, string Icon);
    static readonly NavItem[] Nav =
    {
        new("install", "安装", Icons.Install),
        new("device", "设备", Icons.Device),
        new("sign", "签名", Icons.Shield),
        new("account", "账号", Icons.User),
        new("log", "日志", Icons.Terminal),
    };

    public MainWindow()
    {
        s = Settings.Load();
        wf = new Workflow(s, Log);
        Title = "鸿蒙 HAP 安装助手";
        Width = 1120; Height = 800; MinWidth = 960; MinHeight = 640;
        Background = Palette.Window;
        try { Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://HapInstaller/assets/icon.png"))); }
        catch { } // 没有图标资源时用系统默认
        logBox.Classes.Add("log");

        foreach (var n in Nav) pages[n.Key] = BuildPage(n.Key);
        TransparencyLevelHint = new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.None };
        Content = BuildShell();
        Opened += (_, _) => ApplyGlass();
        Navigate("install");

        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        Closing += (_, _) => { SyncFromUi(); s.Save(); };

        Log("欢迎使用鸿蒙 HAP 安装助手（macOS 版）");
        Log("配置文件: " + Settings.FilePath);
        Log("Java: " + (File.Exists(s.JavaPath) ? s.JavaPath : "未找到（需安装 DevEco Studio）"));
        Log("hap-sign-tool: " + (File.Exists(s.HapSignTool) ? s.HapSignTool : "未找到"));
        Log("hdc: " + (File.Exists(s.HdcPath) ? s.HdcPath : "未找到"));
        Log("签名材料目录: " + s.StoreDir);
        RefreshAccount();
        // 启动时在后台确认一次登录令牌是否还有效（失效会先自动刷新，刷新失败再提示重新登录）
        if (HuaweiHttp.LoggedIn && Program.SnapshotPrefix == null)
            Task.Run(() => { HuaweiCloud.CheckSession(); Dispatcher.UIThread.Post(RefreshAccount); });
        if (!Program.Demo && s.LastHap.Length > 0 && File.Exists(s.LastHap)) LoadHap(s.LastHap);
        // 启动时静默检测一次设备
        Task.Run(() => UpdateDevice(Hdc.FirstTarget(s, out _)));
    }

    // ---------- 框架布局 ----------
    Control BuildShell()
    {
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("260,*"), Margin = new Thickness(18) };
        root.Children.Add(BuildSidebar());

        var main = new Border { Margin = new Thickness(18, 0, 0, 0) };
        main.Classes.Add("panel");
        main.Child = new ScrollViewer
        {
            Content = new Border { Padding = new Thickness(36, 32), Child = pageHost },
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        Grid.SetColumn(main, 1);
        root.Children.Add(main);
        return WrapBackdrop(root);
    }

    Control BuildSidebar()
    {
        var dock = new DockPanel { LastChildFill = true };

        // 应用图标 + 名称
        var logo = W.IconTile(Icons.Bolt, 48, 24, Palette.Accent);
        logo.Background = Brush.Parse("#EAF2FF");
        logo.BorderBrush = Brush.Parse("#D6E6FF");
        var names = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        names.Children.Add(W.Text("HAP 安装助手", "h2", 16));
        names.Children.Add(W.Text("鸿蒙 · macOS", "section"));
        var brand = W.Row(0, logo, names);
        brand.Margin = new Thickness(4, 4, 0, 24);
        DockPanel.SetDock(brand, Dock.Top);
        dock.Children.Add(brand);

        // 设备状态
        deviceDot = new Ellipse { Width = 9, Height = 9, Fill = Palette.Muted, VerticalAlignment = VerticalAlignment.Center };
        deviceText = new TextBlock { Text = "检测设备中…", Foreground = Palette.Sub, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var detect = Act(W.Btn("检测"));
        detect.Padding = new Thickness(12, 5);
        detect.FontSize = 12;
        detect.Click += (_, _) => CheckDevice();
        var status = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(8, 0, 0, 20) };
        status.Children.Add(deviceDot);
        deviceText.Margin = new Thickness(10, 0, 8, 0);
        Grid.SetColumn(deviceText, 1);
        status.Children.Add(deviceText);
        Grid.SetColumn(detect, 2);
        status.Children.Add(detect);
        DockPanel.SetDock(status, Dock.Top);
        dock.Children.Add(status);

        // 底部版本信息
        var foot = new StackPanel { Spacing = 12 };
        foot.Children.Add(BuildSideAccount());
        foot.Children.Add(new Border { Height = 1, Background = Palette.Line });
        foot.Children.Add(W.Text("v1.0.0 · 支持拖入 .hap 文件", "section"));
        DockPanel.SetDock(foot, Dock.Bottom);
        dock.Children.Add(foot);

        // 导航
        var nav = new StackPanel { Spacing = 6 };
        foreach (var n in Nav)
        {
            var b = new Button();
            b.Classes.Add("nav");
            string key = n.Key;
            b.Click += (_, _) => Navigate(key);
            navButtons[key] = b;
            nav.Children.Add(b);
        }
        dock.Children.Add(nav);

        var side = new Border { Padding = new Thickness(18, 22), Child = dock };
        side.Classes.Add("panel");
        return side;
    }

    void Navigate(string key)
    {
        currentPage = key;
        foreach (var n in Nav)
        {
            var b = navButtons[n.Key];
            bool active = n.Key == key;
            b.Classes.Set("active", active);
            b.Content = W.Row(12,
                Icons.Make(n.Icon, 18, active ? Palette.Indigo : Palette.Sub),
                new TextBlock { Text = n.Title, VerticalAlignment = VerticalAlignment.Center });
        }
        pageHost.Content = pages[key];
    }

    // 需要在执行期间禁用的按钮都经过这里登记
    T Act<T>(T b) where T : Button { actionButtons.Add(b); return b; }

    // ---------- 公共行为 ----------
    void Log(string msg)
    {
        if (string.IsNullOrWhiteSpace(msg)) return;
        if (Program.Demo) msg = Anonymize(msg);
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(() => Log(msg)); return; }
        string text = (logBox.Text ?? "") + DateTime.Now.ToString("HH:mm:ss") + "  " + msg.TrimEnd() + "\n";
        // 限制日志长度，避免长时间使用后越来越卡
        if (text.Length > 200_000)
        {
            int cut = text.IndexOf('\n', text.Length - 150_000);
            if (cut > 0) text = "……（较早的日志已省略）\n" + text[(cut + 1)..];
        }
        logBox.Text = text;
        logBox.CaretIndex = logBox.Text.Length;
        OnLogged(msg.TrimEnd());
    }

    // 演示模式：把本机家目录显示成 ~
    static readonly string HomeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string Anonymize(string m) => string.IsNullOrEmpty(HomeDir) ? m : m.Replace(HomeDir, "~");

    // 耗时操作放到后台线程，期间禁用操作按钮
    // after 在按钮恢复可用后、在界面线程上执行（用于接着启动下一个操作）
    void RunBusy(Action work, Action after = null)
    {
        if (busy) { Log("正在执行上一个操作，请稍候..."); return; }
        SyncFromUi();
        busy = true;
        foreach (var b in actionButtons) b.IsEnabled = false;
        Task.Run(() =>
        {
            try { work(); }
            catch (Exception ex) { Log("出错: " + ex.Message); }
            finally
            {
                Dispatcher.UIThread.Post(() =>
                {
                    SyncToUi();
                    RefreshAccount();
                    busy = false;
                    foreach (var b in actionButtons) b.IsEnabled = true;
                    after?.Invoke();
                });
            }
        });
    }

    void UpdateDevice(string target)
    {
        Dispatcher.UIThread.Post(() =>
        {
            connectedTarget = target;
            deviceDot.Fill = target != null ? Palette.Good : Palette.Bad;
            deviceText.Text = target != null ? "设备已连接" : "设备未连接";
            deviceText.Foreground = target != null ? Palette.Text : Palette.Sub;
            ToolTip.SetTip(deviceText, target);
            OnDeviceChanged(target);
        });
    }

    void CheckDevice() => RunBusy(() =>
    {
        string t = Hdc.FirstTarget(s, out string raw);
        UpdateDevice(t);
        Log(t != null ? "已连接设备: " + t : "未检测到设备" + (raw.Length > 0 ? "（" + raw + "）" : ""));
    });

    // ---------- 拖入 .hap ----------
    static string DroppedHap(DragEventArgs e)
    {
        var files = e.DataTransfer?.TryGetFiles();
        if (files == null) return null;
        foreach (var f in files)
        {
            string p = f.TryGetLocalPath();
            if (p != null && p.EndsWith(".hap", StringComparison.OrdinalIgnoreCase)) return p;
        }
        return null;
    }

    void OnDragOver(object sender, DragEventArgs e) =>
        e.DragEffects = DroppedHap(e) != null ? DragDropEffects.Copy : DragDropEffects.None;

    void OnDrop(object sender, DragEventArgs e)
    {
        string p = DroppedHap(e);
        if (p == null) { Log("请拖入 .hap 文件"); return; }
        if (busy) { Log("正在执行上一个操作，请稍候再拖入"); return; }
        Navigate("install");
        LoadHap(p);
    }
}
