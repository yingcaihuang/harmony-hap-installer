using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace HapInstallerMac.Ui;

// 通用界面组件
public static class W
{
    public static TextBlock Text(string t, string cls = null, double? size = null)
    {
        var b = new TextBlock { Text = t ?? "", TextWrapping = TextWrapping.Wrap };
        if (cls != null) b.Classes.Add(cls);
        if (size != null) b.FontSize = size.Value;
        return b;
    }

    // 白色圆角卡片：标题 + 可选副标题 + 右侧内容 + 正文
    public static Border Card(string title, string subtitle, Control right, params Control[] body)
    {
        var stack = new StackPanel { Spacing = 14 };
        if (title != null || right != null)
        {
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var left = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            if (title != null) left.Children.Add(Text(title, "h2"));
            if (subtitle != null) left.Children.Add(Text(subtitle, "sub"));
            head.Children.Add(left);
            if (right != null)
            {
                right.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(right, 1);
                head.Children.Add(right);
            }
            stack.Children.Add(head);
        }
        foreach (var c in body) if (c != null) stack.Children.Add(c);
        var card = new Border { Child = stack };
        card.Classes.Add("card");
        return card;
    }

    // 彩色小标签，返回 Border；文字通过 SetPill 修改
    public static Border Pill(string t, IBrush fg, IBrush bg)
    {
        var p = new Border
        {
            Background = bg,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = t, Foreground = fg, FontSize = 12, FontWeight = FontWeight.SemiBold }
        };
        p.Classes.Add("pill");
        return p;
    }

    public static void SetPill(Border pill, string t, IBrush fg, IBrush bg)
    {
        pill.Background = bg;
        if (pill.Child is TextBlock tb) { tb.Text = t; tb.Foreground = fg; }
    }

    // 表单行：左侧固定宽度标签 + 右侧控件（可再加一个按钮）
    public static Grid Field(string label, Control input, Control trailing = null, double labelWidth = 96)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(labelWidth + ",*,Auto") };
        var l = Text(label, "label");
        l.TextWrapping = TextWrapping.NoWrap;
        g.Children.Add(l);
        Grid.SetColumn(input, 1);
        g.Children.Add(input);
        if (trailing != null)
        {
            trailing.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(trailing, 2);
            g.Children.Add(trailing);
        }
        return g;
    }

    // 只读信息行：标签 + 值
    public static Grid Info(string label, TextBlock value, double labelWidth = 96)
    {
        value.Classes.Add("value");
        value.TextWrapping = TextWrapping.NoWrap;
        return Field(label, value, null, labelWidth);
    }

    public static StackPanel Row(double spacing, params Control[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        foreach (var i in items) if (i != null) p.Children.Add(i);
        return p;
    }

    // 带图标的按钮
    public static Button Btn(string text, string icon = null, string cls = null)
    {
        var b = new Button();
        if (cls != null) foreach (var c in cls.Split(' ')) b.Classes.Add(c);
        IBrush iconBrush = cls != null && cls.Contains("primary") ? Brushes.White
            : cls != null && cls.Contains("danger") ? Palette.Bad : Palette.Neutral;
        b.Content = icon == null ? text : Row(8, Icons.Make(icon, 15, iconBrush), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return b;
    }

    // 浅色方块里的图标（页头、导航用）
    public static Border IconTile(string icon, double tile, double size, IBrush brush)
    {
        var t = new Border
        {
            Width = tile, Height = tile,
            Child = new Panel { Children = { Icons.Make(icon, size, brush) }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        t.Classes.Add("iconTile");
        return t;
    }

    // 页头：图标 + 标题 + 副标题 + 右侧主按钮
    public static Control PageHeader(string icon, string title, string subtitle, Control action)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        g.Children.Add(IconTile(icon, 56, 24, Palette.Indigo));
        var titles = new StackPanel { Spacing = 4, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(Text(title, "h1"));
        titles.Children.Add(Text(subtitle, "sub"));
        Grid.SetColumn(titles, 1);
        g.Children.Add(titles);
        if (action != null)
        {
            action.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(action, 2);
            g.Children.Add(action);
        }
        var wrap = new StackPanel { Spacing = 20 };
        wrap.Children.Add(g);
        wrap.Children.Add(new Border { Height = 1, Background = Palette.Line });
        return wrap;
    }

    public static TextBox Input(string text = "", string watermark = null) =>
        new() { Text = text ?? "", PlaceholderText = watermark };
}
