using System.Text;
using System.Text.RegularExpressions;

namespace HapInstallerMac.Core;

// 读取 .p7b Profile 中明文存放的 JSON 片段：设备列表、有效期、包名。读不出时返回 null
public class ProfileInfo
{
    public List<string> DeviceIds = new();
    public DateTime? NotAfter;
    public string Bundle = "";

    public static ProfileInfo Read(string path)
    {
        try
        {
            string t = Encoding.Latin1.GetString(File.ReadAllBytes(path));
            var info = new ProfileInfo();
            bool any = false;

            var m = Regex.Match(t, "\"device-ids\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (m.Success)
            {
                any = true;
                info.DeviceIds = Regex.Matches(m.Groups[1].Value, "\"([^\"]+)\"").Select(x => x.Groups[1].Value).ToList();
            }
            m = Regex.Match(t, "\"not-after\"\\s*:\\s*(\\d{9,13})");
            if (m.Success && long.TryParse(m.Groups[1].Value, out long v))
            {
                any = true;
                if (v > 100_000_000_000) v /= 1000; // 毫秒 -> 秒
                info.NotAfter = DateTimeOffset.FromUnixTimeSeconds(v).LocalDateTime;
            }
            m = Regex.Match(t, "\"bundle-name\"\\s*:\\s*\"([^\"]+)\"");
            if (m.Success) { any = true; info.Bundle = m.Groups[1].Value; }

            return any ? info : null;
        }
        catch { return null; }
    }
}
