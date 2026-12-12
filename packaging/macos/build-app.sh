#!/usr/bin/env bash
# Builds DesktopGridfinity.app for one macOS architecture and zips it.
#   packaging/macos/build-app.sh osx-arm64 [version]   (or osx-x64)
# Runs on macOS (uses sips, iconutil, codesign and ditto). The bundle is ad-hoc signed only: on first launch,
# right-click the app and choose Open (or run: xattr -dr com.apple.quarantine DesktopGridfinity.app).
set -euo pipefail

RID="${1:?usage: build-app.sh <osx-arm64|osx-x64> [version]}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
VERSION="${2:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/Directory.Build.props" | head -1)}"
OUT="$ROOT/artifacts/macos/$RID"
APP="$OUT/DesktopGridfinity.app"

rm -rf "$OUT"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"

dotnet publish "$ROOT/src/DesktopGridfinity.CrossPlatform/DesktopGridfinity.CrossPlatform.csproj" \
  --configuration Release --runtime "$RID" --self-contained true \
  -p:PublishSingleFile=false -p:UseAppHost=true \
  --output "$APP/Contents/MacOS"

sed "s/__VERSION__/$VERSION/g" "$ROOT/packaging/macos/Info.plist" > "$APP/Contents/Info.plist"

# App icon: build an .iconset from the app PNG (sips scales it to each size).
ICONSET="$OUT/DesktopGridfinity.iconset"
mkdir -p "$ICONSET"
SRC="$ROOT/src/DesktopGridfinity.CrossPlatform/Assets/icon.png"
for size in 16 32 128 256 512; do
  sips -z $size $size "$SRC" --out "$ICONSET/icon_${size}x${size}.png" >/dev/null
  double=$((size * 2))
  sips -z $double $double "$SRC" --out "$ICONSET/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/DesktopGridfinity.icns"
rm -rf "$ICONSET"

chmod +x "$APP/Contents/MacOS/DesktopGridfinity"
codesign --force --deep --sign - "$APP"

ditto -c -k --keepParent "$APP" "$OUT/DesktopGridfinity-$VERSION-$RID.zip"
echo "Built $OUT/DesktopGridfinity-$VERSION-$RID.zip"
