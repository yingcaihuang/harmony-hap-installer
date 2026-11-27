#!/bin/bash
# 生成应用图标：assets/icon.png（1024）、assets/icon.icns（macOS）、assets/icon.ico（Windows）
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p assets
if ! dotnet build -c Debug -v quiet -nologo > "${TMPDIR:-/tmp}/hapinst_icon_build.log" 2>&1; then
  grep -E 'error' "${TMPDIR:-/tmp}/hapinst_icon_build.log" | sort -u | head -n 10
  echo "编译失败，未生成图标"; exit 1
fi
timeout 60 bin/Debug/net10.0/HapInstaller --render-icon "$PWD/assets/icon.png"

T="$(mktemp -d /tmp/hapinst_icon.XXXXXX)"
trap 'rm -rf "${T:?}"' EXIT

# macOS .icns
SET="$T/icon.iconset"; mkdir -p "$SET"
for s in 16 32 128 256 512; do
  sips -z $s $s assets/icon.png --out "$SET/icon_${s}x${s}.png" >/dev/null
  d=$((s * 2)); sips -z $d $d assets/icon.png --out "$SET/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns "$SET" -o assets/icon.icns

# Windows .ico（PNG 压缩的多尺寸条目）
for s in 16 24 32 48 64 128 256; do sips -z $s $s assets/icon.png --out "$T/ico_$s.png" >/dev/null; done
python3 - "$T" assets/icon.ico <<'EOF'
import struct, sys, os
src, out = sys.argv[1], sys.argv[2]
sizes = [16, 24, 32, 48, 64, 128, 256]
blobs = [open(os.path.join(src, f'ico_{s}.png'), 'rb').read() for s in sizes]
head = struct.pack('<HHH', 0, 1, len(sizes))
offset = 6 + 16 * len(sizes)
dirs = b''
for s, b in zip(sizes, blobs):
    dirs += struct.pack('<BBBBHHII', s % 256, s % 256, 0, 0, 1, 32, len(b), offset)
    offset += len(b)
open(out, 'wb').write(head + dirs + b''.join(blobs))
EOF
ls -l assets | tail -n +2 | awk '{print $5, $9}'
