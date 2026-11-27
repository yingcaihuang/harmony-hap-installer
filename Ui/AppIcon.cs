using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace HapInstallerMac.Ui;

// 应用图标：蓝色渐变圆角方块 + 白色闪电（与侧栏 logo 一致）。用于导出 .icns / .ico
public static class AppIcon
{
    public static Control Build(double px)
    {
        double pad = px * 0.09;           // macOS 图标四周留白
        double inner = px - pad * 2;
        var bolt = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(Icons.Bolt),
            Fill = Brushes.White,
            Stroke = Brushes.White,
            StrokeThickness = 1.2,
            StrokeJoin = PenLineJoin.Round,
        };
        var boltBox = new Viewbox
        {
            Width = inner * 0.56, Height = inner * 0.56,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = new Canvas { Width = 24, Height = 24, Children = { bolt } }
        };
        // 顶部一层淡淡的高光
        var gloss = new Border
        {
            CornerRadius = new CornerRadius(inner * 0.225),
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.5, 0.6, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#33FFFFFF"), 0), new GradientStop(Color.Parse("#00FFFFFF"), 1) }
            }
        };
        var tile = new Border
        {
            Width = inner, Height = inner,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(inner * 0.225),
            ClipToBounds = true,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#60A5FA"), 0), new GradientStop(Color.Parse("#3B5BDB"), 1) }
            },
            Child = new Panel { Children = { gloss, boltBox } }
        };
        return new Panel { Width = px, Height = px, Background = Brushes.Transparent, Children = { tile } };
    }

    public static void Render(string file, int px)
    {
        var c = Build(px);
        c.Measure(new Size(px, px));
        c.Arrange(new Rect(0, 0, px, px));
        using var bmp = new RenderTargetBitmap(new PixelSize(px, px), new Vector(96, 96));
        bmp.Render(c);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        bmp.Save(file);
    }
}
