using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace HapInstallerMac.Ui;

public enum ProgressMode { Idle, Running, Success, Failed }

// 彩虹配色（首尾同色，重复平铺时无缝）
static class Rainbow
{
    static readonly string[] Hex = { "#FF6B6B", "#FFB86B", "#FFE66D", "#4ADE80", "#38BDF8", "#818CF8", "#E879F9", "#FF6B6B" };

    public static GradientStops Stops()
    {
        var s = new GradientStops();
        for (int i = 0; i < Hex.Length; i++) s.Add(new GradientStop(Color.Parse(Hex[i]), i / (double)(Hex.Length - 1)));
        return s;
    }

    public static readonly IBrush Track = Brush.Parse("#ECEEF3");
    public static readonly IBrush Green = Brush.Parse("#22C55E");
    public static readonly IBrush Red = Brush.Parse("#EF4444");
}

// 动画基类：只在显示时、且有动画需要时跑 60fps 计时器
public abstract class AnimatedProgress : Control
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    protected double Shown, Target, Phase;
    protected ProgressMode Mode = ProgressMode.Idle;
    protected double ModeTime; // 进入当前状态后的秒数（成功弹跳、失败抖动用）

    protected AnimatedProgress()
    {
        timer.Tick += (_, _) => Tick();
        AttachedToVisualTree += (_, _) => timer.Start();
        DetachedFromVisualTree += (_, _) => timer.Stop();
    }

    public void SetProgress(double fraction, ProgressMode mode)
    {
        if (mode != Mode) ModeTime = 0;
        Mode = mode;
        Target = mode == ProgressMode.Success ? 1 : Math.Clamp(fraction, 0, 1);
        if (mode == ProgressMode.Idle) Shown = Target = 0;
        if (VisualRoot != null) timer.Start();
        InvalidateVisual();
    }

    void Tick()
    {
        Shown += (Target - Shown) * 0.1;
        if (Math.Abs(Target - Shown) < 0.001) Shown = Target;
        Phase += 0.016;
        ModeTime += 0.016;
        InvalidateVisual();
        bool settled = Shown == Target && Mode != ProgressMode.Running && ModeTime > 1.2;
        if (settled || Mode == ProgressMode.Idle) timer.Stop();
    }

    // 失败时左右抖动，逐渐停下
    protected double ShakeX => Mode == ProgressMode.Failed && ModeTime < 0.6
        ? Math.Sin(ModeTime * 45) * 6 * Math.Exp(-ModeTime * 6) : 0;
}

// 彩虹进度条：填充部分彩虹流动 + 发光 + 前端光点 + 扫光
public class RainbowBar : AnimatedProgress
{
    public RainbowBar() { Height = 12; HorizontalAlignment = HorizontalAlignment.Stretch; }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height, r = h / 2;
        if (w <= 0 || h <= 0) return;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(ShakeX, 0));
        ctx.DrawRectangle(Rainbow.Track, null, new RoundedRect(new Rect(0, 0, w, h), r));
        if (Mode == ProgressMode.Idle || Shown <= 0.001) return;

        double fw = Math.Max(h, w * Shown);
        var rect = new RoundedRect(new Rect(0, 0, fw, h), r);
        IBrush fill;
        Color glow;
        if (Mode == ProgressMode.Success) { fill = Rainbow.Green; glow = Color.Parse("#7722C55E"); }
        else if (Mode == ProgressMode.Failed) { fill = Rainbow.Red; glow = Color.Parse("#77EF4444"); }
        else
        {
            // 彩虹图案宽 260px，向右流动
            double off = (Phase * 90) % 260;
            fill = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(off - 260, 0, RelativeUnit.Absolute),
                EndPoint = new RelativePoint(off, 0, RelativeUnit.Absolute),
                SpreadMethod = GradientSpreadMethod.Repeat,
                GradientStops = Rainbow.Stops()
            };
            glow = Color.Parse("#66818CF8");
        }
        ctx.DrawRectangle(fill, null, rect, new BoxShadows(new BoxShadow { Blur = 12, Color = glow }));

        if (Mode != ProgressMode.Running) return;
        // 扫光：一条白色亮带在填充区内来回扫过
        double band = 70, x = (Phase * 160) % (fw + band) - band;
        var shine = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(x, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(x + band, 0, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(Color.Parse("#00FFFFFF"), 0),
                new GradientStop(Color.Parse("#90FFFFFF"), 0.5),
                new GradientStop(Color.Parse("#00FFFFFF"), 1)
            }
        };
        ctx.DrawRectangle(shine, null, rect);
        // 前端光点，呼吸闪烁
        double pulse = 0.55 + 0.45 * Math.Sin(Phase * 6);
        using (ctx.PushOpacity(pulse))
            ctx.DrawEllipse(Brushes.White, null, new Point(fw - r, r), r * 0.55, r * 0.55);
    }
}

// 彩虹圆环：环形渐变旋转流动；成功变绿并弹一下，失败变红并抖动
public class RainbowRing : AnimatedProgress
{
    public double Thickness { get; set; } = 12;

    public RainbowRing(double size = 180) { Width = size; Height = size; }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        var c = new Point(w / 2, h / 2);
        double rad = Math.Min(w, h) / 2 - Thickness - 6;

        // 成功时整体轻微放大再回落
        double scale = Mode == ProgressMode.Success && ModeTime < 0.5 ? 1 + 0.08 * Math.Sin(ModeTime / 0.5 * Math.PI) : 1;
        using var _t = ctx.PushTransform(Matrix.CreateTranslation(-c.X, -c.Y) * Matrix.CreateScale(scale, scale)
                                          * Matrix.CreateTranslation(c.X + ShakeX, c.Y));

        ctx.DrawEllipse(null, new Pen(Rainbow.Track, Thickness), c, rad, rad);
        if (Mode == ProgressMode.Idle || Shown <= 0.001) return;

        IBrush brush = Mode switch
        {
            ProgressMode.Success => Rainbow.Green,
            ProgressMode.Failed => Rainbow.Red,
            _ => new ConicGradientBrush
            {
                Center = new RelativePoint(c.X, c.Y, RelativeUnit.Absolute),
                Angle = Phase * 140,
                GradientStops = Rainbow.Stops()
            }
        };
        double sweep = Math.Clamp(360 * Shown, 0.5, 360);
        var geo = Arc(c, rad, -90, sweep);

        // 外发光：同一条弧线，加粗加透明
        using (ctx.PushOpacity(0.22))
            ctx.DrawGeometry(null, new Pen(brush, Thickness * 2.2) { LineCap = PenLineCap.Round }, geo);
        ctx.DrawGeometry(null, new Pen(brush, Thickness) { LineCap = PenLineCap.Round }, geo);

        if (Mode == ProgressMode.Running && sweep < 359.5)
        {
            double a = (-90 + sweep) * Math.PI / 180;
            var head = new Point(c.X + rad * Math.Cos(a), c.Y + rad * Math.Sin(a));
            double pulse = 0.6 + 0.4 * Math.Sin(Phase * 6);
            using (ctx.PushOpacity(pulse))
                ctx.DrawEllipse(Brushes.White, null, head, Thickness * 0.32, Thickness * 0.32);
        }
    }

    static Geometry Arc(Point c, double r, double startDeg, double sweepDeg)
    {
        if (sweepDeg >= 359.9) return new EllipseGeometry(new Rect(c.X - r, c.Y - r, r * 2, r * 2));
        double a0 = startDeg * Math.PI / 180, a1 = (startDeg + sweepDeg) * Math.PI / 180;
        var g = new StreamGeometry();
        using (var s = g.Open())
        {
            s.BeginFigure(new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0)), false);
            s.ArcTo(new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1)), new Size(r, r), 0,
                sweepDeg > 180, SweepDirection.Clockwise);
            s.EndFigure(false);
        }
        return g;
    }
}
