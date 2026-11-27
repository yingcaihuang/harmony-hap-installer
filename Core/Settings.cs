using System.Text.Json;

namespace HapInstallerMac.Core;

public class Settings
{
    public string JavaPath { get; set; } = "";
    public string HapSignTool { get; set; } = "";
    public string HdcPath { get; set; } = "";
    public string StoreDir { get; set; } = "";
    public string Keystore { get; set; } = "";
    public string Cert { get; set; } = "";
    public string Profile { get; set; } = "";
    public string KeystorePwd { get; set; } = "";
    public string KeyAlias { get; set; } = "hmos";
    public bool AutoProfile { get; set; } = true;
    public string LastHap { get; set; } = "";
    public string LastIp { get; set; } = "";
    public string LastPort { get; set; } = "";

    // ~/Library/Application Support/HapInstaller
    public static string AppDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HapInstaller");
    public static string FilePath => Path.Combine(AppDir, "settings.json");

    public static Settings Load()
    {
        Settings s = null;
        try
        {
            if (File.Exists(FilePath))
                s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
        }
        catch { }
        s ??= new Settings();
        s.AutoFix();
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppDir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            SecureFile.RestrictToOwner(FilePath); // 含密钥库密码，只允许本人读写
        }
        catch { }
    }

    public void AutoFix()
    {
        if (StoreDir.Length == 0 || !Directory.Exists(StoreDir))
            StoreDir = Path.Combine(AppDir, "store");
        Directory.CreateDirectory(StoreDir);
        SecureFile.RestrictDirToOwner(StoreDir);

        if (!File.Exists(JavaPath)) JavaPath = ToolLocator.FindJava() ?? JavaPath;
        if (!File.Exists(HapSignTool)) HapSignTool = ToolLocator.FindSignTool() ?? HapSignTool;
        if (!File.Exists(HdcPath)) HdcPath = ToolLocator.FindHdc() ?? HdcPath;

        string p12 = Path.Combine(StoreDir, "hmos.p12");
        string cer = Path.Combine(StoreDir, "hmos-debug.cer");
        if (!File.Exists(Keystore) && File.Exists(p12)) Keystore = p12;
        if (!File.Exists(Cert) && File.Exists(cer)) Cert = cer;
    }
}

public static class SecureFile
{
    public static void RestrictToOwner(string path)
    {
        try { if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); }
        catch { }
    }

    public static void RestrictDirToOwner(string path)
    {
        try
        {
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        catch { }
    }
}
