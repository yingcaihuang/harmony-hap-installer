using System.Security.Cryptography;

namespace HapInstallerMac.Core;

// 本地密钥生成 + HAP 签名（调用 hap-sign-tool.jar）
public static class Signer
{
    public static string NewPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        return "Hm" + RandomNumberGenerator.GetString(chars, 18) + "9";
    }

    // 确保 store 目录里有本机独有的 hmos.p12 + hmos.csr；返回空字符串表示成功
    public static string EnsureLocalKeypair(Settings s, Action<string> log)
    {
        string p12 = Path.Combine(s.StoreDir, "hmos.p12");
        string csr = Path.Combine(s.StoreDir, "hmos.csr");
        if (File.Exists(p12) && File.Exists(csr))
        {
            if (s.KeystorePwd.Length == 0) return "已有 hmos.p12，但配置里没有它的密码；请在签名配置里填写密码，或删除 store 目录里的 hmos.p12/hmos.csr 后重新生成";
            s.Keystore = p12;
            return "";
        }
        if (!File.Exists(s.JavaPath) || !File.Exists(s.HapSignTool))
            return "缺少 Java 或 hap-sign-tool.jar，无法生成密钥（请安装 DevEco Studio 或在设置里指定路径）";

        // 半套残留文件会导致密钥和 CSR 不匹配，先清掉
        foreach (string f in new[] { p12, csr, Path.Combine(s.StoreDir, "hmos-debug.cer"), Path.Combine(s.StoreDir, "cert_id.txt") })
            try { File.Delete(f); } catch { }

        log("首次使用：正在生成本机独有的签名密钥...");
        string pwd = NewPassword();
        string alias = s.KeyAlias.Length > 0 ? s.KeyAlias : "hmos";
        string outText = ProcessRunner.Run(s.JavaPath, new[] {
            "-jar", s.HapSignTool, "generate-keypair",
            "-keyAlias", alias, "-keyPwd", pwd,
            "-keyAlg", "ECC", "-keySize", "NIST-P-256",
            "-keystoreFile", p12, "-keystorePwd", pwd }, out _);
        if (!File.Exists(p12)) return "密钥生成失败: " + outText.Trim();

        outText = ProcessRunner.Run(s.JavaPath, new[] {
            "-jar", s.HapSignTool, "generate-csr",
            "-keyAlias", alias, "-keyPwd", pwd,
            "-subject", "C=CN,O=HUAWEI,OU=HUAWEI IDE,CN=" + alias,
            "-signAlg", "SHA256withECDSA",
            "-keystoreFile", p12, "-keystorePwd", pwd,
            "-outFile", csr }, out _);
        if (!File.Exists(csr)) return "CSR 生成失败: " + outText.Trim();

        SecureFile.RestrictToOwner(p12);
        s.Keystore = p12;
        s.KeystorePwd = pwd;
        s.KeyAlias = alias;
        s.Save();
        log("已生成本机密钥与 CSR（密码已随机生成并保存在本地配置中）");
        return "";
    }

    // 签名；返回空字符串表示成功
    public static string Sign(Settings s, string inPath, string outPath, int minApi, Action<string> log)
    {
        if (!File.Exists(s.JavaPath)) return "找不到 Java: " + s.JavaPath;
        if (!File.Exists(s.HapSignTool)) return "找不到 hap-sign-tool.jar: " + s.HapSignTool;
        if (!File.Exists(s.Keystore)) return "找不到密钥库: " + s.Keystore;
        if (!File.Exists(s.Cert)) return "找不到证书: " + s.Cert;
        if (!File.Exists(s.Profile)) return "找不到 Profile: " + s.Profile;

        try { File.Delete(outPath); } catch { }
        log("开始签名...");
        string outText = ProcessRunner.Run(s.JavaPath, new[] {
            "-jar", s.HapSignTool, "sign-app",
            "-mode", "localSign",
            "-keyAlias", s.KeyAlias, "-keyPwd", s.KeystorePwd,
            "-appCertFile", s.Cert,
            "-profileFile", s.Profile,
            "-inFile", inPath,
            "-signAlg", "SHA256withECDSA",
            "-keystoreFile", s.Keystore, "-keystorePwd", s.KeystorePwd,
            "-outFile", outPath,
            "-compatibleVersion", minApi.ToString(),
            "-signCode", "1" }, out int exit);
        string trimmed = outText.Trim();
        if (trimmed.Length > 0) log(trimmed);
        bool ok = File.Exists(outPath) && new FileInfo(outPath).Length > 10000;
        if (ok) { log("签名成功"); return ""; }
        return "签名失败 (exit=" + exit + ")";
    }
}
