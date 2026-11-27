using Avalonia.Controls;
using Avalonia.Media;

namespace HapInstallerMac.Ui;

// 界面配色（代码里动态切换状态颜色时用）
public static class Palette
{
    public static readonly IBrush Window = Brush.Parse("#F3F4F6");
    public static readonly IBrush Text = Brush.Parse("#111827");
    public static readonly IBrush Sub = Brush.Parse("#6B7280");
    public static readonly IBrush Muted = Brush.Parse("#9CA3AF");
    public static readonly IBrush Line = Brush.Parse("#E5E7EB");
    public static readonly IBrush Accent = Brush.Parse("#3B82F6");
    public static readonly IBrush Indigo = Brush.Parse("#4F5BD5");
    public static readonly IBrush Good = Brush.Parse("#16A34A");
    public static readonly IBrush GoodBg = Brush.Parse("#E7F7EE");
    public static readonly IBrush Bad = Brush.Parse("#DC2626");
    public static readonly IBrush BadBg = Brush.Parse("#FDECEC");
    public static readonly IBrush Warn = Brush.Parse("#B45309");
    public static readonly IBrush WarnBg = Brush.Parse("#FEF3C7");
    public static readonly IBrush Neutral = Brush.Parse("#4B5563");
    public static readonly IBrush NeutralBg = Brush.Parse("#F1F3F6");
}

// 线条图标（24x24 坐标系，圆角描边）
public static class Icons
{
    public const string Install = "M12 4 L12 15 M7.5 10.5 L12 15 L16.5 10.5 M5 20 L19 20";
    public const string Upload = "M12 16 L12 5 M7.5 9.5 L12 5 L16.5 9.5 M5 19 L19 19";
    public const string Device = "M8 3 L16 3 A2 2 0 0 1 18 5 L18 19 A2 2 0 0 1 16 21 L8 21 A2 2 0 0 1 6 19 L6 5 A2 2 0 0 1 8 3 Z M11 18 L13 18";
    public const string Shield = "M12 3 L19 6 L19 11 C19 15.6 16 19.3 12 21 C8 19.3 5 15.6 5 11 L5 6 Z M9 12 L11 14 L15 10";
    public const string User = "M12 4 A4 4 0 1 1 11.99 4 Z M4.5 20 C5.3 16.6 8.3 15 12 15 C15.7 15 18.7 16.6 19.5 20";
    public const string Terminal = "M5 5 L19 5 A1 1 0 0 1 20 6 L20 18 A1 1 0 0 1 19 19 L5 19 A1 1 0 0 1 4 18 L4 6 A1 1 0 0 1 5 5 Z M8 10 L11 12 L8 14 M13 15 L16 15";
    public const string Folder = "M3 7 A2 2 0 0 1 5 5 L9 5 L11 7 L19 7 A2 2 0 0 1 21 9 L21 17 A2 2 0 0 1 19 19 L5 19 A2 2 0 0 1 3 17 Z";
    public const string Refresh = "M19.5 9 A8 8 0 0 0 5 7.5 M4 4 L4 8 L8 8 M4.5 15 A8 8 0 0 0 19 16.5 M20 20 L20 16 L16 16";
    public const string Wifi = "M2.5 9 A14 14 0 0 1 21.5 9 M5.5 12.5 A9.5 9.5 0 0 1 18.5 12.5 M9 16 A4.5 4.5 0 0 1 15 16 M12 19.5 L12.01 19.5";
    public const string Play = "M8 5 L8 19 L19 12 Z";
    public const string Trash = "M4 7 L20 7 M10 11 L10 17 M14 11 L14 17 M6 7 L7 20 L17 20 L18 7 M9 7 L9 4 L15 4 L15 7";
    public const string Bolt = "M13 2 L4 14 L11 14 L10 22 L19 10 L12 10 Z";
    public const string Package = "M12 3 L20 7.5 L20 16.5 L12 21 L4 16.5 L4 7.5 Z M4 7.5 L12 12 L20 7.5 M12 12 L12 21";
    public const string Key = "M8 14 A4 4 0 1 1 8.01 14 Z M10.8 11.2 L20 2 M16 6 L19 9 M18 4 L20.5 6.5";
    public const string Copy = "M9 9 L19 9 L19 19 L9 19 Z M5 15 L5 5 L15 5";
    public const string Eye = "M2 12 C4.5 7 8 5 12 5 C16 5 19.5 7 22 12 C19.5 17 16 19 12 19 C8 19 4.5 17 2 12 Z M12 9 A3 3 0 1 1 11.99 9 Z";
    public const string EyeOff = Eye + " M4 4 L20 20";
    public const string Check = "M5 12.5 L10 17 L19 7";
    public const string ScreenIcon = "M3 5 L21 5 L21 16 L3 16 Z M9 20 L15 20 M12 16 L12 20";
    public const string TilesIcon = "M4 4 L10 4 L10 10 L4 10 Z M14 4 L20 4 L20 10 L14 10 Z M4 14 L10 14 L10 20 L4 20 Z M14 14 L20 14 L20 20 L14 20 Z";

    public static Control Make(string data, double size = 18, IBrush brush = null, double thickness = 1.8)
    {
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(data),
            Stroke = brush ?? Palette.Sub,
            StrokeThickness = thickness,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
        };
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);
        return new Viewbox { Width = size, Height = size, Child = canvas };
    }
}
