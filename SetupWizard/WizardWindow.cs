using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using HapInstallerMac.Core;
using HapInstallerMac.Ui;

namespace HapInstallerMac.SetupWizard;

// Windows 安装 / 卸载向导：左侧渐变步骤栏 + 右侧玻璃面板
public class WizardWindow : Window
{
    readonly bool uninstall;
    readonly string[] railSteps, stepNames;
    readonly double[] weights;
    Border[] railDots;
    TextBlock[] railTexts;
    readonly Border pageHost = new();
    readonly StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
    readonly TextBlock footHint = new() { FontSize = 12, Foreground = Palette.Muted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly Panel backdrop;
    bool working, lastRemoveData;

    Control welcomePage, optionsPage, confirmPage, progressPage;
    TextBox dirBox;
    TextBlock spaceText, dirError;
    ToggleSwitch optDesktop, optStartMenu, optLaunch, optRemoveData;

    RainbowRing ring;
    RainbowBar bar;
    TextBlock pct, ringSub, progTitle, progDetail;
    Border[] stepDots;
    TextBlock[] stepTexts;
    StepState[] states;
    double lastOverall;

    int ProgressRail => uninstall ? 1 : 2;
    int ResultRail => uninstall ? 2 : 3;

    public WizardWindow(bool uninstall)
    {
        this.uninstall = uninstall;
        Title = uninstall ? "卸载" + Installer.AppName : Installer.AppName + " 安装向导";
        Width = 900; Height = 600; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Palette.Window;
        try { Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://HapInstaller/assets/icon.png"))); }
        catch { }
        TransparencyLevelHint = new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.None };

        railSteps = uninstall ? new[] { "确认卸载", "正在卸载", "完成" } : new[] { "欢迎", "安装选项", "正在安装", "完成" };
        stepNames = uninstall ? Installer.UninstallSteps : Installer.InstallSteps;
        weights = uninstall ? new[] { 0.2, 0.2, 0.4, 0.2 } : new[] { 0.05, 0.8, 0.08, 0.07 };

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("290,*"), Margin = new Thickness(16) };
        root.Children.Add(BuildRail());
        var main = new Border { Margin = new Thickness(16, 0, 0, 0) };
        main.Classes.Add("panel");
        var mg = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(36, 32, 32, 24) };
        mg.Children.Add(pageHost);
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 16, 0, 0) };
        bottom.Children.Add(footHint);
        Grid.SetColumn(buttons, 1);
        bottom.Children.Add(buttons);
        Grid.SetRow(bottom, 1);
        mg.Children.Add(bottom);
        main.Child = mg;
        Grid.SetColumn(main, 1);
        root.Children.Add(main);

        backdrop = Backdrop.Wrap(root);
        Content = backdrop;
        Opened += (_, _) => Backdrop.ApplyGlass(this, backdrop, Program.SnapshotPrefix != null);
        Closing += (_, e) => { if (working) e.Cancel = true; }; // 安装 / 卸载中途不允许关闭

        if (uninstall) ShowConfirm(); else ShowWelcome();
    }

    // ---------- 左侧步骤栏 ----------
    Control BuildRail()
    {
        var layers = new Panel();
        void Circle(double size, HorizontalAlignment h, VerticalAlignment v, Thickness m, double op) =>
            layers.Children.Add(new Avalonia.Controls.Shapes.Ellipse
            {
                Width = size, Height = size, HorizontalAlignment = h, VerticalAlignment = v, Margin = m,
                Fill = Brushes.White, Opacity = op, IsHitTestVisible = false
            });
        Circle(300, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, -140, -120), 0.10);
        Circle(180, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, -70, -60, 0), 0.08);
        Circle(90, HorizontalAlignment.Left, VerticalAlignment.Bottom, new Thickness(-30, 0, 0, 150), 0.06);

        var iconTile = new Border
        {
            Width = 84, Height = 84, CornerRadius = new CornerRadius(24),
            Background = Brush.Parse("#2EFFFFFF"), BorderBrush = Brush.Parse("#55FFFFFF"), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new Panel { Children = { AppIcon.Build(72) }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        var head = new StackPanel { Spacing = 6 };
        head.Children.Add(iconTile);
        head.Children.Add(new TextBlock { Text = Installer.AppName, FontSize = 21, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 14, 0, 0) });
        head.Children.Add(new TextBlock { Text = "版本 " + Installer.Version + " · Windows", FontSize = 13, Foreground = Brush.Parse("#CCFFFFFF") });

        var list = new StackPanel { Margin = new Thickness(0, 40, 0, 0) };
        railDots = new Border[railSteps.Length];
        railTexts = new TextBlock[railSteps.Length];
        for (int i = 0; i < railSteps.Length; i++)
        {
            var num = new TextBlock { FontSize = 12, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            railDots[i] = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Child = num };
            railTexts[i] = new TextBlock { Text = railSteps[i], FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            list.Children.Add(W.Row(0, railDots[i], railTexts[i]));
            if (i < railSteps.Length - 1)
                list.Children.Add(new Border
                {
                    Width = 2, Height = 18, Margin = new Thickness(12, 4, 0, 4), HorizontalAlignment = HorizontalAlignment.Left,
                    Background = Brush.Parse("#40FFFFFF"), CornerRadius = new CornerRadius(1)
                });
        }

        var foot = new TextBlock
        {
            Text = uninstall ? "手机上已安装的应用不受影响" : "只为当前用户安装 · 无需管理员权限",
            FontSize = 12, Foreground = Brush.Parse("#B3FFFFFF"), TextWrapping = TextWrapping.Wrap
        };
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"), Margin = new Thickness(28, 30, 28, 24) };
        g.Children.Add(head);
        Grid.SetRow(list, 1); g.Children.Add(list);
        Grid.SetRow(foot, 3); g.Children.Add(foot);
        layers.Children.Add(g);

        return new Border
        {
            CornerRadius = new CornerRadius(20), ClipToBounds = true, Child = layers,
            BoxShadow = BoxShadows.Parse("0 10 30 0 #333B5BDB"),
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#3B82F6"), 0),
                    new GradientStop(Color.Parse("#6366F1"), 0.55),
                    new GradientStop(Color.Parse("#8B5CF6"), 1)
                }
            }
        };
    }

    void SetRail(int idx)
    {
        for (int i = 0; i < railDots.Length; i++)
        {
            var num = (TextBlock)railDots[i].Child;
            var t = railTexts[i];
            if (i < idx)
            {
                railDots[i].Background = Brushes.White; railDots[i].BoxShadow = default;
                num.Text = "✓"; num.Foreground = Palette.Indigo;
                t.Foreground = Brushes.White; t.FontWeight = FontWeight.Normal;
            }
            else if (i == idx)
            {
                railDots[i].Background = Brushes.White; railDots[i].BoxShadow = BoxShadows.Parse("0 0 0 4 #40FFFFFF");
                num.Text = (i + 1).ToString(); num.Foreground = Palette.Indigo;
                t.Foreground = Brushes.White; t.FontWeight = FontWeight.SemiBold;
            }
            else
            {
                railDots[i].Background = Brush.Parse("#2EFFFFFF"); railDots[i].BoxShadow = default;
                num.Text = (i + 1).ToString(); num.Foreground = Brush.Parse("#CCFFFFFF");
                t.Foreground = Brush.Parse("#B3FFFFFF"); t.FontWeight = FontWeight.Normal;
            }
        }
    }

    void SetPage(Control page, int rail, string hint, params Button[] btns)
    {
        pageHost.Child = page;
        SetRail(rail);
        footHint.Text = hint ?? "";
        buttons.Children.Clear();
        foreach (var b in btns) buttons.Children.Add(b);
        // 换页时淡入
        page.Transitions = null;
        page.Opacity = 0;
        page.Transitions = new Transitions { new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(220) } };
        Dispatcher.UIThread.Post(() => page.Opacity = 1, DispatcherPriority.Background);
    }

    // ---------- 通用小组件 ----------
    static Control Header(string title, string sub)
    {
        var s = new StackPanel { Spacing = 6 };
        s.Children.Add(W.Text(title, "h1", 26));
        if (sub != null) s.Children.Add(W.Text(sub, "sub", 14));
        return s;
    }

    static Border SoftCard(Control child, Thickness pad)
    {
        var b = new Border { Child = child };
        b.Classes.Add("card");
        b.Padding = pad;
        return b;
    }

    static Control Feature(string icon, string title, string sub)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        g.Children.Add(W.IconTile(icon, 42, 19, Palette.Indigo));
        var s = new StackPanel { Spacing = 3, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        s.Children.Add(W.Text(title, "h2", 14));
        s.Children.Add(W.Text(sub, "sub", 12));
        Grid.SetColumn(s, 1);
        g.Children.Add(s);
        return SoftCard(g, new Thickness(14, 12));
    }

    static ToggleSwitch Toggle(bool on) => new() { IsChecked = on, OnContent = null, OffContent = null, MinWidth = 0 };

    static Control OptionRow(string icon, string title, string sub, ToggleSwitch t)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        g.Children.Add(W.IconTile(icon, 36, 17, Palette.Indigo));
        var s = new StackPanel { Spacing = 2, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        s.Children.Add(W.Text(title, "h2", 14));
        if (sub != null) s.Children.Add(W.Text(sub, "sub", 12));
        Grid.SetColumn(s, 1);
        g.Children.Add(s);
        t.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(t, 2);
        g.Children.Add(t);
        return g;
    }

    static Border Divider() => new() { Height = 1, Background = Brush.Parse("#EEF0F4") };

    // ---------- 安装：欢迎 ----------
    void ShowWelcome()
    {
        if (welcomePage == null)
        {
            var page = new StackPanel { Spacing = 20 };
            page.Children.Add(Header("欢迎使用", "这个向导会把「" + Installer.AppName + "」安装到你的电脑上，只要几秒钟。"));
            var feats = new StackPanel { Spacing = 10 };
            feats.Children.Add(Feature(Icons.Bolt, "一键签名并安装", "拖入 .hap，自动签名后装到鸿蒙手机"));
            feats.Children.Add(Feature(Icons.User, "自动管理签名材料", "登录华为账号后，自动申请证书、注册设备、生成 Profile"));
            feats.Children.Add(Feature(Icons.Refresh, "换手机、过期都不用管", "检测到设备变化或证书过期时自动重新生成"));
            page.Children.Add(feats);
            page.Children.Add(W.Pill("使用前需要先安装 DevEco Studio", Palette.Warn, Palette.WarnBg));
            welcomePage = page;
        }
        var cancel = W.Btn("取消");
        cancel.Click += (_, _) => Close();
        var next = W.Btn("下一步", null, "primary");
        next.Click += (_, _) => ShowOptions();
        SetPage(welcomePage, 0, "版本 " + Installer.Version, cancel, next);
    }

    // ---------- 安装：选项 ----------
    void ShowOptions()
    {
        optionsPage ??= BuildOptions();
        var back = W.Btn("上一步");
        back.Click += (_, _) => ShowWelcome();
        var go = W.Btn("安装", Icons.Install, "primary");
        go.Click += (_, _) => StartInstall();
        UpdateSpace();
        SetPage(optionsPage, 1, "安装位置之后也可以在「设置 → 应用」里卸载", back, go);
    }

    Control BuildOptions()
    {
        var existing = Installer.Existing();
        spaceText = W.Text("", "sub", 12);
        dirError = W.Text("", null, 12);
        dirError.Foreground = Palette.Bad;
        dirError.IsVisible = false;
        dirBox = W.Input(existing.Dir ?? Installer.DefaultDir);
        dirBox.TextChanged += (_, _) => { dirError.IsVisible = false; UpdateSpace(); };
        var browse = W.Btn("浏览…", Icons.Folder, "outline");
        browse.Margin = new Thickness(10, 0, 0, 0);
        browse.Click += async (_, _) => await Browse();
        var dirRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        dirRow.Children.Add(dirBox);
        Grid.SetColumn(browse, 1);
        dirRow.Children.Add(browse);

        var loc = new StackPanel { Spacing = 8 };
        loc.Children.Add(W.Text("安装位置", "h2", 14));
        loc.Children.Add(dirRow);
        loc.Children.Add(spaceText);
        loc.Children.Add(dirError);

        optDesktop = Toggle(true);
        optStartMenu = Toggle(true);
        optLaunch = Toggle(true);
        var opts = new StackPanel { Spacing = 10 };
        opts.Children.Add(OptionRow(Icons.ScreenIcon, "创建桌面快捷方式", null, optDesktop));
        opts.Children.Add(Divider());
        opts.Children.Add(OptionRow(Icons.TilesIcon, "添加到开始菜单", null, optStartMenu));
        opts.Children.Add(Divider());
        opts.Children.Add(OptionRow(Icons.Play, "安装完成后启动", null, optLaunch));

        var page = new StackPanel { Spacing = 18 };
        page.Children.Add(Header("安装选项", "选择安装位置和要创建的快捷方式"));
        if (existing.Version != null)
            page.Children.Add(W.Pill("已安装 v" + existing.Version + "，将覆盖升级，配置和签名材料会保留", Palette.Accent, Brush.Parse("#EAF2FF")));
        page.Children.Add(loc);
        page.Children.Add(SoftCard(opts, new Thickness(16, 12)));
        return page;
    }

    void UpdateSpace()
    {
        if (spaceText == null) return;
        string text = "需要约 " + Math.Max(1, Installer.PayloadBytes >> 20) + " MB";
        try
        {
            if (OperatingSystem.IsWindows())
            {
                string root = Path.GetPathRoot(Path.GetFullPath(dirBox.Text ?? ""));
                if (!string.IsNullOrEmpty(root))
                {
                    var d = new DriveInfo(root);
                    if (d.IsReady) text += " · " + root.TrimEnd('\\') + " 盘可用 " + (d.AvailableFreeSpace >> 30) + " GB";
                }
            }
        }
        catch { }
        spaceText.Text = text;
    }

    async Task Browse()
    {
        try
        {
            var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "选择安装位置", AllowMultiple = false });
            if (r.Count == 0) return;
            string p = r[0].TryGetLocalPath();
            if (!string.IsNullOrEmpty(p)) dirBox.Text = Installer.NormalizeDir(p);
        }
        catch (Exception ex) { dirError.Text = "无法选择这个位置：" + ex.Message; dirError.IsVisible = true; }
    }

    void StartInstall()
    {
        string dir;
        try { dir = Installer.NormalizeDir(dirBox.Text); }
        catch { dirError.Text = "安装位置无效，请填写完整路径，例如 C:\\Users\\你\\Apps"; dirError.IsVisible = true; return; }
        dirBox.Text = dir;
        var o = new InstallOptions
        {
            Dir = dir, Desktop = optDesktop.IsChecked == true, StartMenu = optStartMenu.IsChecked == true, Launch = optLaunch.IsChecked == true
        };
        BeginProgress("正在安装", "安装到 " + dir);
        var warnings = new List<string>();
        Task.Run(() =>
        {
            string err = null;
            try { Installer.Install(o, (s, f, d) => Dispatcher.UIThread.Post(() => OnProgress(s, f, d)), warnings); }
            catch (Exception ex) { err = ex.Message; }
            Dispatcher.UIThread.Post(async () =>
            {
                working = false;
                FinishProgress(err == null);
                await Task.Delay(900);
                ShowInstallResult(o, err, warnings);
            });
        });
    }

    void ShowInstallResult(InstallOptions o, string err, List<string> warnings)
    {
        bool ok = err == null;
        var page = new StackPanel { Spacing = 20 };
        page.Children.Add(ResultHead(ok, ok ? "安装完成" : "安装失败",
            ok ? "「" + Installer.AppName + "」已经装好，可以开始使用了。" : err));
        if (ok)
        {
            var where = new List<string>();
            if (o.Desktop) where.Add("桌面");
            if (o.StartMenu) where.Add("开始菜单");
            page.Children.Add(SoftCard(new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    W.Info("安装位置", new TextBlock { Text = o.Dir }, 84),
                    W.Info("快捷方式", new TextBlock { Text = where.Count > 0 ? string.Join("、", where) : "未创建" }, 84),
                    W.Info("卸载", new TextBlock { Text = "设置 → 应用 → 已安装的应用" }, 84)
                }
            }, new Thickness(18, 16)));
            foreach (var w in warnings) page.Children.Add(W.Pill(w, Palette.Warn, Palette.WarnBg));
            var done = W.Btn(o.Launch ? "完成并启动" : "完成", null, "primary");
            done.Click += (_, _) =>
            {
                if (o.Launch) { try { Installer.Launch(o.Dir); } catch { } }
                Close();
            };
            SetPage(page, ResultRail, "版本 " + Installer.Version, done);
        }
        else
        {
            page.Children.Add(SoftCard(W.Text("• 关闭正在运行的 HAP 安装助手后重试\n• 换一个有写入权限的安装位置\n• 确认磁盘空间足够", "sub", 13), new Thickness(18, 16)));
            var close = W.Btn("关闭");
            close.Click += (_, _) => Close();
            var retry = W.Btn("重试", Icons.Refresh, "primary");
            retry.Click += (_, _) => ShowOptions();
            SetPage(page, ResultRail, null, close, retry);
        }
    }

    // ---------- 卸载 ----------
    void ShowConfirm()
    {
        if (confirmPage == null)
        {
            string dir = OperatingSystem.IsWindows() ? Installer.CurrentDir : Installer.DefaultDir;
            optRemoveData = Toggle(false);
            var page = new StackPanel { Spacing = 20 };
            page.Children.Add(Header("卸载" + Installer.AppName, "会删除程序文件、快捷方式和卸载信息。"));
            page.Children.Add(SoftCard(new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    W.Info("安装位置", new TextBlock { Text = dir }, 84),
                    W.Info("版本", new TextBlock { Text = "v" + Installer.Version }, 84)
                }
            }, new Thickness(18, 16)));
            page.Children.Add(SoftCard(OptionRow(Icons.Trash, "同时删除配置和签名材料",
                "包括华为登录信息和本机签名密钥，删除后要重新申请调试证书", optRemoveData), new Thickness(16, 14)));
            confirmPage = page;
        }
        var cancel = W.Btn("取消");
        cancel.Click += (_, _) => Close();
        var go = W.Btn("卸载", Icons.Trash, "danger");
        go.Click += (_, _) => StartUninstall();
        SetPage(confirmPage, 0, "手机上已安装的应用不会受影响", cancel, go);
    }

    void StartUninstall()
    {
        lastRemoveData = optRemoveData.IsChecked == true;
        BeginProgress("正在卸载", "正在从这台电脑上移除");
        var warnings = new List<string>();
        bool removeData = lastRemoveData;
        Task.Run(() =>
        {
            string err = null;
            try { Installer.Uninstall(removeData, (s, f, d) => Dispatcher.UIThread.Post(() => OnProgress(s, f, d)), warnings); }
            catch (Exception ex) { err = ex.Message; }
            Dispatcher.UIThread.Post(async () =>
            {
                working = false;
                FinishProgress(err == null);
                await Task.Delay(900);
                ShowUninstallResult(err, warnings);
            });
        });
    }

    void ShowUninstallResult(string err, List<string> warnings)
    {
        bool ok = err == null;
        var page = new StackPanel { Spacing = 20 };
        page.Children.Add(ResultHead(ok, ok ? "卸载完成" : "卸载失败",
            ok ? "感谢使用。点「完成」后会删除剩下的程序文件。" : err));
        if (ok)
        {
            string removed = "程序文件、快捷方式、卸载信息" + (lastRemoveData ? "、配置和签名材料" : "");
            page.Children.Add(SoftCard(new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    W.Info("已删除", new TextBlock { Text = removed }, 84),
                    W.Info("已保留", new TextBlock { Text = lastRemoveData ? "手机上的应用" : "配置和签名材料、手机上的应用" }, 84)
                }
            }, new Thickness(18, 16)));
            foreach (var w in warnings) page.Children.Add(W.Pill(w, Palette.Warn, Palette.WarnBg));
        }
        var done = W.Btn(ok ? "完成" : "关闭", null, "primary");
        done.Click += (_, _) => { if (ok) Installer.ScheduleSelfDelete(); Close(); };
        SetPage(page, ResultRail, null, done);
    }

    // ---------- 进度 ----------
    Control ResultHead(bool ok, string title, string sub)
    {
        var r = new RainbowRing(116) { Thickness = 10 };
        r.SetProgress(ok ? 1 : Math.Max(0.3, lastOverall), ok ? ProgressMode.Success : ProgressMode.Failed);
        Control mark = ok
            ? Icons.Make(Icons.Check, 44, Palette.Good, 3)
            : new TextBlock { Text = "✕", FontSize = 38, FontWeight = FontWeight.Bold, Foreground = Palette.Bad };
        mark.HorizontalAlignment = HorizontalAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Center;
        var box = new Panel { Width = 116, Height = 116 };
        box.Children.Add(r);
        box.Children.Add(mark);

        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        g.Children.Add(box);
        var t = Header(title, sub);
        t.Margin = new Thickness(22, 0, 0, 0);
        t.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(t, 1);
        g.Children.Add(t);
        return g;
    }

    Control BuildProgress()
    {
        ring = new RainbowRing(150) { Thickness = 11 };
        pct = new TextBlock { FontSize = 28, FontWeight = FontWeight.Bold, Foreground = Palette.Text, HorizontalAlignment = HorizontalAlignment.Center };
        ringSub = new TextBlock { FontSize = 12, Foreground = Palette.Sub, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 104, TextTrimming = TextTrimming.CharacterEllipsis };
        var center = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        center.Children.Add(pct);
        center.Children.Add(ringSub);
        var ringBox = new Panel { Width = 150, Height = 150, VerticalAlignment = VerticalAlignment.Center };
        ringBox.Children.Add(ring);
        ringBox.Children.Add(center);

        int n = stepNames.Length;
        stepDots = new Border[n];
        stepTexts = new TextBlock[n];
        states = new StepState[n];
        var steps = new StackPanel { Spacing = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(32, 0, 0, 0) };
        for (int i = 0; i < n; i++)
        {
            var num = new TextBlock { FontSize = 12, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            stepDots[i] = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Child = num };
            stepTexts[i] = new TextBlock { Text = stepNames[i], FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            steps.Children.Add(W.Row(0, stepDots[i], stepTexts[i]));
        }
        var mid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        mid.Children.Add(ringBox);
        Grid.SetColumn(steps, 1);
        mid.Children.Add(steps);

        progTitle = W.Text("", "h1", 26);
        progDetail = W.Text("", "sub", 13);
        progDetail.TextWrapping = TextWrapping.NoWrap;
        progDetail.TextTrimming = TextTrimming.CharacterEllipsis;
        var head = new StackPanel { Spacing = 6 };
        head.Children.Add(progTitle);
        head.Children.Add(progDetail);

        bar = new RainbowBar();
        var page = new StackPanel { Spacing = 26 };
        page.Children.Add(head);
        page.Children.Add(mid);
        page.Children.Add(bar);
        return page;
    }

    void BeginProgress(string title, string detail)
    {
        progressPage ??= BuildProgress();
        for (int i = 0; i < states.Length; i++) states[i] = StepState.Pending;
        lastOverall = 0;
        ring.SetProgress(0, ProgressMode.Idle);
        bar.SetProgress(0, ProgressMode.Idle);
        progTitle.Text = title;
        progDetail.Text = detail;
        pct.Text = "0%";
        pct.Foreground = Palette.Text;
        ringSub.Text = "准备中…";
        RenderSteps();
        working = true;
        SetPage(progressPage, ProgressRail, "请稍候，不要关闭窗口");
    }

    void OnProgress(int step, double frac, string detail)
    {
        if (step < 0 || step >= states.Length) return;
        for (int i = 0; i < states.Length; i++)
            states[i] = i < step ? StepState.Done : i == step ? StepState.Running : StepState.Pending;
        double before = 0;
        for (int i = 0; i < step; i++) before += weights[i];
        lastOverall = Math.Clamp(before + weights[step] * Math.Clamp(frac, 0, 1), 0, 1);
        ring.SetProgress(lastOverall, ProgressMode.Running);
        bar.SetProgress(lastOverall, ProgressMode.Running);
        pct.Text = (int)Math.Round(lastOverall * 100) + "%";
        ringSub.Text = stepNames[step] + "…";
        if (!string.IsNullOrEmpty(detail)) progDetail.Text = detail;
        RenderSteps();
    }

    void FinishProgress(bool ok)
    {
        if (ok) for (int i = 0; i < states.Length; i++) states[i] = StepState.Done;
        else
        {
            int r = Array.IndexOf(states, StepState.Running);
            if (r >= 0) states[r] = StepState.Failed;
        }
        var mode = ok ? ProgressMode.Success : ProgressMode.Failed;
        ring.SetProgress(ok ? 1 : lastOverall, mode);
        bar.SetProgress(ok ? 1 : lastOverall, mode);
        pct.Text = ok ? "100%" : (int)Math.Round(lastOverall * 100) + "%";
        pct.Foreground = ok ? Palette.Good : Palette.Bad;
        ringSub.Text = ok ? "完成" : "已停止";
        RenderSteps();
    }

    void RenderSteps()
    {
        for (int i = 0; i < stepDots.Length; i++)
        {
            var tb = (TextBlock)stepDots[i].Child;
            var t = stepTexts[i];
            t.FontWeight = FontWeight.Normal;
            switch (states[i])
            {
                case StepState.Done:
                    stepDots[i].Background = Palette.Good; tb.Text = "✓"; tb.Foreground = Brushes.White; t.Foreground = Palette.Text; break;
                case StepState.Running:
                    stepDots[i].Background = Palette.Accent; tb.Text = (i + 1).ToString(); tb.Foreground = Brushes.White;
                    t.Foreground = Palette.Text; t.FontWeight = FontWeight.SemiBold; break;
                case StepState.Failed:
                    stepDots[i].Background = Palette.Bad; tb.Text = "✕"; tb.Foreground = Brushes.White;
                    t.Foreground = Palette.Bad; t.FontWeight = FontWeight.SemiBold; break;
                default:
                    stepDots[i].Background = Palette.NeutralBg; tb.Text = (i + 1).ToString(); tb.Foreground = Palette.Sub; t.Foreground = Palette.Sub; break;
            }
        }
    }

    // ---------- 截图自查 ----------
    public async Task SnapshotAsync(string prefix, string[] keys)
    {
        string[] known = uninstall ? new[] { "confirm", "removing", "removed" } : new[] { "welcome", "options", "installing", "done", "fail" };
        var list = keys.Where(k => known.Contains(k)).ToArray();
        if (list.Length == 0) list = known;
        await Task.Delay(800);
        string dir = Path.GetDirectoryName(Path.GetFullPath(prefix));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var demo = new InstallOptions { Dir = Installer.DefaultDir };
        foreach (string k in list)
        {
            switch (k)
            {
                case "welcome": ShowWelcome(); break;
                case "options": ShowOptions(); break;
                case "installing": BeginProgress("正在安装", ""); OnProgress(1, 0.62, "正在复制 HapInstaller.exe（30 / 48 MB）"); break;
                case "done": working = false; ShowInstallResult(demo, null, new List<string>()); break;
                case "fail": working = false; lastOverall = 0.3; ShowInstallResult(demo, "无法写入 HapInstaller.exe：文件正在被使用。请关闭正在运行的 HAP 安装助手后重试", new List<string>()); break;
                case "confirm": ShowConfirm(); break;
                case "removing": BeginProgress("正在卸载", ""); OnProgress(2, 0.4, "正在删除程序文件…"); break;
                case "removed": working = false; ShowUninstallResult(null, new List<string>()); break;
            }
            await Task.Delay(1400);
            if (Content is not Visual root) continue;
            double sc = Environment.GetEnvironmentVariable("HAPINST_SNAP_SCALE") == "2" ? 2 : 1;
            var size = new PixelSize((int)(root.Bounds.Width * sc), (int)(root.Bounds.Height * sc));
            using var bmp = new RenderTargetBitmap(size, new Vector(96 * sc, 96 * sc));
            bmp.Render(root);
            string file = prefix + "_" + k + ".png";
            bmp.Save(file);
            Console.WriteLine("saved " + file + " " + size);
        }
        working = false;
    }
}
