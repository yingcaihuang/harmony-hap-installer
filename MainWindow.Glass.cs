using Avalonia.Controls;
using HapInstallerMac.Ui;

namespace HapInstallerMac;

// 玻璃效果：彩色光晕背景 + 窗口毛玻璃（系统不支持时退回不透明）
public partial class MainWindow
{
    Panel backdrop;

    Control WrapBackdrop(Control content)
    {
        backdrop = Backdrop.Wrap(content);
        return backdrop;
    }

    void ApplyGlass()
    {
        bool snapshot = Program.SnapshotPrefix != null;
        bool glass = Backdrop.ApplyGlass(this, backdrop, snapshot);
        Log(glass ? "已开启窗口毛玻璃（" + ActualTransparencyLevel + "）"
            : snapshot ? "截图模式：使用不透明背景"
            : "当前系统不支持窗口毛玻璃，使用不透明背景");
    }
}
