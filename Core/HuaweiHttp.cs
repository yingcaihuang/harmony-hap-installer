using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HapInstallerMac.Core;

// 华为接口的公共请求层 + 账号存取
public static class HuaweiHttp
{
    public static string AccessToken = "";
    public static string UserId = "";
    public static string JwtToken = "";
    public static string AccountFile = "";
    public static string NickName = "";
    public static string AvatarUrl = "";
    // 令牌被云端拒绝（401）且自动刷新失败；重新登录或退出后清除
    public static bool Expired;
    public static Action<string> Log;
    const string CloudPrefix = "https://connect-api.cloud.huawei.com/";
    static readonly object refreshLock = new();
    [ThreadStatic] static bool refreshing;

    public static string AvatarCachePath =>
        Path.Combine(Path.GetDirectoryName(AccountFile) ?? Settings.AppDir, "avatar.img");

    // 从 jwtToken 的载荷里只读取昵称和头像地址（不写日志）
    public static void ParseProfile()
    {
        NickName = "";
        AvatarUrl = "";
        try
        {
            var parts = (JwtToken ?? "").Split('.');
            if (parts.Length < 2) return;
            string p = parts[1].Replace('-', '+').Replace('_', '/');
            p += new string('=', (4 - p.Length % 4) % 4);
            using var doc = JsonDocument.Parse(Convert.FromBase64String(p));
            var r = doc.RootElement;
            string Get(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            NickName = Get("nickName");
            if (NickName.Length == 0) NickName = Get("userName");
            string url = Get("headPicUrl");
            if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) AvatarUrl = url;
        }
        catch { }
    }

    // 下载头像到本地缓存（1 天内不重复下载）；返回本地路径，没有头像返回 null
    public static string EnsureAvatar()
    {
        try
        {
            string path = AvatarCachePath;
            if (File.Exists(path) && DateTime.Now - File.GetLastWriteTime(path) < TimeSpan.FromDays(1))
                return path;
            if (AvatarUrl.Length == 0) return File.Exists(path) ? path : null;
            string tmp = path + ".tmp";
            Download(AvatarUrl, tmp);
            if (new FileInfo(tmp).Length < 100) { File.Delete(tmp); return File.Exists(path) ? path : null; }
            File.Move(tmp, path, true);
            SecureFile.RestrictToOwner(path);
            return path;
        }
        catch { return File.Exists(AvatarCachePath) ? AvatarCachePath : null; }
    }

    public static void Logout()
    {
        AccessToken = "";
        UserId = "";
        JwtToken = "";
        NickName = "";
        AvatarUrl = "";
        Expired = false;
        try { if (AccountFile.Length > 0) File.Delete(AccountFile); } catch { }
        try { File.Delete(AvatarCachePath); } catch { }
    }

    // 令牌已失效：清掉令牌和本地账号文件，保留昵称用于界面提示
    public static void MarkExpired()
    {
        AccessToken = "";
        JwtToken = "";
        Expired = true;
        try { if (AccountFile.Length > 0) File.Delete(AccountFile); } catch { }
    }

    public static bool LoggedIn => AccessToken.Length > 0 && UserId.Length > 0;

    static readonly HttpClient Client = new(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All })
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    public static string Request(string url, string method, string body,
        Dictionary<string, string> extraHeaders, out int httpCode)
    {
        string result = RequestWithRetry(url, method, body, extraHeaders, out int code);
        // 云端接口返回 401：令牌失效。先用 jwtToken 自动刷新一次，成功就重发；被拒绝则标记登录已失效
        if (code == 401 && !refreshing && AccessToken.Length > 0
            && url.StartsWith(CloudPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string sent = AccessToken;
            bool renewed;
            lock (refreshLock)
            {
                renewed = AccessToken.Length > 0 && AccessToken != sent; // 其他线程已经刷新过
                if (!renewed && AccessToken.Length > 0)
                {
                    Log?.Invoke("华为登录令牌已失效，正在自动刷新...");
                    bool netError;
                    refreshing = true;
                    try { renewed = HuaweiAuth.TryRefreshToken(out netError); }
                    finally { refreshing = false; }
                    if (renewed) Log?.Invoke("已自动刷新登录令牌");
                    else if (netError) Log?.Invoke("网络异常，暂时无法刷新登录令牌，请稍后重试");
                    else { MarkExpired(); Log?.Invoke("自动刷新失败，华为账号登录已失效，请到「账号」页重新登录"); }
                }
            }
            if (renewed) result = RequestWithRetry(url, method, body, extraHeaders, out code);
        }
        httpCode = code;
        return result;
    }

    static string RequestWithRetry(string url, string method, string body,
        Dictionary<string, string> extraHeaders, out int httpCode)
    {
        int code = 0;
        string result = "";
        // 只重试 GET 的网络错误和 5xx；POST（创建证书/设备/Profile）不重试，避免超时后重复创建
        int maxAttempts = string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase) ? 3 : 1;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            result = RequestOnce(url, method, body, extraHeaders, out code);
            bool retryable = code == -1 || code >= 500;
            if (!retryable) break;
            if (attempt < maxAttempts) Thread.Sleep(1500);
        }
        httpCode = code;
        return result;
    }

    static string RequestOnce(string url, string method, string body,
        Dictionary<string, string> extraHeaders, out int httpCode)
    {
        httpCode = 0;
        try
        {
            using var req = new HttpRequestMessage(new HttpMethod(method), url);
            req.Headers.TryAddWithoutValidation("oauth2Token", AccessToken ?? "");
            req.Headers.TryAddWithoutValidation("teamId", UserId ?? "");
            req.Headers.TryAddWithoutValidation("uid", UserId ?? "");
            if (extraHeaders != null)
                foreach (var kv in extraHeaders) req.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
            if (body != null)
                req.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var resp = Client.Send(req);
            httpCode = (int)resp.StatusCode;
            using var sr = new StreamReader(resp.Content.ReadAsStream(), Encoding.UTF8);
            return sr.ReadToEnd();
        }
        catch (Exception ex)
        {
            httpCode = -1;
            return JsonSerializer.Serialize(new { ret = new { code = -1, msg = ex.Message } });
        }
    }

    public static void Download(string url, string target)
    {
        using var s = Client.GetStreamAsync(url).GetAwaiter().GetResult();
        using var fs = File.Create(target);
        s.CopyTo(fs);
    }

    public static string ToJson(object o) => JsonSerializer.Serialize(o);

    public static string GetStr(string json, string pattern)
    {
        var m = Regex.Match(json ?? "", pattern);
        return m.Success ? m.Groups[1].Value : "";
    }

    public static List<string> GetAll(string json, string pattern) =>
        Regex.Matches(json ?? "", pattern).Select(m => m.Groups[1].Value).ToList();

    public static string Msg(string json) => GetStr(json, "\"msg\"\\s*:\\s*\"([^\"]+)\"");

    public static void LoadAccount()
    {
        try
        {
            if (AccountFile.Length == 0 || !File.Exists(AccountFile)) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(AccountFile));
            var r = doc.RootElement;
            AccessToken = r.TryGetProperty("accessToken", out var a) ? a.GetString() ?? "" : "";
            UserId = r.TryGetProperty("userId", out var u) ? u.GetString() ?? "" : "";
            JwtToken = r.TryGetProperty("jwtToken", out var j) ? j.GetString() ?? "" : "";
            ParseProfile();
        }
        catch { }
    }

    public static void SaveAccount()
    {
        Expired = false;
        ParseProfile();
        try { File.Delete(AvatarCachePath); } catch { } // 换账号后重新下载头像
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AccountFile)!);
            File.WriteAllText(AccountFile, ToJson(new
            {
                accessToken = AccessToken, userId = UserId, teamId = UserId, jwtToken = JwtToken
            }));
            SecureFile.RestrictToOwner(AccountFile); // 令牌文件只允许本人读写
        }
        catch { }
    }

    // 日志里只显示令牌开头，避免泄露
    public static string Mask(string s) => string.IsNullOrEmpty(s) ? "" : (s.Length > 8 ? s[..8] + "..." : "***");
}
