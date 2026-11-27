using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace HapInstallerMac.Ui;

// 彩色光晕背景 + 窗口毛玻璃（主窗口和安装向导共用）
public static class Backdrop
{
    public static Panel Wrap(Control content)
    {
        var backdrop = new Panel { ClipToBounds = true, Background = Palette.Window };
        void Blob(string color, double size, HorizontalAlignment h, VerticalAlignment v, Thickness m, double opacity)
        {
            var c = Color.Parse(color);
            backdrop.Children.Add(new Avalonia.Controls.Shapes.Ellipse
            {
                Width = size, Height = size, HorizontalAlignment = h, VerticalAlignment = v, Margin = m,
                Opacity = opacity, IsHitTestVisible = false,
                Fill = new RadialGradientBrush
                {
                    GradientStops = { new GradientStop(c, 0), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1) }
                }
            });
        }
        Blob("#93C5FD", 760, HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(-260, -300, 0, 0), 0.85);
        Blob("#C4B5FD", 680, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, -180, -220, 0), 0.7);
        Blob("#86EFAC", 640, HorizontalAlignment.Left, VerticalAlignment.Bottom, new Thickness(-180, 0, 0, -260), 0.6);
        Blob("#F9A8D4", 600, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, -200, -240), 0.55);
        backdrop.Children.Add(content);
        return backdrop;
    }

    // 返回是否真的开启了毛玻璃；forceOpaque 用于截图模式
    public static bool ApplyGlass(Window w, Panel backdrop, bool forceOpaque)
    {
        bool glass = !forceOpaque && w.ActualTransparencyLevel != WindowTransparencyLevel.None;
        w.Background = glass ? Brushes.Transparent : Palette.Window;
        if (backdrop != null) backdrop.Background = glass ? Brush.Parse("#A6F3F4F8") : Palette.Window;
        return glass;
    }
}
