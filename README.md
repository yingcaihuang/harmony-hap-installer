# 鸿蒙 HAP 安装助手

一个跨平台桌面工具：拖入 `.hap`，自动签名并安装到鸿蒙手机。

- 登录华为账号后，自动申请调试证书、注册设备、生成 Profile
- 换手机、包名不匹配、证书或 Profile 过期时自动重新生成
- 未签名的包点「仅安装」时，自动改走签名并安装
- 支持 macOS、Windows（含安装向导）、Linux

技术栈：C# / .NET 10 / Avalonia 12（Fluent 主题）。

**下载**：[Releases 页面](https://github.com/yingcaihuang/harmony-hap-installer/releases/latest)（Windows 安装程序 / 免安装 zip、macOS、Linux）

## 截图

> 截图里的账号、用户 ID、包名都是演示数据。

### 一键签名并安装

点「签名并安装」后，彩虹圆环和进度条按 6 个步骤推进：检查密钥 → 调试证书 → 注册设备 → 生成 Profile → 签名 → 安装。成功后全部变绿，失败时变红，并停在出错的那一步。

| 安装中 | 安装成功 | 安装失败 |
|---|---|---|
| ![安装中](docs/screenshots/app-installing.png) | ![安装成功](docs/screenshots/app-success.png) | ![安装失败](docs/screenshots/app-failed.png) |

### 华为账号与日志

| 华为账号 | 运行日志 |
|---|---|
| ![华为账号](docs/screenshots/app-account.png) | ![运行日志](docs/screenshots/app-log.png) |

### Windows 安装向导

只装给当前用户，不需要管理员权限。可以选择安装位置、桌面快捷方式和开始菜单，安装进度按真实复制的字节数显示。

| 欢迎 | 安装选项 |
|---|---|
| ![欢迎](docs/screenshots/setup-welcome.png) | ![安装选项](docs/screenshots/setup-options.png) |
| **正在安装** | **安装完成** |
| ![正在安装](docs/screenshots/setup-installing.png) | ![安装完成](docs/screenshots/setup-done.png) |

### 卸载向导

在「设置 → 应用」里卸载时打开。可以选择保留配置和签名材料，重新安装后不用重新申请调试证书。

| 确认卸载 | 正在卸载 | 卸载完成 |
|---|---|---|
| ![确认卸载](docs/screenshots/uninstall-confirm.png) | ![正在卸载](docs/screenshots/uninstall-removing.png) | ![卸载完成](docs/screenshots/uninstall-done.png) |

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

## 重新生成截图

截图模式会自动开启演示数据：隐藏头像、昵称、用户 ID，本机路径显示成 `~`。

```bash
dotnet build -c Debug
APP=bin/Debug/net10.0/HapInstaller
$APP --snapshot shots/readme --pages install,account,log --demo-progress running   # 主程序
$APP --setup --snapshot shots/setup                                                  # 安装向导
$APP --uninstall --snapshot shots/uninst                                             # 卸载向导
```

截图输出在 `shots/`（不提交），挑好的复制到 `docs/screenshots/`。平时运行时加 `--demo`，也可以用演示数据打开界面。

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
