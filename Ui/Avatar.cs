using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace HapInstallerMac.Ui;

// 圆形头像：有图片显示图片，否则显示昵称首字；右下角可带绿色“已登录”小圆点
public class AvatarView : Panel
{
    readonly Ellipse circle;
    readonly TextBlock initial;
    readonly Ellipse badge;
    Bitmap bitmap;

    public AvatarView(double size, bool withBadge = true)
    {
        Width = size;
        Height = size;
        circle = new Ellipse { Width = size, Height = size, Fill = Palette.NeutralBg };
        initial = new TextBlock
        {
            FontSize = size * 0.42, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        double b = Math.Max(10, size * 0.28);
        badge = new Ellipse
        {
            Width = b, Height = b, Fill = Palette.Good, Stroke = Brushes.White, StrokeThickness = Math.Max(2, size * 0.05),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            IsVisible = false
        };
        Children.Add(circle);
        Children.Add(initial);
        if (withBadge) Children.Add(badge);
        Set(null, null, false);
    }

    public void Set(string imagePath, string name, bool loggedIn)
    {
        badge.IsVisible = loggedIn;
        Bitmap next = null;
        if (imagePath != null && File.Exists(imagePath))
        {
            try { next = new Bitmap(imagePath); } catch { next = null; }
        }
        bitmap?.Dispose();
        bitmap = next;
        if (bitmap != null)
        {
            circle.Fill = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
            initial.IsVisible = false;
            foreach (var v in Children.OfType<Viewbox>()) v.IsVisible = false;
            return;
        }
        string n = (name ?? "").Trim();
        if (loggedIn && n.Length > 0)
        {
            circle.Fill = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#60A5FA"), 0), new GradientStop(Color.Parse("#4F5BD5"), 1) }
            };
            initial.Text = n.Substring(0, 1).ToUpperInvariant();
            initial.IsVisible = true;
        }
        else
        {
            // 未登录：灰色圆 + 人形图标
            circle.Fill = Palette.NeutralBg;
            initial.IsVisible = false;
            if (!Children.OfType<Viewbox>().Any())
            {
                var icon = Icons.Make(Icons.User, Width * 0.5, Palette.Muted);
                icon.HorizontalAlignment = HorizontalAlignment.Center;
                icon.VerticalAlignment = VerticalAlignment.Center;
                Children.Insert(1, icon);
            }
        }
        foreach (var v in Children.OfType<Viewbox>()) v.IsVisible = !(loggedIn && n.Length > 0) && bitmap == null;
    }
}
