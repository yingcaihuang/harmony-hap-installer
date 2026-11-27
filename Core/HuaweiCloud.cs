using System.Text.RegularExpressions;

namespace HapInstallerMac.Core;

// AppGallery Connect 云端接口：调试证书 / 设备 / Profile
public static class HuaweiCloud
{
    const string Api = "https://connect-api.cloud.huawei.com/api";
    const string CertList = Api + "/cps/harmony-cert-manage/v1/cert/list";
    const string DeviceList = Api + "/cps/device-manage/v1/device/list?start=1&pageSize=100&encodeFlag=0";

    static string CertIdFile(string storeDir) => Path.Combine(storeDir, "cert_id.txt");

    static List<string> DebugCertBlocks(string listResp) =>
        Regex.Matches(listResp ?? "", "\\{[^{}]*\\}")
            .Select(m => m.Value)
            .Where(v => Regex.IsMatch(v, "\"certType\"\\s*:\\s*1\\b"))
            .ToList();

    // 用一次轻量请求检查令牌是否有效（401 时会自动刷新或标记失效）；返回 HTTP 状态码
    public static int CheckSession()
    {
        HuaweiHttp.Request(CertList, "GET", null, null, out int code);
        return code;
    }

    public static bool HasDebugCertOnAccount()
    {
        string resp = HuaweiHttp.Request(CertList, "GET", null, null, out int code);
        return code == 200 && DebugCertBlocks(resp).Count > 0;
    }

    // 返回空字符串表示成功；certId 为可用于 Profile 的证书 ID
    public static string EnsureCert(string storeDir, Action<string> log, out string certId)
    {
        certId = "";
        string listResp = HuaweiHttp.Request(CertList, "GET", null, null, out int code);
        if (code == 401) return "华为账号登录已失效，请到「账号」页重新登录";
        if (code != 200) return "获取证书列表失败 (HTTP " + code + ")";
        var blocks = DebugCertBlocks(listResp);

        // 1) 优先复用本工具之前用本地密钥创建的那张证书
        string savedId = File.Exists(CertIdFile(storeDir)) ? File.ReadAllText(CertIdFile(storeDir)).Trim() : "";
        if (savedId.Length > 0)
        {
            string mine = blocks.FirstOrDefault(b => b.Contains("\"" + savedId + "\""));
            if (mine != null)
            {
                certId = savedId;
                log("复用本机密钥对应的调试证书: " + certId);
                if (!File.Exists(Path.Combine(storeDir, "hmos-debug.cer")))
                    DownloadCert(storeDir, HuaweiHttp.GetStr(mine, "\"certObjectId\"\\s*:\\s*\"([^\"]+)\""), log);
                return "";
            }
            log("本地记录的证书已不在账号中，将重新创建");
        }

        // 2) 用本地 CSR 新建调试证书
        string csrPath = Path.Combine(storeDir, "hmos.csr");
        if (!File.Exists(csrPath)) return "缺少 hmos.csr，无法创建证书";
        string body = HuaweiHttp.ToJson(new { csr = File.ReadAllText(csrPath), certName = "hmos-mac-debug", certType = 1 });
        string addResp = HuaweiHttp.Request(Api + "/cps/harmony-cert-manage/v1/cert/add", "POST", body, null, out code);
        string newId = HuaweiHttp.GetStr(addResp, "\"id\"\\s*:\\s*\"([^\"]+)\"");
        if (newId.Length == 0)
        {
            string msg = HuaweiHttp.Msg(addResp);
            if (blocks.Count > 0)
                msg += "（账号里已有 " + blocks.Count + " 张其他调试证书，可能已达上限；请在 AppGallery Connect 删除不用的调试证书后重试）";
            return "证书创建失败: " + msg;
        }
        certId = newId;
        File.WriteAllText(CertIdFile(storeDir), newId);
        log("已用本机密钥创建调试证书: " + certId);
        DownloadCert(storeDir, HuaweiHttp.GetStr(addResp, "\"certObjectId\"\\s*:\\s*\"([^\"]+)\""), log);
        return "";
    }

    static void DownloadCert(string storeDir, string objId, Action<string> log)
    {
        try
        {
            if (objId.Length == 0) { log("证书下载地址为空"); return; }
            string resp = HuaweiHttp.Request(Api + "/amis/app-manage/v1/objects/url/reapply", "POST",
                HuaweiHttp.ToJson(new { sourceUrls = objId }), null, out _);
            string url = HuaweiHttp.GetStr(resp, "\"newUrl\"\\s*:\\s*\"([^\"]+)\"").Replace("\\u0026", "&");
            if (url.Length == 0) { log("获取证书下载地址失败: " + HuaweiHttp.Msg(resp)); return; }
            HuaweiHttp.Download(url, Path.Combine(storeDir, "hmos-debug.cer"));
            log("调试证书已下载");
        }
        catch (Exception ex) { log("下载证书失败: " + ex.Message); }
    }

    public static List<string> EnsureDevice(string udid, Action<string> log)
    {
        string listResp = HuaweiHttp.Request(DeviceList, "GET", null, null, out _);
        if (udid.Length > 0 && !listResp.Contains("\"" + udid + "\""))
        {
            string body = HuaweiHttp.ToJson(new
            {
                deviceName = "hmos-device-" + (udid.Length > 10 ? udid[..10] : udid),
                udid,
                deviceType = 4
            });
            string addResp = HuaweiHttp.Request(Api + "/cps/device-manage/v1/device/add", "POST", body, null, out int code);
            log(code == 200 ? "已注册设备 UDID: " + HuaweiHttp.Mask(udid) : "注册设备失败: " + HuaweiHttp.Msg(addResp));
            listResp = HuaweiHttp.Request(DeviceList, "GET", null, null, out _);
        }
        return HuaweiHttp.GetAll(listResp, "\"id\"\\s*:\\s*\"([^\"]+)\"");
    }

    public static string CreateProfile(string bundle, List<string> acl, List<string> deviceIds, string certId,
        string storeDir, Action<string> log)
    {
        string body = HuaweiHttp.ToJson(new
        {
            // 加时间后缀：重新生成时避免和账号里同名的旧 Profile 冲突
            provisionName = "hmos-debug_" + bundle.Replace('.', '_') + "_" + DateTime.Now.ToString("MMddHHmm"),
            aclPermissionList = acl,
            deviceList = deviceIds,
            certList = new List<string> { certId },
            packageName = bundle
        });
        string resp = HuaweiHttp.Request(Api + "/cps/provision-manage/v1/ide/test/provision/add", "POST", body, null, out _);
        string url = HuaweiHttp.GetStr(resp, "\"provisionFileUrl\"\\s*:\\s*\"([^\"]+)\"").Replace("\\u0026", "&");
        if (url.Length == 0) return "Profile 创建失败: " + HuaweiHttp.Msg(resp);
        string target = Path.Combine(storeDir, bundle.Replace('.', '_') + ".p7b");
        HuaweiHttp.Download(url, target);
        log("Profile 已生成: " + target);
        return "";
    }
}
