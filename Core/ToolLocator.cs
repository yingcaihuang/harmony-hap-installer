namespace HapInstallerMac.Core;

// 查找 DevEco Studio / 命令行工具自带的 java、hap-sign-tool.jar、hdc（macOS / Windows / Linux）
public static class ToolLocator
{
    static readonly bool Win = OperatingSystem.IsWindows();
    static string Exe(string name) => Win ? name + ".exe" : name;
    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    // DevEco Studio 的安装目录（Windows/Linux）或 .app/Contents（macOS）
    static IEnumerable<string> DevEcoHomes()
    {
        if (OperatingSystem.IsMacOS())
        {
            yield return "/Applications/DevEco-Studio.app/Contents";
            yield return Path.Combine(Home, "Applications", "DevEco-Studio.app", "Contents");
        }
        else if (Win)
        {
            var bases = new List<string>();
            foreach (var sf in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData })
            {
                string b = Environment.GetFolderPath(sf);
                if (b.Length > 0) bases.Add(b);
            }
            foreach (string drive in new[] { "C", "D", "E" })
                bases.Add(drive + @":\Program Files");
            foreach (string b in bases.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                yield return Path.Combine(b, "Huawei", "DevEco Studio");
                yield return Path.Combine(b, "DevEco Studio");
            }
        }
        else
        {
            yield return Path.Combine(Home, "deveco-studio");
            yield return Path.Combine(Home, "DevEco-Studio");
            yield return "/opt/deveco-studio";
            yield return "/opt/DevEco-Studio";
        }
    }

    static IEnumerable<string> ToolchainDirs()
    {
        string baseDir = AppContext.BaseDirectory;
        yield return Path.Combine(baseDir, "tools");
        // macOS .app 包内：Contents/MacOS -> Contents/Resources/tools
        yield return Path.GetFullPath(Path.Combine(baseDir, "..", "Resources", "tools"));
        string sdkEnv = Environment.GetEnvironmentVariable("DEVECO_SDK_HOME") ?? "";
        if (sdkEnv.Length > 0) yield return Path.Combine(sdkEnv, "default", "openharmony", "toolchains");
        foreach (string h in DevEcoHomes())
            yield return Path.Combine(h, "sdk", "default", "openharmony", "toolchains");
        // 命令行工具（command-line-tools）常见解压位置
        yield return Path.Combine(Home, "command-line-tools", "sdk", "default", "openharmony", "toolchains");
        if (Win) yield return @"C:\command-line-tools\sdk\default\openharmony\toolchains";
        yield return Path.Combine(Home, "Library", "OpenHarmony", "Sdk", "toolchains");
    }

    public static string FindHdc()
    {
        foreach (string r in ToolchainDirs())
        {
            string p = Path.Combine(r, Exe("hdc"));
            if (File.Exists(p)) return p;
        }
        return FindOnPath("hdc");
    }

    public static string FindSignTool()
    {
        foreach (string r in ToolchainDirs())
            foreach (string p in new[] { Path.Combine(r, "lib", "hap-sign-tool.jar"), Path.Combine(r, "hap-sign-tool.jar") })
                if (File.Exists(p)) return p;
        return null;
    }

    public static string FindJava()
    {
        var candidates = new List<string>();
        string baseDir = AppContext.BaseDirectory;
        if (OperatingSystem.IsMacOS())
            candidates.Add(Path.Combine(baseDir, "jbr", "Contents", "Home", "bin", "java"));
        candidates.Add(Path.Combine(baseDir, "jbr", "bin", Exe("java")));
        foreach (string h in DevEcoHomes())
        {
            if (OperatingSystem.IsMacOS()) candidates.Add(Path.Combine(h, "jbr", "Contents", "Home", "bin", "java"));
            else candidates.Add(Path.Combine(h, "jbr", "bin", Exe("java")));
        }
        string javaHome = Environment.GetEnvironmentVariable("JAVA_HOME") ?? "";
        if (javaHome.Length > 0) candidates.Add(Path.Combine(javaHome, "bin", Exe("java")));
        foreach (string c in candidates)
            if (File.Exists(c)) return c;
        // 最后才用系统 java（版本可能太旧，hap-sign-tool 未必兼容）
        return FindOnPath("java");
    }

    public static string FindOnPath(string name)
    {
        // 从 Finder / 开始菜单启动时 PATH 可能很短，补上常见目录
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).ToList();
        if (!Win) dirs.AddRange(new[] { "/usr/local/bin", "/opt/homebrew/bin", "/usr/bin" });
        foreach (string d in dirs.Where(d => d.Length > 0).Distinct())
        {
            try
            {
                string p = Path.Combine(d.Trim('"'), Exe(name));
                if (File.Exists(p)) return p;
            }
            catch { }
        }
        return null;
    }
}
