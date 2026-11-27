using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using HapInstallerMac.Core;
using HapInstallerMac.Ui;

namespace HapInstallerMac;

// 安装进度卡片：彩虹圆环 + 步骤清单 + 彩虹进度条
public partial class MainWindow
{
    RainbowRing progRing;
    RainbowBar progBar;
    TextBlock progPct, progStepName, progTitle, progSub;
    Border progCard;
    Control dropZone;
    Button progClose;
    readonly StepState[] stepStates = new StepState[6];
    readonly Border[] stepDots = new Border[6];
    readonly TextBlock[] stepTexts = new TextBlock[6];
    bool progRunning;

    Control BuildProgressCard()
    {
        wf.StepChanged += OnWorkflowStep;

        progRing = new RainbowRing(168) { Thickness = 12 };
        progPct = new TextBlock { FontSize = 30, FontWeight = FontWeight.Bold, Foreground = Palette.Text, HorizontalAlignment = HorizontalAlignment.Center };
        progStepName = new TextBlock { FontSize = 12, Foreground = Palette.Sub, HorizontalAlignment = HorizontalAlignment.Center };
        var center = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        center.Children.Add(progPct);
        center.Children.Add(progStepName);
        var ringBox = new Panel { Width = 168, Height = 168, VerticalAlignment = VerticalAlignment.Center };
        ringBox.Children.Add(progRing);
        ringBox.Children.Add(center);

        // 两列步骤：1-3 在左，4-6 在右
        var steps = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,12,Auto,12,Auto") };
        for (int i = 0; i < 6; i++)
        {
            var num = new TextBlock { FontSize = 12, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            stepDots[i] = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Child = num };
            stepTexts[i] = new TextBlock { Text = Workflow.StepNames[i], FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            var row = W.Row(0, stepDots[i], stepTexts[i]);
            Grid.SetRow(row, (i % 3) * 2);
            Grid.SetColumn(row, i / 3);
            steps.Children.Add(row);
        }

        progBar = new RainbowBar();
        progTitle = W.Text("", "h2", 17);
        progSub = W.Text("", "sub");
        progClose = W.Btn("完成", null, "outline");
        progClose.IsVisible = false;
        progClose.Click += (_, _) => HideProgress();
        var titles = new StackPanel { Spacing = 4 };
        titles.Children.Add(progTitle);
        titles.Children.Add(progSub);
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(titles);
        Grid.SetColumn(progClose, 1);
        head.Children.Add(progClose);

        var right = new StackPanel { Spacing = 18, Margin = new Thickness(28, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(head);
        right.Children.Add(steps);
        right.Children.Add(progBar);

        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        g.Children.Add(ringBox);
        Grid.SetColumn(right, 1);
        g.Children.Add(right);

        progCard = W.Card(null, null, null, g);
        progCard.IsVisible = false;
        return progCard;
    }

    void RunSignInstall()
    {
        if (busy) { Log("正在执行上一个操作，请稍候..."); return; }
        if (wf.Info == null) { Log("请先选择 HAP 文件"); return; }
        StartProgress();
        RunBusy(() =>
        {
            bool ok = false;
            try { ok = wf.SignAndInstall(true); }
            finally { Dispatcher.UIThread.Post(() => FinishProgress(ok)); }
        });
    }

    // 仅安装：手机因没有签名 / 签名不可用而拒绝时，自动改走签名并安装
    void RunInstallOnly()
    {
        var result = InstallResult.Failed;
        RunBusy(() => result = wf.InstallOnly(), () =>
        {
            if (result != InstallResult.NeedsSign) return;
            if (wf.Info == null) { Log("无法读取安装包信息，不能自动签名"); return; }
            Log("自动改用「签名并安装」...");
            RunSignInstall();
        });
    }

    void StartProgress()
    {
        for (int i = 0; i < 6; i++) stepStates[i] = StepState.Pending;
        progRunning = true;
        progCard.IsVisible = true;
        if (dropZone != null) dropZone.IsVisible = false;
        progClose.IsVisible = false;
        progTitle.Text = "正在签名并安装";
        progSub.Text = wf.Info?.Bundle ?? "";
        RefreshProgress(null);
    }

    void OnWorkflowStep(int i, StepState st)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!progRunning || i < 0 || i >= 6) return;
            if (st == StepState.Running)
                for (int j = i + 1; j < 6; j++) stepStates[j] = StepState.Pending; // 重试时后面的步骤回到未开始
            stepStates[i] = st;
            RefreshProgress(null);
        });
    }

    void FinishProgress(bool ok)
    {
        progRunning = false;
        if (ok) for (int i = 0; i < 6; i++) stepStates[i] = StepState.Done;
        else
        {
            int run = Array.IndexOf(stepStates, StepState.Running);
            if (run >= 0) stepStates[run] = StepState.Failed;
        }
        int failed = Array.IndexOf(stepStates, StepState.Failed);
        string bundle = wf.Info?.Bundle ?? "应用";
        progTitle.Text = ok ? "安装成功" : "安装失败";
        progSub.Text = ok ? (wf.Info != null ? bundle + " 已安装到 " : "已安装到") + (devInfo?.ShortName ?? "手机")
            : HuaweiHttp.Expired ? "华为账号登录已失效，请到「账号」页重新登录"
            : (failed >= 0 ? "停在「" + Workflow.StepNames[failed] + "」，详情见日志" : "详情见日志");
        progClose.IsVisible = true;
        RefreshProgress(ok ? ProgressMode.Success : ProgressMode.Failed);
    }

    void HideProgress()
    {
        progCard.IsVisible = false;
        if (dropZone != null) dropZone.IsVisible = true;
        progRing.SetProgress(0, ProgressMode.Idle);
        progBar.SetProgress(0, ProgressMode.Idle);
    }

    void RefreshProgress(ProgressMode? final)
    {
        int done = stepStates.Count(x => x == StepState.Done);
        bool running = stepStates.Contains(StepState.Running);
        double frac = (done + (running ? 0.5 : 0)) / 6.0;
        var mode = final ?? ProgressMode.Running;
        progRing.SetProgress(frac, mode);
        progBar.SetProgress(frac, mode);

        progPct.Text = mode == ProgressMode.Success ? "100%" : (int)Math.Round(frac * 100) + "%";
        progPct.Foreground = mode == ProgressMode.Success ? Palette.Good : mode == ProgressMode.Failed ? Palette.Bad : Palette.Text;
        int cur = Array.IndexOf(stepStates, StepState.Running);
        progStepName.Text = mode == ProgressMode.Success ? "全部完成"
            : mode == ProgressMode.Failed ? "已停止"
            : cur >= 0 ? Workflow.StepNames[cur] + "…" : "准备中…";

        for (int i = 0; i < 6; i++)
        {
            var tb = (TextBlock)stepDots[i].Child;
            var t = stepTexts[i];
            t.FontWeight = FontWeight.Normal;
            switch (stepStates[i])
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

    // 自查用：显示三种演示状态（running / success / failed）
    public void ShowDemoProgress(string mode)
    {
        StartProgress();
        progSub.Text = wf.Info?.Bundle ?? "com.example.demo";
        int upto = mode == "running" ? 4 : 5;
        for (int i = 0; i < upto; i++) stepStates[i] = StepState.Done;
        if (mode == "running") { stepStates[4] = StepState.Running; RefreshProgress(null); }
        else if (mode == "failed") { stepStates[5] = StepState.Failed; FinishProgress(false); }
        else FinishProgress(true);
    }
}
