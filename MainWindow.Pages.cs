using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using HapInstallerMac.Core;
using HapInstallerMac.Ui;

namespace HapInstallerMac;

// 安装页、设备页；签名 / 账号 / 日志页在 MainWindow.Pages2.cs
public partial class MainWindow
{
    Border envDevice, envAccount, envTools, devPill;
    TextBlock appTitle, appSub, infoVersion, infoMinApi, infoAbility, infoPerms, infoPath, lastStatus, devSerial, devMode;
    Control appCard;
    TextBox txtIp, txtPort;

    Control BuildPage(string key) => key switch
    {
        "install" => BuildInstallPage(),
        "device" => BuildDevicePage(),
        "sign" => BuildSignPage(),
        "account" => BuildAccountPage(),
        _ => BuildLogPage(),
    };

    static StackPanel Page(params Control[] items)
    {
        var p = new StackPanel { Spacing = 20 };
        foreach (var i in items) if (i != null) p.Children.Add(i);
        return p;
    }

    static string T(TextBox t) => (t?.Text ?? "").Trim();

    // ---------- 安装页 ----------
    Control BuildInstallPage()
    {
        var go = Act(W.Btn("签名并安装", Icons.Bolt, "primary"));
        go.Click += (_, _) => RunSignInstall();

        // 环境检查
        envDevice = W.Pill("设备 未连接", Palette.Bad, Palette.BadBg);
        envAccount = W.Pill("账号 未登录", Palette.Warn, Palette.WarnBg);
        envTools = W.Pill("工具 0/3 可用", Palette.Bad, Palette.BadBg);
        var viewLog = W.Btn("查看日志");
        viewLog.Click += (_, _) => Navigate("log");
        var recheck = Act(W.Btn("重新检查", null, "outline"));
        recheck.Click += (_, _) => CheckDevice();
        var env = W.Card("环境检查", null, W.Row(10, viewLog, recheck), W.Row(8, envDevice, envAccount, envTools));

        // 拖放区（虚线框）
        var dash = new Avalonia.Controls.Shapes.Rectangle
        {
            Stroke = Brush.Parse("#C9D2E3"), StrokeThickness = 1.5, RadiusX = 16, RadiusY = 16,
            StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 6, 4 },
            Fill = Brush.Parse("#F8FAFF")
        };
        var tile = W.IconTile(Icons.Upload, 56, 26, Palette.Accent);
        tile.HorizontalAlignment = HorizontalAlignment.Center;
        var t1 = W.Text("把 .hap 文件拖到窗口任意位置", "h2");
        var t2 = W.Text("自动读取包名、版本和所需权限", "sub");
        var pick = Act(W.Btn("选择文件", Icons.Folder, "outline"));
        pick.Click += (_, _) => Browse();
        pick.Margin = new Thickness(0, 6, 0, 0);
        var center = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (Control c in new Control[] { tile, t1, t2, pick })
        {
            c.HorizontalAlignment = HorizontalAlignment.Center;
            if (c is TextBlock tb) tb.TextAlignment = TextAlignment.Center;
            center.Children.Add(c);
        }
        var drop = new Panel { Height = 220 };
        dropZone = drop;
        drop.Children.Add(dash);
        drop.Children.Add(center);

        // 应用信息卡片（读到 HAP 后显示）
        appTitle = W.Text("", "h2", 17);
        appSub = W.Text("", "sub");
        var titles = new StackPanel { Spacing = 3, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(appTitle);
        titles.Children.Add(appSub);
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        head.Children.Add(W.IconTile(Icons.Package, 48, 22, Palette.Indigo));
        Grid.SetColumn(titles, 1);
        head.Children.Add(titles);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,24,*"), RowDefinitions = new RowDefinitions("Auto,12,Auto") };
        void Cell(Control c, int r, int col) { Grid.SetRow(c, r); Grid.SetColumn(c, col); grid.Children.Add(c); }
        Cell(W.Info("版本", infoVersion = new TextBlock(), 80), 0, 0);
        Cell(W.Info("最低 API", infoMinApi = new TextBlock(), 80), 0, 2);
        Cell(W.Info("主 Ability", infoAbility = new TextBlock(), 80), 2, 0);
        Cell(W.Info("申请权限", infoPerms = new TextBlock(), 80), 2, 2);
        appCard = W.Card(null, null, null, head, grid, W.Info("文件", infoPath = new TextBlock(), 80));
        appCard.IsVisible = false;

        // 其他操作
        var installOnly = Act(W.Btn("仅安装", Icons.Install));
        installOnly.Click += (_, _) => RunInstallOnly();
        var launch = Act(W.Btn("启动", Icons.Play));
        launch.Click += (_, _) => RunBusy(wf.Launch);
        var uninstall = Act(W.Btn("卸载", Icons.Trash, "danger"));
        uninstall.Click += async (_, _) =>
        {
            if (wf.Info == null) { Log("请先选择 HAP 文件以获取包名"); return; }
            if (busy) { Log("正在执行上一个操作，请稍候..."); return; }
            bool yes = await ConfirmDialog.Show(this, "卸载应用",
                "确定要从手机上卸载 " + wf.Info.Bundle + " 吗？应用数据会一起删除，且无法恢复。", "卸载");
            if (yes) RunBusy(wf.Uninstall);
        };
        lastStatus = W.Text("就绪", "section");
        lastStatus.TextTrimming = TextTrimming.CharacterEllipsis;
        lastStatus.TextWrapping = TextWrapping.NoWrap;
        var actions = W.Card("其他操作", "签名并安装会自动生成密钥、证书和 Profile（需先登录华为账号）", null,
            W.Row(10, installOnly, launch, uninstall), lastStatus);

        return Page(W.PageHeader(Icons.Install, "安装应用", "拖入 HAP，一键签名并安装到鸿蒙设备", go), env, BuildProgressCard(), drop, appCard, actions);
    }

    // ---------- 设备页 ----------
    Control BuildDevicePage()
    {
        var re = Act(W.Btn("重新检测", Icons.Refresh, "primary"));
        re.Click += (_, _) => CheckDevice();

        var cur = BuildDeviceCard();

        txtIp = W.Input(s.LastIp, "例如 192.168.1.20");
        txtPort = W.Input(s.LastPort, "例如 5555");
        var conn = Act(W.Btn("连接", Icons.Wifi, "outline"));
        conn.Click += (_, _) => Tconn();
        var wifi = W.Card("无线连接", "手机和 Mac 在同一网络，并在开发者选项里打开无线调试", null,
            W.Field("IP 地址", txtIp), W.Field("端口", txtPort, conn));

        var tips = W.Card("USB 连接提示", null, null, W.Text(
            "1. 手机进入「设置 → 系统 → 开发者选项」，打开 USB 调试\n" +
            "2. 用数据线连接 Mac，手机弹窗时选择「允许」\n" +
            "3. 安装应用时保持手机解锁", "sub"));

        return Page(W.PageHeader(Icons.Device, "设备", "管理 USB / 无线连接的鸿蒙设备", re), cur, wifi, tips);
    }

    // ---------- 状态刷新 ----------
    void UpdateEnv()
    {
        if (envDevice == null) return;
        bool dev = connectedTarget != null;
        W.SetPill(envDevice, dev ? "设备 已连接" : "设备 未连接", dev ? Palette.Good : Palette.Bad, dev ? Palette.GoodBg : Palette.BadBg);
        bool acc = HuaweiHttp.LoggedIn;
        if (!acc && HuaweiHttp.Expired) W.SetPill(envAccount, "账号 已失效", Palette.Bad, Palette.BadBg);
        else W.SetPill(envAccount, acc ? "账号 已登录" : "账号 未登录", acc ? Palette.Good : Palette.Warn, acc ? Palette.GoodBg : Palette.WarnBg);
        int tools = new[] { s.JavaPath, s.HapSignTool, s.HdcPath }.Count(File.Exists);
        W.SetPill(envTools, $"工具 {tools}/3 可用", tools == 3 ? Palette.Good : Palette.Bad, tools == 3 ? Palette.GoodBg : Palette.BadBg);

        if (devPill != null)
        {
            W.SetPill(devPill, dev ? "已连接" : "未连接", dev ? Palette.Good : Palette.Bad, dev ? Palette.GoodBg : Palette.BadBg);
            UpdateSerialView();
            devMode.Text = !dev ? "—" : (connectedTarget.Contains(':') ? "无线" : "USB");
        }
        ApplyDeviceInfo();
    }

    void OnDeviceChanged(string target)
    {
        UpdateEnv();
        LoadDeviceInfo(target);
    }

    void OnLogged(string msg)
    {
        if (lastStatus != null) lastStatus.Text = "最近：" + msg.Split('\n')[^1];
    }

    // ---------- 操作 ----------
    void LoadHap(string path)
    {
        SyncFromUi();
        if (!wf.LoadHap(path)) { if (appCard != null) appCard.IsVisible = false; return; }
        var i = wf.Info;
        appTitle.Text = i.Bundle;
        appSub.Text = System.IO.Path.GetFileName(path);
        infoVersion.Text = i.VersionName + "（code " + i.VersionCode + "）";
        infoMinApi.Text = "API " + i.MinApi;
        infoAbility.Text = i.MainAbility;
        infoPerms.Text = i.Permissions.Count + " 项";
        infoPath.Text = path;
        ToolTip.SetTip(infoPath, path);
        appCard.IsVisible = true;
        SyncToUi();
    }

    async void Browse()
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择 HAP 文件",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("HAP 文件") { Patterns = new[] { "*.hap" } }, FilePickerFileTypes.All }
            });
            string p = files.Count > 0 ? files[0].TryGetLocalPath() : null;
            if (p != null) LoadHap(p);
        }
        catch (Exception ex) { Log("打开文件失败: " + ex.Message); }
    }

    void Tconn()
    {
        string ip = T(txtIp), port = T(txtPort);
        if (ip.Length == 0) { Log("请输入 IP 地址"); return; }
        string target = port.Length > 0 ? ip + ":" + port : ip;
        RunBusy(() =>
        {
            string o = Hdc.Tconn(s, target);
            Log("无线连接 " + target + " -> " + o);
            if (o.IndexOf("[Fail]", StringComparison.OrdinalIgnoreCase) < 0) { s.LastIp = ip; s.LastPort = port; s.Save(); }
            UpdateDevice(Hdc.FirstTarget(s, out _));
        });
    }
}
