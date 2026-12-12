#!/usr/bin/env bash
# Builds a self-contained Linux tarball:  packaging/linux/build-tarball.sh linux-x64 [version]   (or linux-arm64)
set -euo pipefail
RID="${1:?usage: build-tarball.sh <linux-x64|linux-arm64> [version]}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
VERSION="${2:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/Directory.Build.props" | head -1)}"
NAME="DesktopGridfinity-$VERSION-$RID"
OUT="$ROOT/artifacts/linux"
STAGE="$OUT/$NAME"

rm -rf "$STAGE"
mkdir -p "$STAGE/app"
dotnet publish "$ROOT/src/DesktopGridfinity.CrossPlatform/DesktopGridfinity.CrossPlatform.csproj" \
  --configuration Release --runtime "$RID" --self-contained true -p:PublishSingleFile=false \
  --output "$STAGE/app"
cp "$ROOT/packaging/linux/desktopgridfinity.desktop" "$ROOT/packaging/linux/install.sh" "$STAGE/"
cp -R "$ROOT/packaging/linux/icons" "$STAGE/icons"
chmod +x "$STAGE/install.sh" "$STAGE/app/DesktopGridfinity"
tar -C "$OUT" -czf "$OUT/$NAME.tar.gz" "$NAME"
echo "Built $OUT/$NAME.tar.gz"
