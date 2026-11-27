using System.Security.Cryptography.X509Certificates;

namespace HapInstallerMac.Core;

// 读取调试证书（.cer，PEM 或 DER）的到期时间；读不出返回 null
public static class CertInfo
{
    public static DateTime? NotAfter(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            using var c = X509CertificateLoader.LoadCertificateFromFile(path);
            return c.NotAfter;
        }
        catch { return null; }
    }
}
