using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace HapInstallerMac;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            base.OnFrameworkInitializationCompleted();
            return;
        }

        // 打包用：只导出应用图标，不打开窗口
        if (Program.IconOut != null)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                try { Ui.AppIcon.Render(Program.IconOut, 1024); Console.WriteLine("saved " + Program.IconOut); }
                catch (Exception ex) { Console.Error.WriteLine("icon failed: " + ex.Message); }
                desktop.Shutdown();
            });
            base.OnFrameworkInitializationCompleted();
            return;
        }

        // Windows 安装 / 卸载向导
        if (Program.Mode != Program.RunMode.App)
        {
            var wiz = new SetupWizard.WizardWindow(Program.Mode == Program.RunMode.Uninstall);
            desktop.MainWindow = wiz;
            if (Program.SnapshotPrefix != null)
            {
                wiz.Opened += async (_, _) =>
                {
                    try { await wiz.SnapshotAsync(Program.SnapshotPrefix, Program.SnapshotPages); }
                    catch (Exception ex) { Console.Error.WriteLine("snapshot failed: " + ex); }
                    desktop.Shutdown();
                };
            }
            base.OnFrameworkInitializationCompleted();
            return;
        }

        var w = new MainWindow();
        desktop.MainWindow = w;
        if (Program.SnapshotPrefix != null)
        {
            w.Opened += async (_, _) =>
            {
                try { await w.SnapshotAsync(Program.SnapshotPrefix, Program.SnapshotPages); }
                catch (Exception ex) { Console.Error.WriteLine("snapshot failed: " + ex); }
                desktop.Shutdown();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
