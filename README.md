# 鸿蒙 HAP 安装助手

一个跨平台桌面工具：拖入 `.hap`，自动签名并安装到鸿蒙手机。

- 登录华为账号后，自动申请调试证书、注册设备、生成 Profile
- 换手机、包名不匹配、证书或 Profile 过期时自动重新生成
- 未签名的包点「仅安装」时，自动改走签名并安装
- 支持 macOS、Windows（含安装向导）、Linux

技术栈：C# / .NET 10 / Avalonia 12（Fluent 主题）。

## 使用前准备

1. 安装 DevEco Studio（或 DevEco 命令行工具）。程序会自动查找 `java`、`hap-sign-tool.jar`、`hdc`；找不到时可设置环境变量 `DEVECO_SDK_HOME` 指向 sdk 目录。
2. 手机打开开发者选项和 USB 调试，用数据线连接电脑。

## 编译与运行

```bash
dotnet build -c Debug
dotnet run
```

## 打包

```bash
./build-app.sh            # 全部平台
./build-app.sh mac        # macOS .app
./build-app.sh win        # Windows 免安装 zip + Setup.exe
./build-app.sh setup      # 只打 Windows Setup.exe
./build-app.sh linux      # Linux tar.gz
```

产物在 `dist/` 下，都自带 .NET 运行时。修改应用图标：改 `Ui/AppIcon.cs` 后运行 `./make-icons.sh`。

## 目录结构

| 目录 / 文件 | 内容 |
|---|---|
| `Core/` | 华为账号与云端接口、签名、HAP 解析、hdc 调用 |
| `Ui/` | 通用界面组件、图标、彩虹进度、背景 |
| `SetupWizard/` | Windows 安装 / 卸载向导 |
| `MainWindow*.cs` | 主窗口各页面 |
| `assets/` | 应用图标 |
| `build-app.sh` | 多平台打包脚本 |

## 签名材料存放位置

密钥、调试证书、Profile 和登录令牌保存在本机配置目录，不在项目里：

- macOS：`~/Library/Application Support/HapInstaller/store`
- Windows：`%AppData%\HapInstaller\store`
- Linux：`~/.config/HapInstaller/store`
