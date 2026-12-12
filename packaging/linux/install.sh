#!/usr/bin/env bash
# Installs DesktopGridfinity for the current user (no root needed):
#   app files   → ~/.local/share/desktopgridfinity
#   launcher    → ~/.local/bin/desktopgridfinity
#   menu entry  → ~/.local/share/applications/desktopgridfinity.desktop
# Run ./install.sh --uninstall to remove it again (your settings in ~/.config/DesktopGridfinity are kept).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
DATA="${XDG_DATA_HOME:-$HOME/.local/share}"
APP_DIR="$DATA/desktopgridfinity"
BIN="$HOME/.local/bin/desktopgridfinity"
DESKTOP="$DATA/applications/desktopgridfinity.desktop"

if [[ "${1:-}" == "--uninstall" ]]; then
  rm -rf "$APP_DIR" "$BIN" "$DESKTOP" "${XDG_CONFIG_HOME:-$HOME/.config}/autostart/desktopgridfinity.desktop"
  for s in 48 128 256; do rm -f "$DATA/icons/hicolor/${s}x${s}/apps/desktopgridfinity.png"; done
  echo "DesktopGridfinity removed."
  exit 0
fi

rm -rf "$APP_DIR"
mkdir -p "$APP_DIR" "$(dirname "$BIN")" "$(dirname "$DESKTOP")"
cp -R "$HERE/app/." "$APP_DIR/"
chmod +x "$APP_DIR/DesktopGridfinity"
ln -sf "$APP_DIR/DesktopGridfinity" "$BIN"
cp -R "$HERE/icons/." "$DATA/icons/"
sed "s|^Exec=.*|Exec=\"$APP_DIR/DesktopGridfinity\"|" "$HERE/desktopgridfinity.desktop" > "$DESKTOP"
command -v update-desktop-database >/dev/null && update-desktop-database "$DATA/applications" || true
command -v gtk-update-icon-cache >/dev/null && gtk-update-icon-cache -q "$DATA/icons/hicolor" 2>/dev/null || true
echo "DesktopGridfinity installed. Start it from your app menu or run: $APP_DIR/DesktopGridfinity"
