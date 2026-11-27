using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HapInstallerMac.Core;

public class AppInfo
{
    public string Bundle = "";
    public string VersionName = "";
    public string VersionCode = "";
    public int MinApi = 20;
    public string MainAbility = "EntryAbility";
    public List<string> Permissions = new();
}

public static class HapPackage
{
    static string Str(JsonNode n) => n == null ? "" : (n is JsonValue v ? v.ToString() : n.ToJsonString());

    public static AppInfo Read(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var entry = zip.GetEntry("module.json");
            if (entry == null) return null;
            using var sr = new StreamReader(entry.Open(), Encoding.UTF8);
            var root = JsonNode.Parse(sr.ReadToEnd());
            var app = root?["app"];
            var module = root?["module"];
            var info = new AppInfo
            {
                Bundle = Str(app?["bundleName"]),
                VersionName = Str(app?["versionName"]),
                VersionCode = Str(app?["versionCode"]),
                MainAbility = Str(module?["mainElement"]),
            };
            if (info.MainAbility.Length == 0) info.MainAbility = "EntryAbility";
            if (module?["requestPermissions"] is JsonArray perms)
                foreach (var p in perms)
                {
                    string name = Str(p?["name"]);
                    if (name.Length > 0) info.Permissions.Add(name);
                }
            if (int.TryParse(Str(app?["minAPIVersion"]), out int v) && v > 0)
                info.MinApi = v >= 1000000 ? v % 1000000 : v;
            return info;
        }
        catch { return null; }
    }

    // 去掉 module.json 里的某个权限、删掉旧签名(META-INF)，重新打包；返回新 HAP 路径，失败返回 null
    public static string RepackWithoutPermission(string hapPath, string perm, Action<string> log, string outDir = null)
    {
        string outHap = Path.Combine(outDir ?? Path.GetTempPath(), "hapfix_" + Guid.NewGuid().ToString("N") + ".hap");
        try
        {
            using var src = ZipFile.OpenRead(hapPath);
            using var dest = ZipFile.Open(outHap, ZipArchiveMode.Create);
            bool removed = false;
            foreach (var e in src.Entries)
            {
                if (e.FullName.StartsWith("META-INF/")) continue;
                if (e.FullName.EndsWith("/")) { dest.CreateEntry(e.FullName); continue; }
                var ne = dest.CreateEntry(e.FullName, CompressionLevel.NoCompression);
                if (e.FullName == "module.json")
                {
                    string json;
                    using (var sr = new StreamReader(e.Open(), Encoding.UTF8)) json = sr.ReadToEnd();
                    var root = JsonNode.Parse(json);
                    if (root?["module"]?["requestPermissions"] is JsonArray perms)
                    {
                        foreach (var p in perms.ToList())
                            if (string.Equals(Str(p?["name"]), perm, StringComparison.OrdinalIgnoreCase))
                            { perms.Remove(p); removed = true; }
                        json = root.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                    }
                    using var w = new StreamWriter(ne.Open(), new UTF8Encoding(false));
                    w.Write(json);
                }
                else
                {
                    using var es = e.Open();
                    using var ns = ne.Open();
                    es.CopyTo(ns);
                }
            }
            log(removed ? "已从 module.json 移除权限: " + perm : "module.json 中未找到权限: " + perm);
            return outHap;
        }
        catch (Exception ex)
        {
            log("剔除权限失败: " + ex.Message);
            try { File.Delete(outHap); } catch { }
            return null;
        }
    }
}
