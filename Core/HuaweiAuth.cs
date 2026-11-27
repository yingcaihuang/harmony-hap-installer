using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace HapInstallerMac.Core;

// 华为账号登录：系统浏览器 + 本机回调（只监听 127.0.0.1）
public static class HuaweiAuth
{
    const string AuthBase = "https://cn.devecostudio.huawei.com/authrouter/auth/api";

    public static string Login(Action<string> log, CancellationToken ct = default)
    {
        int port = 3333 + Random.Shared.Next(1000);
        string tempToken = null;
        TcpListener listener = null, listener8888 = null;
        try
        {
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            try { listener8888 = new TcpListener(IPAddress.Loopback, 8888); listener8888.Start(); }
            catch { listener8888 = null; }

            log("请在弹出的浏览器中登录华为账号...");
            log("本地回调地址: http://127.0.0.1:" + port + "/callback");
            if (listener8888 != null) log("同时监听 8888 端口（DevEco 默认回调端口）");
            ProcessRunner.OpenWithSystem(
                "https://cn.devecostudio.huawei.com/console/DevEcoIDE/apply?port=" + port + LoginConfig.ApplyQuerySuffix);

            DateTime deadline = DateTime.Now.AddSeconds(120);
            DateTime hintAt = DateTime.Now.AddSeconds(20);
            while (DateTime.Now < deadline && tempToken == null)
            {
                if (ct.IsCancellationRequested) return "登录已取消";
                if (DateTime.Now >= hintAt)
                {
                    hintAt = DateTime.MaxValue;
                    log("仍未收到回调：请确认浏览器已跳转到 127.0.0.1:" + port + "/callback；");
                    log("若浏览器显示无法访问，请关闭系统代理后重试，或复制地址栏里的 tempToken 手动登录。");
                }
                TcpListener ready = listener.Pending() ? listener
                    : (listener8888 != null && listener8888.Pending() ? listener8888 : null);
                if (ready == null) { Thread.Sleep(200); continue; }
                string requestText = ReadRequest(ready);
                tempToken = ParseTempToken(requestText);
                if (tempToken != null) log("已收到华为回调，正在换取登录令牌...");
            }
        }
        catch (Exception ex)
        {
            return "登录失败: " + ex.Message;
        }
        finally
        {
            listener?.Stop();
            listener8888?.Stop();
        }
        if (tempToken == null) return "登录超时：未收到华为回调（浏览器需跳转到 127.0.0.1:" + port + "/callback）";
        return ExchangeTempToken(tempToken, log);
    }

    static string ReadRequest(TcpListener ready)
    {
        using TcpClient client = ready.AcceptTcpClient();
        using NetworkStream stream = client.GetStream();
        client.ReceiveTimeout = 3000;
        byte[] buf = new byte[16384];
        int total = 0;
        try
        {
            while (total < buf.Length)
            {
                int n = stream.Read(buf, total, buf.Length - total);
                if (n <= 0) break;
                total += n;
                if (!stream.DataAvailable)
                {
                    Thread.Sleep(150);
                    if (!stream.DataAvailable) break;
                }
            }
        }
        catch { }
        string text = Encoding.UTF8.GetString(buf, 0, total);
        bool favicon = text.Split('\n')[0].Contains("/favicon");
        byte[] resp;
        if (favicon)
            resp = Encoding.ASCII.GetBytes("HTTP/1.1 204 No Content\r\nConnection: close\r\n\r\n");
        else
        {
            string html = CallbackPage.Build(ParseTempToken(text) != null);
            resp = Encoding.UTF8.GetBytes(
                "HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: " +
                Encoding.UTF8.GetByteCount(html) + "\r\nConnection: close\r\n\r\n" + html);
        }
        try { stream.Write(resp, 0, resp.Length); } catch { }
        return favicon ? "" : text;
    }

    public static string ExchangeTempToken(string tempToken, Action<string> log)
    {
        log("tempToken: " + HuaweiHttp.Mask(tempToken));
        log("正在换取 jwtToken...");
        string jwtResp = HuaweiHttp.Request(
            AuthBase + "/temptoken/check?site=CN&tempToken=" + Uri.EscapeDataString(tempToken) + "&appid=1007&version=0.0.0",
            "GET", null, null, out int code);
        string jwt = HuaweiHttp.Msg(jwtResp);
        if (jwt.Length == 0)
        {
            // 接口可能直接返回裸 JWT
            string trimmed = jwtResp.Trim();
            if (trimmed.StartsWith("eyJ") && !trimmed.Contains(' ') && !trimmed.Contains('{')) jwt = trimmed;
        }
        if (jwt.Length == 0 || !jwt.StartsWith("eyJ"))
            return "登录失败：tempToken 无效（" + (jwt.Length > 0 ? jwt : "HTTP " + code) + "）";

        log("正在获取账号信息...");
        var headers = new Dictionary<string, string> { ["refresh"] = "false", ["jwtToken"] = jwt };
        string infoResp = HuaweiHttp.Request(AuthBase + "/jwToken/check", "GET", null, headers, out code);
        string at = HuaweiHttp.GetStr(infoResp, "\"accessToken\"\\s*:\\s*\"([^\"]+)\"");
        string uid = HuaweiHttp.GetStr(infoResp, "\"userId\"\\s*:\\s*\"([^\"]+)\"");
        if (at.Length == 0) return "登录失败：未获取到 accessToken（HTTP " + code + "）";
        HuaweiHttp.AccessToken = at;
        HuaweiHttp.UserId = uid;
        HuaweiHttp.JwtToken = jwt;
        HuaweiHttp.SaveAccount();
        log("登录成功: userId=" + uid);
        return "登录成功";
    }

    public static string Refresh(Action<string> log)
    {
        if (HuaweiHttp.JwtToken.Length == 0) return HuaweiHttp.LoggedIn ? "已导入保存账号: " + HuaweiHttp.UserId : "没有可刷新的 jwtToken";
        log("正在刷新账号有效期...");
        var headers = new Dictionary<string, string> { ["refresh"] = "true", ["jwtToken"] = HuaweiHttp.JwtToken };
        string resp = HuaweiHttp.Request(AuthBase + "/jwToken/check", "GET", null, headers, out _);
        string at = HuaweiHttp.GetStr(resp, "\"accessToken\"\\s*:\\s*\"([^\"]+)\"");
        string uid = HuaweiHttp.GetStr(resp, "\"userId\"\\s*:\\s*\"([^\"]+)\"");
        if (at.Length == 0)
        {
            log("刷新失败（token 可能已过期），将尝试使用原账号信息: " + HuaweiHttp.Msg(resp));
            return HuaweiHttp.LoggedIn ? "已导入保存账号: " + HuaweiHttp.UserId : "未找到可用账号";
        }
        HuaweiHttp.AccessToken = at;
        HuaweiHttp.UserId = uid;
        HuaweiHttp.SaveAccount();
        return "已刷新并登录: " + uid;
    }

    // 接口返回 401 时静默刷新令牌（不写令牌内容到日志）；netError 表示网络异常，无法判断令牌是否有效
    public static bool TryRefreshToken(out bool netError)
    {
        netError = false;
        if (HuaweiHttp.JwtToken.Length == 0) return false;
        var headers = new Dictionary<string, string> { ["refresh"] = "true", ["jwtToken"] = HuaweiHttp.JwtToken };
        string resp = HuaweiHttp.Request(AuthBase + "/jwToken/check", "GET", null, headers, out int code);
        if (code == -1) { netError = true; return false; }
        string at = HuaweiHttp.GetStr(resp, "\"accessToken\"\\s*:\\s*\"([^\"]+)\"");
        string uid = HuaweiHttp.GetStr(resp, "\"userId\"\\s*:\\s*\"([^\"]+)\"");
        if (at.Length == 0) return false;
        HuaweiHttp.AccessToken = at;
        if (uid.Length > 0) HuaweiHttp.UserId = uid;
        HuaweiHttp.SaveAccount();
        return true;
    }

    public static string ParseTempToken(string text)
    {
        text ??= "";
        var m = Regex.Match(text, "tempToken=([^&\\s\"']+)");
        if (m.Success) return Uri.UnescapeDataString(m.Groups[1].Value);
        m = Regex.Match(text, "\"tempToken\"\\s*:\\s*\"([^\"]+)\"");
        if (m.Success) return Uri.UnescapeDataString(m.Groups[1].Value);
        string trimmed = text.Trim();
        if (trimmed.Length > 8 && !trimmed.Contains('=') && !trimmed.Contains('{') &&
            !trimmed.Contains("://") && !trimmed.Contains("/callback") &&
            !trimmed.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("GET ") && !trimmed.StartsWith("POST "))
            return Uri.UnescapeDataString(trimmed);
        return null;
    }
}
