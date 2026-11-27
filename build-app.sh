#!/bin/bash
# 打包：./build-app.sh [mac|win|setup|linux|all]...   不带参数等于 all（win 包含免安装 zip 和 Setup.exe）
# 产物都是自包含的（自带 .NET 运行时），放在 dist/ 下
set -euo pipefail
cd "$(dirname "$0")"
ROOT="$(pwd)"
VERSION=1.0.0
TARGETS=("$@")
[ ${#TARGETS[@]} -eq 0 ] && TARGETS=(all)

# 在 /tmp 里组装：~/Documents 等同步目录会回写扩展属性，导致 codesign 失败、压缩包里混入 ._ 文件
STAGE="$(mktemp -d /tmp/hapinst_stage.XXXXXX)"
trap 'rm -rf "${STAGE:?}"' EXIT
mkdir -p dist

publish() { # $1=RID $2=输出目录
  dotnet publish "$ROOT/HapInstallerMac.csproj" -c Release -r "$1" --self-contained true -p:Version="$VERSION" -o "$2" -v quiet -nologo
  rm -f "$2"/*.pdb
}

readme() { # $1=目标目录 $2=平台说明
  # 文件名用英文：zip 里的中文文件名在 Windows 资源管理器中可能显示为乱码
  cat > "$1/README.txt" <<EOF
鸿蒙 HAP 安装助手 v$VERSION

1. 先安装 DevEco Studio（或 DevEco 命令行工具），程序会自动查找 java、hap-sign-tool.jar、hdc。
   找不到时，可设置环境变量 DEVECO_SDK_HOME 指向 sdk 目录。
2. 手机打开开发者选项和 USB 调试，用数据线连接电脑。
3. 打开程序，登录华为账号，把 .hap 拖进窗口，点“签名并安装”。

$2
EOF
}

build_mac() {
  local RID; if [ "$(uname -m)" = "arm64" ]; then RID=osx-arm64; else RID=osx-x64; fi
  echo ">> macOS ($RID)"
  local SAPP="$STAGE/HapInstaller.app"
  mkdir -p "$SAPP/Contents/MacOS" "$SAPP/Contents/Resources"
  publish "$RID" "$SAPP/Contents/MacOS"
  cat > "$SAPP/Contents/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>HapInstaller</string>
  <key>CFBundleDisplayName</key><string>鸿蒙 HAP 安装助手</string>
  <key>CFBundleIdentifier</key><string>local.hapinstaller.mac</string>
  <key>CFBundleExecutable</key><string>HapInstaller</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleVersion</key><string>1.0.0</string>
  <key>CFBundleShortVersionString</key><string>1.0.0</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>CFBundleIconFile</key><string>icon</string>
</dict>
</plist>
EOF
  [ -f "$ROOT/assets/icon.icns" ] && cp "$ROOT/assets/icon.icns" "$SAPP/Contents/Resources/icon.icns"
  xattr -cr "$SAPP"
  if codesign --force --deep -s - "$SAPP" 2>"$STAGE/codesign.log"; then echo "codesign ok"
  else echo "codesign 失败: $(tail -n 1 "$STAGE/codesign.log")"; fi
  rm -rf "$ROOT/dist/HapInstaller.app"
  ditto --noextattr --norsrc "$SAPP" "$ROOT/dist/HapInstaller.app"
  codesign --verify --deep "$ROOT/dist/HapInstaller.app" && echo "verify ok" || echo "verify 失败"
  echo "已生成: dist/HapInstaller.app"
}

build_win() {
  echo ">> Windows (win-x64)"
  local NAME="HapInstaller-$VERSION-win-x64"
  publish win-x64 "$STAGE/$NAME"
  readme "$STAGE/$NAME" "Windows：解压后双击 HapInstaller.exe。首次运行若出现 SmartScreen 提示，点“更多信息 → 仍要运行”。"
  rm -f "$ROOT/dist/$NAME.zip"
  (cd "$STAGE" && zip -qrX "$ROOT/dist/$NAME.zip" "$NAME")
  echo "已生成: dist/$NAME.zip"
}

build_win_setup() {
  echo ">> Windows 安装程序 (win-x64)"
  local OUT="$STAGE/setup-win-x64"
  # 单文件：运行时和原生库都打进一个 exe。文件名含 Setup 时运行安装向导，装好后复制为 HapInstaller.exe
  dotnet publish "$ROOT/HapInstallerMac.csproj" -c Release -r win-x64 --self-contained true \
    -p:Version="$VERSION" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "$OUT" -v quiet -nologo
  local NAME="HapInstaller-$VERSION-win-x64-Setup.exe"
  local EXTRA; EXTRA=$(ls "$OUT" | grep -v '^HapInstaller.exe$' || true)
  if [ -n "$EXTRA" ]; then echo "注意：单文件之外还有: $EXTRA"; fi
  cp "$OUT/HapInstaller.exe" "$ROOT/dist/$NAME"
  echo "已生成: dist/$NAME"
}

build_linux() {
  echo ">> Linux (linux-x64)"
  local NAME="HapInstaller-$VERSION-linux-x64"
  publish linux-x64 "$STAGE/$NAME"
  chmod +x "$STAGE/$NAME/HapInstaller"
  [ -f "$ROOT/assets/icon.png" ] && cp "$ROOT/assets/icon.png" "$STAGE/$NAME/icon.png"
  readme "$STAGE/$NAME" "Linux：解压后运行 ./HapInstaller。若无法打开浏览器，请安装 xdg-utils；USB 连接手机可能需要配置 udev 规则。"
  rm -f "$ROOT/dist/$NAME.tar.gz"
  (cd "$STAGE" && COPYFILE_DISABLE=1 tar --no-mac-metadata -czf "$ROOT/dist/$NAME.tar.gz" "$NAME")
  echo "已生成: dist/$NAME.tar.gz"
}

for t in "${TARGETS[@]}"; do
  case "$t" in
    mac) build_mac ;;
    win) build_win; build_win_setup ;;
    setup) build_win_setup ;;
    linux) build_linux ;;
    all) build_mac; build_win; build_win_setup; build_linux ;;
    *) echo "未知平台: $t（可选 mac / win / setup / linux / all）"; exit 1 ;;
  esac
done
