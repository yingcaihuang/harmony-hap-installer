using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace HapInstallerMac.Ui;

// 电池图标：按电量分色；数值变化平滑过渡；充电时显示闪电和流光；电量极低且未充电时闪烁
public class BatteryView : Grid
{
    static readonly IBrush Red = Brush.Parse("#EF4444"), Amber = Brush.Parse("#F59E0B"), Green = Brush.Parse("#22C55E");
    static readonly IBrush RedText = Brush.Parse("#DC2626"), AmberText = Brush.Parse("#D97706"), GreenText = Brush.Parse("#16A34A");

    public static IBrush LevelBrush(int level) => level <= 20 ? Red : level <= 50 ? Amber : Green;
    public static IBrush LevelTextBrush(int level) => level <= 20 ? RedText : level <= 50 ? AmberText : GreenText;

    readonly Border body, fill, shine;
    readonly Control bolt;
    readonly TranslateTransform shineMove = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    double shown, target;
    bool charging;
    double phase;

    public BatteryView(double width = 40, double height = 20)
    {
        Width = width;
        Height = height;
        ColumnDefinitions = new ColumnDefinitions("*,Auto");

        shine = new Border
        {
            Width = 10,
            HorizontalAlignment = HorizontalAlignment.Left,
            RenderTransform = shineMove,
            IsVisible = false,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#00FFFFFF"), 0),
                    new GradientStop(Color.Parse("#C0FFFFFF"), 0.5),
                    new GradientStop(Color.Parse("#00FFFFFF"), 1)
                }
            }
        };
        fill = new Border
        {
            Width = 0,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(3),
            ClipToBounds = true,
            Background = Green,
            Child = new Panel { Children = { shine } }
        };
        body = new Border
        {
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1.6),
            BorderBrush = Brush.Parse("#9CA3AF"),
            Padding = new Thickness(2),
            Child = fill
        };
        var cap = new Border
        {
            Width = 3,
            Height = height * 0.4,
            Margin = new Thickness(1, 0, 0, 0),
            CornerRadius = new CornerRadius(0, 2, 2, 0),
            Background = Brush.Parse("#9CA3AF"),
            VerticalAlignment = VerticalAlignment.Center
        };
        var boltPath = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(Icons.Bolt),
            Fill = Brushes.White,
            Stroke = Brush.Parse("#1F2937"),
            StrokeThickness = 1.6,
            StrokeJoin = PenLineJoin.Round
        };
        bolt = new Viewbox
        {
            Width = height * 0.8,
            Height = height * 0.8,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Child = new Canvas { Width = 24, Height = 24, Children = { boltPath } }
        };

        Children.Add(body);
        Grid.SetColumn(cap, 1);
        Children.Add(cap);
        Children.Add(bolt); // 叠在电池主体上

        timer.Tick += (_, _) => Tick();
        AttachedToVisualTree += (_, _) => { shown = 0; timer.Start(); }; // 每次进入页面都从 0 涨到当前电量
        DetachedFromVisualTree += (_, _) => timer.Stop();
    }

    public void Set(int level, bool isCharging, bool isFull)
    {
        target = Math.Clamp(level, 0, 100);
        charging = isCharging;
        fill.Background = LevelBrush((int)target);
        bolt.IsVisible = isCharging || isFull;
        shine.IsVisible = isCharging;
        if (VisualRoot != null) timer.Start();
    }

    void Tick()
    {
        double inner = body.Bounds.Width - body.BorderThickness.Left - body.BorderThickness.Right
                       - body.Padding.Left - body.Padding.Right;
        if (inner <= 0) return;

        // 缓动到目标电量
        shown += (target - shown) * 0.12;
        if (Math.Abs(target - shown) < 0.05) shown = target;
        fill.Width = shown > 0 ? Math.Max(3, inner * shown / 100.0) : 0;

        phase += 0.033;
        bool low = target > 0 && target <= 10 && !charging;
        if (charging)
        {
            // 流光从左扫到右，循环
            double travel = fill.Width + shine.Width;
            shineMove.X = travel > 0 ? (phase * 26) % travel - shine.Width : 0;
            fill.Opacity = 1;
        }
        else if (low)
        {
            fill.Opacity = 0.35 + 0.65 * (0.5 + 0.5 * Math.Cos(phase * Math.PI * 1.6));
        }
        else
        {
            fill.Opacity = 1;
            if (shown == target) timer.Stop(); // 静止时不占 CPU
        }
    }
}
