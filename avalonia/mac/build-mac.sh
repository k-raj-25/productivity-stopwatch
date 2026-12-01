#!/bin/bash
# Builds "Productivity Stopwatch.app" for Apple Silicon (arm64) and Intel (x64) Macs and wraps each in a .dmg.
# Run on a Mac from anywhere:   ./mac/build-mac.sh          (both)
#                               ./mac/build-mac.sh arm64    (just one)
# Needs the .NET 8 SDK (https://dotnet.microsoft.com/download/dotnet/8.0) and the Xcode command line tools
# (xcode-select --install) for codesign / iconutil / hdiutil.
# The app is ad-hoc signed only (no Apple Developer ID), so see README "Opening on a Mac" for the Gatekeeper step.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

APP_NAME="Productivity Stopwatch"
EXE="ProductivityStopwatch"
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/ProductivityStopwatch.csproj | head -1)"
ARCHES=("${@:-arm64 x64}")
ARCHES=(${ARCHES[*]})

command -v dotnet >/dev/null || { echo "The .NET 8 SDK is not installed. Get it from https://dotnet.microsoft.com/download/dotnet/8.0"; exit 1; }

BUILD="$ROOT/build/mac"
DIST="$ROOT/dist"
mkdir -p "$BUILD" "$DIST"

# ---- App icon (.icns) from the 1024px tile ----
ICONSET="$BUILD/AppIcon.iconset"
rm -rf "$ICONSET"; mkdir -p "$ICONSET"
for s in 16 32 128 256 512; do
  sips -z $s $s           mac/AppIcon-1024.png --out "$ICONSET/icon_${s}x${s}.png"    >/dev/null
  sips -z $((s*2)) $((s*2)) mac/AppIcon-1024.png --out "$ICONSET/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$BUILD/AppIcon.icns"

for ARCH in "${ARCHES[@]}"; do
  RID="osx-$ARCH"
  echo "==> Building $RID"
  OUT="$BUILD/$RID"
  rm -rf "$OUT"
  dotnet publish src -c Release -r "$RID" --self-contained true -p:UseAppHost=true -o "$OUT/publish"

  BUNDLE="$OUT/$APP_NAME.app"
  mkdir -p "$BUNDLE/Contents/MacOS" "$BUNDLE/Contents/Resources"
  cp -R "$OUT/publish/." "$BUNDLE/Contents/MacOS/"
  rm -f "$BUNDLE/Contents/MacOS/"*.pdb
  sed "s/__VERSION__/$VERSION/g" mac/Info.plist > "$BUNDLE/Contents/Info.plist"
  cp "$BUILD/AppIcon.icns" "$BUNDLE/Contents/Resources/AppIcon.icns"
  chmod +x "$BUNDLE/Contents/MacOS/$EXE"

  # Ad-hoc signature: required for arm64 code to run at all; not a Developer ID signature.
  codesign --force --deep --sign - "$BUNDLE"

  echo "==> Making the .dmg"
  STAGE="$OUT/dmg"
  rm -rf "$STAGE"; mkdir -p "$STAGE"
  cp -R "$BUNDLE" "$STAGE/"
  ln -s /Applications "$STAGE/Applications"
  DMG="$DIST/ProductivityStopwatch-$VERSION-mac-$ARCH.dmg"
  rm -f "$DMG"
  hdiutil create -volname "$APP_NAME" -srcfolder "$STAGE" -ov -format UDZO "$DMG" >/dev/null
  echo "    $DMG"
done

echo "Done. The .app bundles are in build/mac/osx-*/ and the disk images in dist/."
