using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Threading;
using HapInstallerMac.Core;
using HapInstallerMac.Ui;

namespace HapInstallerMac;

// 设备详情卡片：型号、系统、硬件、电池
public partial class MainWindow
{
    TextBlock devName, devSub, devOs, devSw, devMem, devStorage, devScreen, devBatPct, devBatDetail;
    BatteryView devBatView;
    DeviceInfo devInfo;
    int devGen;
    bool serialShown;
    string serialShownFor;
    Button serialEye, serialCopy;
    DispatcherTimer devTimer;
    bool devRefreshing;
    ComboBox devPicker;
    Control devPickRow;
    List<string> devPickItems = new();
    bool devPickSyncing;

    Control BuildDeviceCard()
    {
        devPill = W.Pill("未连接", Palette.Bad, Palette.BadBg);
        devPill.VerticalAlignment = VerticalAlignment.Top;
        devName = new TextBlock { FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Palette.Text, TextTrimming = TextTrimming.CharacterEllipsis };
        devSub = W.Text("", "sub");
        var names = new StackPanel { Spacing = 6, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(devName);
        names.Children.Add(devSub);
        var hero = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        hero.Children.Add(W.IconTile(Icons.Device, 64, 30, Palette.Indigo));
        Grid.SetColumn(names, 1);
        hero.Children.Add(names);
        Grid.SetColumn(devPill, 2);
        hero.Children.Add(devPill);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,24,*"),
            RowDefinitions = new RowDefinitions("Auto,12,Auto,12,Auto,12,Auto")
        };
        void Cell(string label, TextBlock value, int row, int col)
        {
            var c = W.Info(label, value, 80);
            Grid.SetRow(c, row);
            Grid.SetColumn(c, col);
            grid.Children.Add(c);
        }
        Cell("系统", devOs = new TextBlock(), 0, 0);
        Cell("软件版本", devSw = new TextBlock(), 0, 2);
        Cell("内存", devMem = new TextBlock(), 2, 0);
        Cell("存储", devStorage = new TextBlock(), 2, 2);
        Cell("屏幕", devScreen = new TextBlock(), 4, 0);
        // 电池：动画图标 + 分色百分比 + 状态/温度
        devBatView = new BatteryView(40, 20) { IsVisible = false };
        devBatPct = new TextBlock { Text = "—", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = Palette.Text, VerticalAlignment = VerticalAlignment.Center };
        devBatDetail = new TextBlock { FontSize = 13, Foreground = Palette.Sub, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var batCell = W.Field("电池", W.Row(10, devBatView, devBatPct, devBatDetail), null, 80);
        Grid.SetRow(batCell, 4);
        Grid.SetColumn(batCell, 2);
        grid.Children.Add(batCell);
        // 序列号：默认遮住中间，小眼睛切换显示，旁边可复制
        devSerial = new TextBlock { Text = "—", TextWrapping = TextWrapping.NoWrap };
        devSerial.Classes.Add("value");
        serialEye = IconButton(Icons.Eye, "显示完整序列号");
        serialEye.Margin = new Thickness(6, 0, 0, 0);
        serialEye.Click += (_, _) => { serialShown = !serialShown; UpdateSerialView(); };
        serialCopy = IconButton(Icons.Copy, "复制序列号");
        serialCopy.Click += async (_, _) => await CopySerial();
        var serialCell = W.Field("序列号", W.Row(2, devSerial, serialEye, serialCopy), null, 80);
        Grid.SetRow(serialCell, 6);
        Grid.SetColumn(serialCell, 0);
        grid.Children.Add(serialCell);
        Cell("连接方式", devMode = new TextBlock(), 6, 2);

        ApplyDeviceInfo();
        StartDeviceRefresh();
        // 多台设备时显示的设备选择
        devPicker = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 38 };
        devPicker.SelectionChanged += (_, _) =>
        {
            if (devPickSyncing || busy) return;
            if (devPicker.SelectedItem is string sn && sn != connectedTarget)
            {
                Hdc.Select(sn);
                Log("切换到设备: " + sn);
                UpdateDevice(sn);
            }
        };
        devPickRow = W.Field("选择设备", devPicker, null, 80);
        devPickRow.IsVisible = false;
        return W.Card(null, null, null, hero, devPickRow, new Border { Height = 1, Background = Palette.Line }, grid);
    }

    // 后台读取设备详情；设备变化或断开时丢弃旧结果
    void LoadDeviceInfo(string target, bool quiet = false)
    {
        int gen = ++devGen;
        if (target == null) { devInfo = null; ApplyDeviceInfo(); return; }
        Task.Run(() =>
        {
            DeviceInfo i = null;
            try { i = DeviceInfo.Read(s); } catch { }
            Dispatcher.UIThread.Post(() =>
            {
                if (gen != devGen) return;
                devInfo = i;
                ApplyDeviceInfo();
                if (i != null && !quiet) Log("设备: " + i.DisplayName + "（" + i.Model + "） · " + i.OsText);
            });
        });
    }

    // 每 30 秒后台刷新一次：检测是否拔出，并更新电量等信息；执行签名/安装时跳过
    void StartDeviceRefresh()
    {
        if (devTimer != null) return;
        devTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        devTimer.Tick += (_, _) =>
        {
            if (busy || devRefreshing) return;
            devRefreshing = true;
            string prev = connectedTarget;
            Task.Run(() =>
            {
                string t = null;
                try { t = Hdc.FirstTarget(s, out _); } catch { }
                Dispatcher.UIThread.Post(() =>
                {
                    devRefreshing = false;
                    if (t != prev) UpdateDevice(t);
                    else if (t != null) LoadDeviceInfo(t, true);
                });
            });
        };
        devTimer.Start();
    }

    static Button IconButton(string icon, string tip)
    {
        var b = new Button { Content = Icons.Make(icon, 16, Palette.Sub), IsVisible = false };
        b.Classes.Add("iconBtn");
        ToolTip.SetTip(b, tip);
        return b;
    }

    // 只露出首尾几位，中间用圆点遮住
    static string MaskSerial(string sn)
    {
        if (sn.Length <= 4) return new string('•', sn.Length);
        int keep = sn.Length >= 12 ? 4 : sn.Length >= 8 ? 3 : 1;
        int hidden = sn.Length - keep * 2;
        return sn[..keep] + new string('•', Math.Min(hidden, 8)) + sn[^keep..];
    }

    void UpdateSerialView()
    {
        if (devSerial == null) return;
        string sn = connectedTarget;
        bool has = !string.IsNullOrEmpty(sn);
        if (sn != serialShownFor) { serialShown = false; serialShownFor = sn; } // 换设备后重新遮住
        devSerial.Text = !has ? "—" : serialShown ? sn : MaskSerial(sn);
        serialEye.IsVisible = has;
        serialCopy.IsVisible = has;
        serialEye.Content = Icons.Make(serialShown ? Icons.EyeOff : Icons.Eye, 16, Palette.Sub);
        ToolTip.SetTip(serialEye, serialShown ? "隐藏序列号" : "显示完整序列号");
    }

    async Task CopySerial()
    {
        string sn = connectedTarget;
        if (string.IsNullOrEmpty(sn)) return;
        try
        {
            var cb = Clipboard;
            if (cb == null) { Log("无法访问剪贴板"); return; }
            await cb.SetTextAsync(sn);
            Log("已复制序列号到剪贴板");
            serialCopy.Content = Icons.Make(Icons.Check, 16, Palette.Good);
            ToolTip.SetTip(serialCopy, "已复制");
            await Task.Delay(1500);
            serialCopy.Content = Icons.Make(Icons.Copy, 16, Palette.Sub);
            ToolTip.SetTip(serialCopy, "复制序列号");
        }
        catch (Exception ex) { Log("复制失败: " + ex.Message); }
    }

    // 复制文本到剪贴板；成功返回 true
    async Task<bool> SetClipboardText(string text)
    {
        try
        {
            var cb = Clipboard;
            if (cb == null) { Log("无法访问剪贴板"); return false; }
            await cb.SetTextAsync(text);
            return true;
        }
        catch (Exception ex) { Log("复制失败: " + ex.Message); return false; }
    }

    void SyncDevicePicker()
    {
        if (devPicker == null) return;
        var list = Hdc.Targets.ToList();
        devPickRow.IsVisible = list.Count > 1;
        devPickSyncing = true;
        if (!list.SequenceEqual(devPickItems))
        {
            devPickItems = list;
            devPicker.ItemsSource = list;
        }
        devPicker.SelectedItem = connectedTarget != null && list.Contains(connectedTarget) ? connectedTarget : null;
        devPickSyncing = false;
    }

    void ApplyDeviceInfo()
    {
        SyncDevicePicker();
        bool dev = connectedTarget != null;
        var i = dev ? devInfo : null;
        static string D(string v) => string.IsNullOrWhiteSpace(v) ? "—" : v;

        if (devName != null)
        {
            devName.Text = !dev ? "未连接设备" : (i?.DisplayName ?? "正在读取设备信息…");
            devSub.Text = !dev ? "用数据线连接手机，或在下方使用无线连接"
                : i == null ? "设备已连接"
                : string.Join(" · ", new[] { i.Brand, i.DeviceTypeText, i.Model }.Where(x => !string.IsNullOrEmpty(x)));
            devOs.Text = D(i?.OsText);
            devSw.Text = D(i?.SoftwareVersion);
            devMem.Text = D(i?.Memory);
            devStorage.Text = D(i?.Storage);
            devScreen.Text = D(i?.Screen);
            if (i != null && i.Battery >= 0)
            {
                bool chg = i.BatteryState == "充电中";
                bool full = i.BatteryState == "已充满";
                devBatView.IsVisible = true;
                devBatView.Set(i.Battery, chg, full);
                devBatPct.Text = i.Battery + "%";
                devBatPct.Foreground = BatteryView.LevelTextBrush(i.Battery);
                string state = chg ? "充电中" : full ? "已充满" : i.Battery <= 20 ? "电量低 · 未充电" : "未充电";
                devBatDetail.Text = double.IsNaN(i.TempC) ? state
                    : state + " · " + i.TempC.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "°C";
            }
            else
            {
                devBatView.IsVisible = false;
                devBatPct.Text = "—";
                devBatPct.Foreground = Palette.Text;
                devBatDetail.Text = "";
            }
            ToolTip.SetTip(devSw, i?.SoftwareVersion);
        }

        // 侧栏和安装页显示手机名
        if (dev && i != null)
        {
            deviceText.Text = i.ShortName;
            ToolTip.SetTip(deviceText, i.DisplayName + "（" + i.Model + "）");
            if (envDevice != null) W.SetPill(envDevice, "设备 " + i.ShortName, Palette.Good, Palette.GoodBg);
        }
    }
}
