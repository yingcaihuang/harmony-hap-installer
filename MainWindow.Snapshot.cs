using Avalonia;
using Avalonia.Media.Imaging;

namespace HapInstallerMac;

// 自查用：把各页面渲染成 PNG（不依赖屏幕录制权限）
public partial class MainWindow
{
    public async Task SnapshotAsync(string prefix, string[] pageKeys)
    {
        await Task.Delay(4000); // 等设备信息和头像在后台读完
        if (Program.DemoProgress != null) ShowDemoProgress(Program.DemoProgress);
        string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(prefix));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        foreach (string key in pageKeys)
        {
            if (!pages.ContainsKey(key)) continue;
            Navigate(key);
            await Task.Delay(1500); // 等入场动画走完
            if (Content is not Visual root) continue;
            // 默认按 1 倍渲染：2 倍离屏渲染时，带模糊的阴影会多叠一层放大的内容（真实窗口不受影响）。
            // 需要高清截图时设 HAPINST_SNAP_SCALE=2
            double sc = Environment.GetEnvironmentVariable("HAPINST_SNAP_SCALE") == "2" ? 2 : 1;
            var size = new PixelSize((int)(root.Bounds.Width * sc), (int)(root.Bounds.Height * sc));
            using var bmp = new RenderTargetBitmap(size, new Vector(96 * sc, 96 * sc));
            bmp.Render(root);
            string file = prefix + "_" + key + ".png";
            bmp.Save(file);
            Console.WriteLine("saved " + file + " " + size);
        }
    }
}
