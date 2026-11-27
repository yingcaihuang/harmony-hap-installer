using System.Globalization;
using System.Text.RegularExpressions;

namespace HapInstallerMac.Core;

// 读取已连接设备的型号、系统、电池、屏幕、存储、内存（一次 hdc shell 调用；不读取序列号/UDID 等标识）
public class DeviceInfo
{
    public string MarketName = "", Model = "", Brand = "", DeviceType = "", OsName = "", OsVersion = "",
        SoftwareVersion = "", Api = "", Abi = "";
    public int Battery = -1;
    public string BatteryState = "";
    public double TempC = double.NaN;
    public string Screen = "", Storage = "", Memory = "";

    static readonly string[] Keys =
    {
        "const.product.name", "const.product.model", "const.product.brand", "const.product.devicetype",
        "const.product.os.dist.name", "const.product.os.dist.version", "const.product.software.version",
        "const.ohos.apiversion", "const.product.cpu.abilist"
    };

    public string DisplayName => MarketName.Length > 0 ? MarketName : (Model.Length > 0 ? Model : "鸿蒙设备");

    // 去掉品牌前缀，侧栏等窄位置用：HUAWEI Mate 80 Pro Max -> Mate 80 Pro Max
    public string ShortName => Brand.Length > 0 && DisplayName.StartsWith(Brand + " ", StringComparison.OrdinalIgnoreCase)
        ? DisplayName[(Brand.Length + 1)..] : DisplayName;

    public string DeviceTypeText => DeviceType switch
    {
        "phone" => "手机", "tablet" => "平板", "2in1" => "电脑", "wearable" => "手表",
        "tv" => "智慧屏", "car" => "车机", _ => DeviceType
    };

    public string OsText => (OsName + " " + OsVersion).Trim() + (Api.Length > 0 ? "（API " + Api + "）" : "");

    public string BatteryText => Battery < 0 ? "" :
        Battery + "%" + (BatteryState.Length > 0 ? " · " + BatteryState : "") +
        (double.IsNaN(TempC) ? "" : " · " + TempC.ToString("0.0", CultureInfo.InvariantCulture) + "°C");

    public static DeviceInfo Read(Settings s)
    {
        if (!File.Exists(s.HdcPath)) return null;
        string script = string.Join("; ", Keys.Select(k => "echo \"P:" + k + "=$(param get " + k + ")\"")) +
            "; echo '#B'; hidumper -s BatteryService -a -i" +
            "; echo '#S'; hidumper -s RenderService -a screen" +
            "; echo '#D'; df -h /data" +
            "; echo '#M'; grep MemTotal /proc/meminfo";
        string o = ProcessRunner.Run(s.HdcPath, Hdc.WithTarget("shell", script), out _, 30000);

        var info = new DeviceInfo();
        var sec = new Dictionary<string, List<string>> { ["P"] = new(), ["#B"] = new(), ["#S"] = new(), ["#D"] = new(), ["#M"] = new() };
        string cur = "P";
        foreach (string raw in o.Split('\n'))
        {
            string line = raw.TrimEnd('\r', ' ');
            if (sec.ContainsKey(line)) { cur = line; continue; }
            sec[cur].Add(line);
        }

        var p = new Dictionary<string, string>();
        foreach (string l in sec["P"])
        {
            if (!l.StartsWith("P:")) continue;
            int eq = l.IndexOf('=');
            if (eq < 0) continue;
            string v = l[(eq + 1)..].Trim();
            if (v.Contains("fail!", StringComparison.OrdinalIgnoreCase)) v = "";
            p[l[2..eq]] = v;
        }
        string P(string k) => p.TryGetValue(k, out var v) ? v : "";
        info.MarketName = P("const.product.name");
        info.Model = P("const.product.model");
        info.Brand = P("const.product.brand");
        info.DeviceType = P("const.product.devicetype");
        info.OsName = P("const.product.os.dist.name");
        info.OsVersion = P("const.product.os.dist.version");
        info.Api = P("const.ohos.apiversion");
        info.Abi = P("const.product.cpu.abilist");
        string sw = P("const.product.software.version");
        if (info.Model.Length > 0 && sw.StartsWith(info.Model + " ")) sw = sw[(info.Model.Length + 1)..];
        info.SoftwareVersion = sw.Trim();

        string bat = string.Join("\n", sec["#B"]);
        var m = Regex.Match(bat, @"capacity:\s*(\d+)");
        if (m.Success) info.Battery = int.Parse(m.Groups[1].Value);
        m = Regex.Match(bat, @"chargingStatus:\s*(\d+)");
        if (m.Success) info.BatteryState = m.Groups[1].Value switch { "1" => "充电中", "3" => "已充满", _ => "未充电" };
        m = Regex.Match(bat, @"temperature:\s*(-?\d+)");
        if (m.Success) info.TempC = int.Parse(m.Groups[1].Value) / 10.0;

        string scr = string.Join("\n", sec["#S"]);
        m = Regex.Match(scr, @"activeMode:\s*(\d+)x(\d+),\s*refreshRate=(\d+)");
        if (m.Success) info.Screen = m.Groups[1].Value + " × " + m.Groups[2].Value + " · " + m.Groups[3].Value + "Hz";
        else
        {
            m = Regex.Match(scr, @"physical resolution=(\d+)x(\d+)");
            if (m.Success) info.Screen = m.Groups[1].Value + " × " + m.Groups[2].Value;
        }

        string dfLine = sec["#D"].LastOrDefault(l => l.Contains('%')) ?? "";
        var f = dfLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int pct = Array.FindIndex(f, t => t.EndsWith('%'));
        if (pct >= 3) info.Storage = Gb(f[pct - 3]) + " · 可用 " + Gb(f[pct - 1]);

        m = Regex.Match(string.Join("\n", sec["#M"]), @"MemTotal:\s*(\d+)\s*kB");
        if (m.Success) info.Memory = MemText(long.Parse(m.Groups[1].Value));

        return info.MarketName.Length > 0 || info.Model.Length > 0 ? info : null;
    }

    static string Gb(string v) => Regex.Replace(v, @"^([\d.]+)([KMGT])$", "$1 $2B");

    // 可用内存总量会比标称值小一些，向上取到常见规格
    static string MemText(long kb)
    {
        double gib = kb / 1024.0 / 1024.0;
        foreach (int std in new[] { 2, 3, 4, 6, 8, 12, 16, 18, 20, 24, 32, 48, 64 })
            if (gib <= std) return std + " GB";
        return Math.Round(gib) + " GB";
    }
}
