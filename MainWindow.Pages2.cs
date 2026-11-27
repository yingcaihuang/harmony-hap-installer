using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using HapInstallerMac.Core;
using HapInstallerMac.Ui;

namespace HapInstallerMac;

// 签名页、账号页、日志页
public partial class MainWindow
{
    TextBox txtStore, txtKeystore, txtCert, txtProfile, passBox, txtAlias, txtTempToken;
    ToggleSwitch autoSwitch;
    Border accPill, accCard;
    TextBlock certValid, profValid;
    TextBlock accUser, accName, accHint, sideName, sideState, toolJava, toolSign, toolHdc;
    AvatarView accAvatar, sideAvatar;
    Button loginBtn, logoutBtn;
    int avatarGen;
    CancellationTokenSource loginCts;
    Button cancelLoginBtn;

    // ---------- 签名页 ----------
    Control BuildSignPage()
    {
        var save = W.Btn("保存配置", null, "primary");
        save.Click += (_, _) => SaveCfg();

        autoSwitch = new ToggleSwitch { IsChecked = s.AutoProfile, OnContent = "", OffContent = "", VerticalAlignment = VerticalAlignment.Center };
        var auto = W.Card("自动匹配 Profile", "读取 HAP 后按包名查找 Profile；没有时自动向华为申请生成", autoSwitch);

        txtStore = W.Input(s.StoreDir);
        txtKeystore = W.Input(s.Keystore, "首次签名时自动生成 hmos.p12");
        txtCert = W.Input(s.Cert, "登录后自动下载 hmos-debug.cer");
        txtProfile = W.Input(s.Profile, "按包名自动匹配 .p7b");
        passBox = W.Input(s.KeystorePwd, "自动生成的随机密码");
        passBox.PasswordChar = '•';
        txtAlias = W.Input(s.KeyAlias);
        var open = W.Btn("打开", Icons.Folder);
        open.Click += (_, _) => OpenStoreDir();

        var pwRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,24,*") };
        var f1 = W.Field("密码", passBox);
        var f2 = W.Field("别名", txtAlias, null, 60);
        pwRow.Children.Add(f1);
        Grid.SetColumn(f2, 2);
        pwRow.Children.Add(f2);

        var files = W.Card("签名材料", "密钥只在本机生成和保存，文件仅本人可读写", W.Pill("本机独有", Palette.Good, Palette.GoodBg),
            W.Field("材料目录", txtStore, open),
            W.Field("密钥库", txtKeystore),
            W.Field("证书", txtCert),
            W.Field("Profile", txtProfile),
            pwRow);

        toolJava = new TextBlock();
        toolSign = new TextBlock();
        toolHdc = new TextBlock();
        var tools = W.Card("工具路径", "自动从 DevEco Studio 中查找", null,
            W.Info("Java", toolJava), W.Info("签名工具", toolSign), W.Info("hdc", toolHdc));
        UpdateToolInfo();

        certValid = new TextBlock();
        profValid = new TextBlock();
        var validity = W.Card("有效期", "证书或 Profile 过期后，签名并安装时会自动重新申请（需已登录）", null,
            W.Info("调试证书", certValid), W.Info("Profile", profValid));
        UpdateToolInfo();

        return Page(W.PageHeader(Icons.Shield, "签名", "密钥、证书与 Profile 配置", save), auto, files, validity, tools);
    }

    void UpdateToolInfo()
    {
        if (toolJava == null) return;
        void Set(TextBlock t, string p)
        {
            bool ok = File.Exists(p);
            t.Text = ok ? p : "未找到";
            t.Foreground = ok ? Palette.Text : Palette.Bad;
            ToolTip.SetTip(t, p);
        }
        Set(toolJava, s.JavaPath);
        Set(toolSign, s.HapSignTool);
        Set(toolHdc, s.HdcPath);

        if (certValid == null) return;
        void Valid(TextBlock t, DateTime? end, string missing)
        {
            if (end == null) { t.Text = missing; t.Foreground = Palette.Sub; return; }
            int days = (int)Math.Floor((end.Value - DateTime.Now).TotalDays);
            string d = end.Value.ToString("yyyy-MM-dd");
            if (days < 0) { t.Text = "已于 " + d + " 过期"; t.Foreground = Palette.Bad; }
            else if (days < 7) { t.Text = d + " 到期（剩 " + days + " 天）"; t.Foreground = Palette.Warn; }
            else { t.Text = d + " 到期（剩 " + days + " 天）"; t.Foreground = Palette.Good; }
        }
        Valid(certValid, CertInfo.NotAfter(s.Cert), "尚未申请（首次签名时自动申请）");
        Valid(profValid, File.Exists(s.Profile) ? ProfileInfo.Read(s.Profile)?.NotAfter : null,
            File.Exists(s.Profile) ? "无法读取有效期" : "尚未生成（读取 HAP 后按包名匹配）");
    }

    // ---------- 账号页 ----------
    Control BuildAccountPage()
    {
        var login = loginBtn = Act(W.Btn("华为账号登录", Icons.User, "primary"));
        login.Click += (_, _) => Login();
        // 登录等待回调期间显示，不登记到 Act（忙碌时也要能点）
        cancelLoginBtn = W.Btn("取消登录", null, "outline");
        cancelLoginBtn.IsVisible = false;
        cancelLoginBtn.Click += (_, _) => { loginCts?.Cancel(); Log("正在取消登录..."); };

        // 账号卡片：头像 + 昵称 + 状态
        accAvatar = new AvatarView(64);
        accName = new TextBlock { FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Palette.Text, TextTrimming = TextTrimming.CharacterEllipsis };
        accHint = W.Text("", "sub");
        var names = new StackPanel { Spacing = 6, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(accName);
        names.Children.Add(accHint);
        accPill = W.Pill("未登录", Palette.Warn, Palette.WarnBg);
        accPill.VerticalAlignment = VerticalAlignment.Top;
        var hero = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        hero.Children.Add(accAvatar);
        Grid.SetColumn(names, 1);
        hero.Children.Add(names);
        Grid.SetColumn(accPill, 2);
        hero.Children.Add(accPill);

        accUser = new TextBlock { Text = "—" };
        var import = Act(W.Btn("导入已保存账号", Icons.Refresh));
        import.Click += (_, _) => ImportSaved();
        var gen = Act(W.Btn("生成 Profile", Icons.Key));
        gen.Click += (_, _) => GenProfile();
        logoutBtn = Act(W.Btn("退出登录", null, "danger"));
        logoutBtn.Click += (_, _) => Logout();
        var status = accCard = W.Card(null, null, null, hero,
            new Border { Height = 1, Background = Palette.Line },
            W.Info("用户 ID", accUser), W.Row(10, import, gen, logoutBtn));

        txtTempToken = W.Input("", "粘贴浏览器地址栏中 tempToken= 后面的内容");
        var manual = Act(W.Btn("用 token 登录", null, "outline"));
        manual.Click += (_, _) => ManualLogin();
        var token = W.Card("手动登录", "浏览器停在 127.0.0.1 打不开时使用；也可以先关闭系统代理再重试", null,
            W.Field("tempToken", txtTempToken, manual));

        var note = W.Card("说明", null, null, W.Text(
            "登录方式与 DevEco Studio 相同：在系统浏览器中登录华为账号，回调只发送到本机 127.0.0.1。\n" +
            "令牌保存在本机材料目录的 userInfo.json 中，仅本人可读写。", "sub"));

        return Page(W.PageHeader(Icons.User, "华为账号", "登录 AppGallery Connect 以生成调试证书和 Profile", W.Row(10, cancelLoginBtn, login)), status, token, note);
    }

    // ---------- 日志页 ----------
    Control BuildLogPage()
    {
        var copy = W.Btn("复制全部", Icons.Copy);
        ToolTip.SetTip(copy, "复制全部日志到剪贴板");
        bool copying = false;
        copy.Click += async (_, _) =>
        {
            string text = logBox.Text ?? "";
            if (copying || text.Length == 0) return;
            if (!await SetClipboardText(text)) return;
            copying = true;
            var orig = copy.Content;
            SetBtnContent(copy, "已复制", Icons.Check, Palette.Good);
            await Task.Delay(1500);
            copy.Content = orig;
            copying = false;
        };
        var clear = W.Btn("清空", Icons.Trash);
        clear.Click += (_, _) => logBox.Text = "";
        var openCfg = W.Btn("打开配置目录", Icons.Folder, "outline");
        openCfg.Click += (_, _) => ProcessRunner.OpenWithSystem(Settings.AppDir);
        logBox.MinHeight = 480;
        var card = W.Card("运行日志", "令牌和 UDID 只显示前几位，可放心复制给他人排查", W.Row(10, copy, clear, openCfg), logBox);
        return Page(W.PageHeader(Icons.Terminal, "日志", "每一步操作的详细输出", null), card);
    }

    // ---------- 状态同步 ----------
    void SyncFromUi()
    {
        if (txtStore == null) return;
        string store = T(txtStore);
        if (store.Length > 0 && store != s.StoreDir)
        {
            try { Directory.CreateDirectory(store); } catch { }
            s.StoreDir = store;
            HuaweiHttp.AccountFile = System.IO.Path.Combine(store, "userInfo.json");
        }
        s.Keystore = T(txtKeystore);
        s.Cert = T(txtCert);
        s.Profile = T(txtProfile);
        s.KeystorePwd = passBox.Text ?? "";
        s.KeyAlias = T(txtAlias);
        s.AutoProfile = autoSwitch.IsChecked == true;
    }

    void SyncToUi()
    {
        if (txtStore == null) return;
        txtStore.Text = s.StoreDir;
        txtKeystore.Text = s.Keystore;
        txtCert.Text = s.Cert;
        txtProfile.Text = s.Profile;
        passBox.Text = s.KeystorePwd;
        txtAlias.Text = s.KeyAlias;
        UpdateToolInfo();
    }

    // 侧栏底部的账号卡片，点击跳到账号页
    Control BuildSideAccount()
    {
        sideAvatar = new AvatarView(38);
        sideName = new TextBlock { FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Palette.Text, TextTrimming = TextTrimming.CharacterEllipsis };
        sideState = new TextBlock { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
        var names = new StackPanel { Spacing = 2, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(sideName);
        names.Children.Add(sideState);
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        g.Children.Add(sideAvatar);
        Grid.SetColumn(names, 1);
        g.Children.Add(names);
        var b = new Button { Content = g, Padding = new Thickness(10, 8) };
        b.Classes.Add("nav");
        b.Click += (_, _) => Navigate("account");
        ToolTip.SetTip(b, "查看华为账号");
        return b;
    }

    static void SetBtnContent(Button b, string text, string icon, IBrush iconBrush) =>
        b.Content = W.Row(8, Icons.Make(icon, 15, iconBrush), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });

    void RefreshAccount()
    {
        bool on = HuaweiHttp.LoggedIn;
        bool expired = !on && HuaweiHttp.Expired;
        string nick = Program.Demo ? "演示用户" : HuaweiHttp.NickName.Length > 0 ? HuaweiHttp.NickName : "华为用户";
        if (accPill != null)
        {
            if (expired) W.SetPill(accPill, "登录已失效", Palette.Bad, Brush.Parse("#FEECEC"));
            else W.SetPill(accPill, on ? "✓ 已登录" : "未登录", on ? Palette.Good : Palette.Warn, on ? Palette.GoodBg : Palette.WarnBg);
            accName.Text = on ? nick : expired ? "登录已失效" : "尚未登录华为账号";
            accHint.Text = on ? "华为账号已登录，可以直接签名并安装"
                : expired ? "登录令牌已过期，自动刷新也失败了，请重新登录华为账号"
                : "登录后自动管理调试证书、设备和 Profile";
            accUser.Text = !on ? "—" : Program.Demo ? "1234••••••••5678" : HuaweiHttp.UserId;
            logoutBtn.IsVisible = on;
            if (on)
            {
                accCard.Background = Brush.Parse("#F5FDF8");
                accCard.BorderBrush = Brush.Parse("#BBF7D0");
            }
            else
            {
                accCard.ClearValue(Border.BackgroundProperty);
                accCard.ClearValue(Border.BorderBrushProperty);
            }
            SetBtnContent(loginBtn, on ? "切换账号" : expired ? "重新登录" : "华为账号登录", on ? Icons.Refresh : Icons.User, Brushes.White);
        }
        if (sideName != null)
        {
            sideName.Text = on ? nick : expired ? "登录已失效" : "未登录";
            sideState.Text = on ? "● 华为账号已登录" : expired ? "● 点击重新登录" : "点击登录华为账号";
            sideState.Foreground = on ? Palette.Good : expired ? Palette.Bad : Palette.Sub;
        }
        UpdateEnv();
        RefreshAvatars(on, on ? nick : null);
    }

    // 先用本地缓存显示，再在后台下载最新头像
    void RefreshAvatars(bool on, string name)
    {
        int gen = ++avatarGen;
        if (Program.Demo) { accAvatar?.Set(null, name, on); sideAvatar?.Set(null, name, on); return; } // 演示模式不显示真实头像
        string cached = on && File.Exists(HuaweiHttp.AvatarCachePath) ? HuaweiHttp.AvatarCachePath : null;
        accAvatar?.Set(cached, name, on);
        sideAvatar?.Set(cached, name, on);
        if (!on) return;
        Task.Run(() =>
        {
            string p = HuaweiHttp.EnsureAvatar();
            Dispatcher.UIThread.Post(() =>
            {
                if (gen != avatarGen || p == null) return;
                accAvatar?.Set(p, name, true);
                sideAvatar?.Set(p, name, true);
            });
        });
    }

    void Logout()
    {
        if (busy) { Log("正在执行上一个操作，请稍候..."); return; }
        HuaweiHttp.Logout();
        RefreshAccount();
        Log("已退出华为账号");
    }

    // ---------- 操作 ----------
    void Login()
    {
        if (busy) { Log("正在执行上一个操作，请稍候..."); return; }
        if (accPill != null) W.SetPill(accPill, "登录中…", Palette.Accent, Brush.Parse("#EAF2FF"));
        loginCts?.Dispose();
        var cts = loginCts = new CancellationTokenSource();
        if (cancelLoginBtn != null) cancelLoginBtn.IsVisible = true;
        RunBusy(() =>
        {
            try
            {
                Log(HuaweiAuth.Login(Log, cts.Token));
                // 登录成功后把窗口拉回前台并切到账号页
                if (HuaweiHttp.LoggedIn && !cts.IsCancellationRequested)
                    Dispatcher.UIThread.Post(() => { Activate(); Navigate("account"); });
            }
            finally
            {
                Dispatcher.UIThread.Post(() => { if (cancelLoginBtn != null) cancelLoginBtn.IsVisible = false; });
            }
        });
    }

    void ManualLogin()
    {
        string token = T(txtTempToken);
        if (token.Length == 0) { Log("请先把浏览器地址栏里的 tempToken 粘贴到输入框"); return; }
        RunBusy(() => Log(HuaweiAuth.ExchangeTempToken(token, Log)));
    }

    void ImportSaved() => RunBusy(() =>
    {
        HuaweiHttp.LoadAccount();
        if (!HuaweiHttp.LoggedIn) { Log("未找到已保存的账号（userInfo.json）"); return; }
        Log(HuaweiAuth.Refresh(Log));
    });

    void GenProfile() => RunBusy(() =>
    {
        string r = wf.AutoCreateProfile();
        Log(r.Length == 0 ? "Profile 就绪: " + s.Profile : "生成失败: " + r);
    });

    void OpenStoreDir()
    {
        string dir = T(txtStore);
        if (Directory.Exists(dir)) ProcessRunner.OpenWithSystem(dir);
        else Log("目录不存在: " + dir);
    }

    void SaveCfg()
    {
        SyncFromUi();
        s.Save();
        Log("配置已保存");
    }
}
