namespace HapInstallerMac.Core;

// 浏览器登录回调页（http://127.0.0.1:端口/callback 返回的 HTML）
// 用占位符替换而不是字符串内插：CSS 里大量 { } 会和内插语法冲突
public static class CallbackPage
{
    public static string Build(bool ok)
    {
        string steps = ok
            ? "<li class=\"on\"><span class=\"dot\">✓</span>华为账号授权完成</li>" +
              "<li class=\"on\"><span class=\"dot spin\"></span>应用正在完成登录</li>" +
              "<li><span class=\"dot\">3</span>回到应用查看登录状态</li>"
            : "<li class=\"on\"><span class=\"dot\">1</span>回到鸿蒙 HAP 安装助手</li>" +
              "<li class=\"on\"><span class=\"dot\">2</span>重新点击「华为账号登录」</li>" +
              "<li class=\"on\"><span class=\"dot\">3</span>仍不行：复制地址栏的 tempToken 手动登录</li>";
        string script = !ok ? "" :
            "<script>let n=5;const h=document.getElementById('hint');const t=setInterval(()=>{n--;if(n>0){h.textContent=n+' 秒后自动关闭此页面';return}clearInterval(t);window.close();setTimeout(()=>{h.textContent='可以关闭此页面，回到应用继续操作'},300)},1000)</script>";

        return Template
            .Replace("__ACCENT__", ok ? "#22C55E" : "#F59E0B")
            .Replace("__ACCENT2__", ok ? "#16A34A" : "#D97706")
            .Replace("__ICON__", ok ? "M15 27 l7 7 l15 -16" : "M26 15 v13 M26 36 v1")
            .Replace("__TITLE__", ok ? "授权成功" : "未收到授权信息")
            .Replace("__DESC__", ok ? "已完成华为账号授权，<span class=\"nw\">鸿蒙 HAP 安装助手</span>正在为你登录。"
                                    : "这次回调里没有找到登录凭证，可能是登录被取消或页面跳转不完整。")
            .Replace("__STEPS__", steps)
            .Replace("__HINT__", ok ? "5 秒后自动关闭此页面" : "可以关闭此页面")
            .Replace("__SCRIPT__", script);
    }

    const string Template = """
<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>__TITLE__ · 鸿蒙 HAP 安装助手</title>
<style>
:root{--bg:#F3F4F6;--card:#fff;--text:#111827;--sub:#6B7280;--muted:#9CA3AF;--line:#E5E7EB;--tile:#F4F6FB;--accent:__ACCENT__;--accent2:__ACCENT2__}
@media (prefers-color-scheme:dark){:root{--bg:#0F1115;--card:#171A21;--text:#F3F4F6;--sub:#9CA3AF;--muted:#6B7280;--line:#262A33;--tile:#1F232C}}
*{box-sizing:border-box;margin:0;padding:0}
body{min-height:100vh;display:flex;align-items:center;justify-content:center;padding:24px;background:var(--bg);color:var(--text);font:15px/1.6 -apple-system,BlinkMacSystemFont,"PingFang SC","Microsoft YaHei","Segoe UI",sans-serif;overflow:hidden}
.glow{position:fixed;width:560px;height:560px;border-radius:50%;filter:blur(90px);opacity:.35;z-index:0}
.g1{background:#60A5FA;top:-220px;left:-160px}.g2{background:var(--accent);bottom:-240px;right:-160px;opacity:.25}
.card{position:relative;z-index:1;width:100%;max-width:440px;background:var(--card);border:1px solid var(--line);border-radius:24px;padding:40px 36px 28px;text-align:center;box-shadow:0 24px 60px -24px rgba(15,23,42,.25);animation:up .5s cubic-bezier(.2,.8,.2,1) both}
.brand{display:inline-flex;align-items:center;gap:8px;font-size:13px;color:var(--sub);margin-bottom:28px}
.logo{width:26px;height:26px;border-radius:8px;background:#EAF2FF;display:grid;place-items:center}
.logo svg{width:15px;height:15px;stroke:#3B82F6;fill:none;stroke-width:2;stroke-linejoin:round}
.badge{position:relative;width:84px;height:84px;margin:0 auto 22px}
.badge::before{content:"";position:absolute;inset:0;border-radius:50%;background:var(--accent);opacity:.18;animation:pulse 2.4s ease-out infinite}
.badge .c{position:absolute;inset:8px;border-radius:50%;background:linear-gradient(135deg,var(--accent),var(--accent2));display:grid;place-items:center;box-shadow:0 10px 24px -8px var(--accent);animation:pop .5s .15s cubic-bezier(.3,1.6,.5,1) both}
.c svg{width:38px;height:38px;fill:none;stroke:#fff;stroke-width:4.5;stroke-linecap:round;stroke-linejoin:round;stroke-dasharray:40;stroke-dashoffset:40;animation:draw .45s .5s ease-out forwards}
h1{font-size:24px;font-weight:650;letter-spacing:.5px}
.desc{color:var(--sub);margin-top:8px;text-wrap:balance}
.nw{white-space:nowrap}
ul{list-style:none;text-align:left;margin:26px 0 22px;padding:16px 18px;border-radius:16px;background:var(--tile);display:grid;gap:12px}
li{display:flex;align-items:center;gap:12px;font-size:14px;color:var(--sub)}
li.on{color:var(--text)}
.dot{flex:none;width:22px;height:22px;border-radius:50%;display:grid;place-items:center;font-size:12px;font-weight:700;background:var(--line);color:var(--sub)}
li.on .dot{background:var(--accent);color:#fff}
.dot.spin{background:transparent!important;border:2.5px solid var(--line);border-top-color:#3B82F6;animation:spin .8s linear infinite}
.hint{font-size:13px;color:var(--muted)}
.foot{margin-top:22px;padding-top:16px;border-top:1px solid var(--line);font-size:12px;color:var(--muted)}
@keyframes up{from{opacity:0;transform:translateY(16px) scale(.98)}to{opacity:1;transform:none}}
@keyframes pop{from{transform:scale(.4);opacity:0}to{transform:scale(1);opacity:1}}
@keyframes draw{to{stroke-dashoffset:0}}
@keyframes pulse{0%{transform:scale(.85);opacity:.35}70%{transform:scale(1.35);opacity:0}100%{opacity:0}}
@keyframes spin{to{transform:rotate(360deg)}}
@media (prefers-reduced-motion:reduce){*{animation:none!important}.c svg{stroke-dashoffset:0}}
</style></head><body>
<div class="glow g1"></div><div class="glow g2"></div>
<main class="card">
<div class="brand"><span class="logo"><svg viewBox="0 0 24 24"><path d="M13 2 L4 14 L11 14 L10 22 L19 10 L12 10 Z"/></svg></span>鸿蒙 HAP 安装助手</div>
<div class="badge"><div class="c"><svg viewBox="0 0 52 52"><path d="__ICON__"/></svg></div></div>
<h1>__TITLE__</h1>
<p class="desc">__DESC__</p>
<ul>__STEPS__</ul>
<p class="hint" id="hint">__HINT__</p>
<div class="foot">此页面由本机程序提供，只在 127.0.0.1 上运行</div>
</main>
__SCRIPT__
</body></html>
""";
}
