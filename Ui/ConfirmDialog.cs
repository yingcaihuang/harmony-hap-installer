using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace HapInstallerMac.Ui;

// 简单的确认对话框：返回 true 表示用户确认
public static class ConfirmDialog
{
    public static async Task<bool> Show(Window owner, string title, string message, string okText, bool danger = true)
    {
        var dlg = new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brushes.White,
            ShowInTaskbar = false,
        };

        var ok = W.Btn(okText, null, danger ? "danger" : "primary");
        var cancel = W.Btn("取消", null, "outline");
        ok.Click += (_, _) => dlg.Close(true);
        cancel.Click += (_, _) => dlg.Close(false);
        ok.IsDefault = !danger;
        cancel.IsCancel = true;
        var buttons = W.Row(10, cancel, ok);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;

        var tile = W.IconTile(danger ? Icons.Trash : Icons.Shield, 44, 20, danger ? Palette.Bad : Palette.Indigo);
        if (danger) { tile.Background = Palette.BadBg; tile.BorderBrush = Palette.BadBg; }
        var texts = new StackPanel { Spacing = 6, Margin = new Thickness(14, 0, 0, 0) };
        texts.Children.Add(W.Text(title, "h2"));
        texts.Children.Add(W.Text(message, "sub"));
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        head.Children.Add(tile);
        Grid.SetColumn(texts, 1);
        head.Children.Add(texts);

        var root = new StackPanel { Spacing = 22, Margin = new Thickness(24) };
        root.Children.Add(head);
        root.Children.Add(buttons);
        dlg.Content = root;
        return await dlg.ShowDialog<bool>(owner);
    }
}
