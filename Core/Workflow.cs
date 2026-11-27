namespace HapInstallerMac.Core;

public enum StepState { Pending, Running, Done, Failed }
public enum InstallResult { Ok, NeedsSign, Failed }

// 业务流程编排：界面只负责调用这里（都是同步方法，界面在后台线程里调用）
public class Workflow
{
    public readonly Settings S;
    public AppInfo Info;
    public string HapPath = "";
    readonly Action<string> log;
    readonly HashSet<string> aclBlacklist = new(StringComparer.OrdinalIgnoreCase);

    // 签名并安装的 6 个步骤；StepChanged 在后台线程触发
    public static readonly string[] StepNames = { "检查密钥", "调试证书", "注册设备", "生成 Profile", "签名", "安装" };
    public event Action<int, StepState> StepChanged;
    int curStep = -1;
    void Begin(int i) { curStep = i; StepChanged?.Invoke(i, StepState.Running); }
    void Done(int i) { StepChanged?.Invoke(i, StepState.Done); }
    void Fail() { if (curStep >= 0) StepChanged?.Invoke(curStep, StepState.Failed); }

    public Workflow(Settings s, Action<string> log)
    {
        S = s;
        this.log = log;
        HuaweiHttp.Log = log;
        HuaweiHttp.AccountFile = Path.Combine(S.StoreDir, "userInfo.json");
        HuaweiHttp.LoadAccount();
    }

    public bool LoadHap(string path)
    {
        Info = HapPackage.Read(path);
        if (Info == null || Info.Bundle.Length == 0)
        {
            Info = null;
            log("读取失败（可能不是有效的 HAP）: " + path);
            return false;
        }
        HapPath = path;
        S.LastHap = path;
        aclBlacklist.Clear();
        log("读取成功: " + Info.Bundle + " " + Info.VersionName);
        if (S.AutoProfile)
        {
            string p = FindProfile(Info.Bundle);
            if (p != null) { S.Profile = p; log("自动匹配 Profile: " + p); }
            else log("还没有 " + Info.Bundle + " 的 Profile，签名时会自动生成（需先登录）");
        }
        return true;
    }

    public string FindProfile(string bundle)
    {
        try
        {
            string file = Path.Combine(S.StoreDir, bundle.Replace('.', '_') + ".p7b");
            if (File.Exists(file)) return file;
            foreach (string f in Directory.GetFiles(S.StoreDir, "*.p7b"))
                if (Path.GetFileNameWithoutExtension(f).Replace('_', '.').Equals(bundle, StringComparison.OrdinalIgnoreCase))
                    return f;
        }
        catch { }
        return null;
    }

    // 调试证书过期：删掉本地证书记录和该包名的 Profile，让后续流程重新申请（需已登录）
    void DropExpiredCert()
    {
        string cer = Path.Combine(S.StoreDir, "hmos-debug.cer");
        var end = CertInfo.NotAfter(cer);
        if (end == null) return;
        if (end >= DateTime.Now)
        {
            if (end < DateTime.Now.AddDays(7)) log("提示：调试证书将于 " + end.Value.ToString("yyyy-MM-dd") + " 过期");
            return;
        }
        if (!HuaweiHttp.LoggedIn)
        {
            log("调试证书已于 " + end.Value.ToString("yyyy-MM-dd") + " 过期，请先登录华为账号以重新申请");
            return;
        }
        log("调试证书已于 " + end.Value.ToString("yyyy-MM-dd") + " 过期，将重新申请证书和 Profile");
        foreach (string f in new[] { cer, Path.Combine(S.StoreDir, "cert_id.txt"), FindProfile(Info.Bundle) })
            if (f != null) try { File.Delete(f); } catch { }
    }

    // 检查现有 Profile 是否还能用；能用返回 null，否则返回原因。读不出内容时视为能用
    string ProfileProblem(string path)
    {
        var p = ProfileInfo.Read(path);
        if (p == null) return null;
        if (p.NotAfter != null && p.NotAfter < DateTime.Now)
            return "Profile 已于 " + p.NotAfter.Value.ToString("yyyy-MM-dd") + " 过期";
        if (p.Bundle.Length > 0 && !p.Bundle.Equals(Info.Bundle, StringComparison.OrdinalIgnoreCase))
            return "Profile 的包名（" + p.Bundle + "）与安装包不一致";
        if (p.DeviceIds.Count > 0)
        {
            string udid = Hdc.GetUdid(S);
            if (udid.Length > 0 && !p.DeviceIds.Contains(udid, StringComparer.OrdinalIgnoreCase))
                return "当前手机不在 Profile 的设备列表里（可能换了手机）";
        }
        if (p.NotAfter != null && p.NotAfter < DateTime.Now.AddDays(7))
            log("提示：Profile 将于 " + p.NotAfter.Value.ToString("yyyy-MM-dd") + " 过期");
        return null;
    }

    // 返回空字符串表示成功
    public string AutoCreateProfile()
    {
        if (Info == null) return "请先选择 HAP 文件";
        if (!HuaweiHttp.LoggedIn)
            return HuaweiHttp.Expired ? "华为账号登录已失效，请到「账号」页重新登录" : "未登录华为账号，请先登录";
        try
        {
            log("开始自动生成 Profile ...");
            Begin(0);
            string err = Signer.EnsureLocalKeypair(S, log);
            if (err.Length > 0) return err;
            Done(0);
            Begin(1);
            err = HuaweiCloud.EnsureCert(S.StoreDir, log, out string certId);
            if (err.Length > 0) return err;
            S.Cert = Path.Combine(S.StoreDir, "hmos-debug.cer");
            Done(1);
            Begin(2);
            string udid = Hdc.GetUdid(S);
            if (udid.Length == 0) return "获取设备 UDID 失败（请确认设备已连接、已解锁并开启了开发者调试）";
            var deviceIds = HuaweiCloud.EnsureDevice(udid, log);
            Done(2);
            Begin(3);
            var acl = Info.Permissions.Where(p => DefaultAcl.Set.Contains(p) && !aclBlacklist.Contains(p)).Distinct().ToList();
            log("Profile 权限清单: " + (acl.Count > 0 ? string.Join(", ", acl) : "(无受限权限)"));
            err = HuaweiCloud.CreateProfile(Info.Bundle, acl, deviceIds, certId, S.StoreDir, log);
            if (err.Length > 0) return err;
            string profile = FindProfile(Info.Bundle);
            if (profile != null) S.Profile = profile;
            S.Save();
            Done(3);
            return "";
        }
        catch (Exception ex) { return ex.Message; }
    }

    // 返回是否安装成功
    public bool SignAndInstall(bool launch)
    {
        curStep = -1;
        if (Info == null || !File.Exists(HapPath)) { log("请先选择 HAP 文件"); return false; }
        Begin(0);
        DropExpiredCert();
        bool generated = false;
        if (S.AutoProfile)
        {
            string existing = FindProfile(Info.Bundle);
            string why = existing == null ? "该包名没有 Profile" : ProfileProblem(existing);
            if (why == null) S.Profile = existing;
            else if (existing != null && !HuaweiHttp.LoggedIn)
            {
                log(why + "；未登录华为账号，无法重新生成，先用现有 Profile（安装可能失败）");
                S.Profile = existing;
            }
            else
            {
                log(why + "，尝试自动生成...");
                string gen = AutoCreateProfile();
                if (gen.Length > 0) { log("自动生成失败: " + gen); Fail(); return false; }
                generated = true;
            }
        }
        if (!generated)
        {
            // 复用现有签名材料：密钥、设备、Profile 直接算完成，只同步一下证书
            Done(0);
            Begin(1);
            if (HuaweiHttp.LoggedIn && File.Exists(Path.Combine(S.StoreDir, "hmos.csr")))
            {
                string certErr = HuaweiCloud.EnsureCert(S.StoreDir, log, out _);
                if (certErr.Length == 0) S.Cert = Path.Combine(S.StoreDir, "hmos-debug.cer");
                else log("证书同步失败: " + certErr);
            }
            Done(1);
            Begin(2); Done(2);
            Begin(3); Done(3);
        }

        // 每次签名用独立的临时目录，流程结束后整体删除
        string work = Path.Combine(Path.GetTempPath(), "hapinst_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try { return SignInstallLoop(HapPath, work, launch); }
        finally { try { Directory.Delete(work, true); } catch { } }
    }

    bool SignInstallLoop(string input, string work, bool launch)
    {
        for (int round = 0; round < 6; round++)
        {
            Begin(4);
            string outHap = Path.Combine(work, Info.Bundle + "_signed" + (round > 0 ? "_retry" + round : "") + ".hap");
            string err = Signer.Sign(S, input, outHap, Info.MinApi, log);
            if (err.Length > 0) { log(err); Fail(); return false; }
            Done(4);
            Begin(5);
            log("开始安装: " + outHap);
            string outText = Hdc.Install(S, outHap, out bool ok);
            if (outText.Length > 0) log(outText);
            if (ok)
            {
                Done(5);
                log("安装成功！");
                if (launch) Launch();
                return true;
            }
            string perm = Hdc.RejectedPermission(outText);
            if (perm == null || aclBlacklist.Contains(perm)) break;
            log("权限授予失败: " + perm + "，从安装包中剔除该权限后重试...");
            aclBlacklist.Add(perm);
            string repacked = HapPackage.RepackWithoutPermission(input, perm, log, work);
            if (repacked == null) break;
            input = repacked;
        }
        Fail();
        log("安装失败，请检查设备连接 / 解锁状态，或查看上面的错误信息");
        return false;
    }

    public InstallResult InstallOnly()
    {
        if (!File.Exists(HapPath)) { log("请先选择 HAP 文件"); return InstallResult.Failed; }
        log("开始安装: " + HapPath);
        string outText = Hdc.Install(S, HapPath, out bool ok);
        if (outText.Length > 0) log(outText);
        if (ok) { log("安装成功！"); Launch(); return InstallResult.Ok; }
        if (Hdc.IsSignatureError(outText))
        {
            log("这个安装包没有签名，或签名不能在这台手机上使用，需要先签名");
            return InstallResult.NeedsSign;
        }
        log("安装失败，请检查设备连接 / 解锁状态，或查看上面的错误信息");
        return InstallResult.Failed;
    }

    public void Uninstall()
    {
        if (Info == null) { log("请先选择 HAP 文件以获取包名"); return; }
        log("卸载: " + Info.Bundle);
        log(Hdc.Uninstall(S, Info.Bundle));
    }

    public void Launch()
    {
        if (Info == null) { log("请先选择 HAP 文件以获取包名"); return; }
        log(Hdc.Launch(S, Info.Bundle, Info.MainAbility));
    }
}
