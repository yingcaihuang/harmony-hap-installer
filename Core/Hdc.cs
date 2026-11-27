using System.Text.RegularExpressions;

namespace HapInstallerMac.Core;

// 设备操作：调用 hdc。连了多台设备时，所有命令都带 -t 指定当前设备
public static class Hdc
{
    // 用户在界面上选中的设备序列号（null 表示自动选第一台）
    public static string Selected;
    // 最近一次检测到的全部设备
    public static List<string> Targets { get; private set; } = new();
    // 实际用于命令的设备
    static volatile string current;
    public static string Current => current;

    // 给命令加上 -t <当前设备>
    public static string[] WithTarget(params string[] args) =>
        current != null ? new[] { "-t", current }.Concat(args).ToArray() : args;

    static string RunRaw(Settings s, out int exit, params string[] args)
    {
        if (!File.Exists(s.HdcPath)) { exit = -1; return "找不到 hdc: " + s.HdcPath; }
        return ProcessRunner.Run(s.HdcPath, args, out exit).Trim();
    }

    static string Run(Settings s, out int exit, params string[] args) => RunRaw(s, out exit, WithTarget(args));

    public static List<string> ListTargets(Settings s, out string raw)
    {
        raw = RunRaw(s, out _, "list", "targets");
        if (raw.StartsWith("找不到") || raw.StartsWith("启动进程失败")) return new List<string>();
        return raw.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.Contains("[Empty]") && !l.Contains(' ') && !l.StartsWith("[Fail]"))
            .Distinct()
            .ToList();
    }

    // 返回当前使用的设备：优先用户选中的那台，否则第一台；没有设备返回 null
    public static string FirstTarget(Settings s, out string raw)
    {
        var all = ListTargets(s, out raw);
        Targets = all;
        current = Selected != null && all.Contains(Selected) ? Selected : all.FirstOrDefault();
        return current;
    }

    public static void Select(string serial)
    {
        Selected = serial;
        if (serial != null && Targets.Contains(serial)) current = serial;
    }

    public static string Tconn(Settings s, string target) => RunRaw(s, out _, "tconn", target);

    public static string GetUdid(Settings s)
    {
        string outText = Run(s, out _, "shell", "bm", "get", "--udid");
        var m = Regex.Match(outText, "[0-9A-Fa-f]{40,}");
        if (m.Success) return m.Value;
        string[] parts = outText.Split(':');
        string v = (parts.Length > 1 ? parts[^1] : outText).Trim();
        return Regex.IsMatch(v, "^[0-9A-Za-z]{20,}$") ? v : "";
    }

    public static string Install(Settings s, string hap, out bool ok)
    {
        string outText = Run(s, out _, "install", "-r", hap);
        ok = outText.IndexOf("successfully", StringComparison.OrdinalIgnoreCase) >= 0;
        return outText;
    }

    // 安装失败是否因为没有签名 / 签名不可用（这类包需要先签名再装）
    public static bool IsSignatureError(string installOutput)
    {
        string o = installOutput ?? "";
        return o.Contains("9568320") || Regex.IsMatch(o, "no signature|signature verification|verify signature", RegexOptions.IgnoreCase);
    }

    // 安装失败时解析出被拒绝的权限名
    public static string RejectedPermission(string installOutput)
    {
        var m = Regex.Match(installOutput ?? "", "PermissionName:\\s*([A-Za-z0-9_.]+)");
        return m.Success ? m.Groups[1].Value : null;
    }

    public static string Uninstall(Settings s, string bundle) => Run(s, out _, "uninstall", bundle);

    public static string Launch(Settings s, string bundle, string ability) =>
        Run(s, out _, "shell", "aa", "start", "-a", ability, "-b", bundle);
}
