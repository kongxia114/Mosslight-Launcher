#!/usr/bin/env bash
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BIN_SRC="$HERE/Mosslight"
LAUNCH_SRC="$HERE/Mosslight.sh"
ICON_SRC="$HERE/mosslight.png"

if [[ ! -f "$BIN_SRC" ]]; then
  echo "找不到 Mosslight 可执行文件：$BIN_SRC" >&2
  exit 1
fi

LIB_DIR="$HOME/.local/lib/mosslight"
BIN_DIR="$HOME/.local/bin"
APP_DIR="$HOME/.local/share/applications"
ICON_DIR="$HOME/.local/share/icons/hicolor/256x256/apps"

mkdir -p "$LIB_DIR" "$BIN_DIR" "$APP_DIR" "$ICON_DIR"
install -m 0755 "$BIN_SRC" "$LIB_DIR/Mosslight"
if [[ -f "$LAUNCH_SRC" ]]; then
  install -m 0755 "$LAUNCH_SRC" "$LIB_DIR/Mosslight.sh"
fi
if [[ -f "$ICON_SRC" ]]; then
  install -m 0644 "$ICON_SRC" "$ICON_DIR/mosslight.png"
fi

cat > "$BIN_DIR/mosslight" <<EOF
#!/usr/bin/env bash
exec "$LIB_DIR/Mosslight.sh" "\$@"
EOF
chmod 0755 "$BIN_DIR/mosslight"

cat > "$APP_DIR/mosslight.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=Mosslight
Comment=Minecraft Launcher
Exec=$BIN_DIR/mosslight
Icon=mosslight
Terminal=false
Categories=Game;
StartupNotify=true
EOF

chmod 0644 "$APP_DIR/mosslight.desktop"

if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database "$APP_DIR" >/dev/null 2>&1 || true
fi

echo "已安装："
echo "  程序  $LIB_DIR/Mosslight"
echo "  启动  $BIN_DIR/mosslight（自动找 .NET 运行时）"
echo "  菜单项 $APP_DIR/mosslight.desktop"
echo "现在可以在应用菜单里搜 Mosslight 双击启动（或者终端执行 mosslight）。"
