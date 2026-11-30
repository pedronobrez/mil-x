#!/usr/bin/env bash
# Packages the published desktop app as a double-clickable macOS application bundle.
#
#   scripts/make-app-bundle.sh [osx-arm64|osx-x64] [--skip-publish] [--test]
#       -> dist/MIL-X.app
#
#   --test builds "MIL-X Test.app" instead: its own name and bundle identifier, its own settings
#   folder (~/.config/MIL-X-test), and no claim on any document type, so it installs beside the
#   official MIL-X.app without touching it, its recent projects or its file associations.
#
# The bundle is self-contained (its own .NET runtime, the SCIEX plugin when vendor/sciex is
# present) and ad-hoc signed, which is what macOS requires to launch an arm64 binary. It is not
# notarised, so the first launch still needs Finder's right-click > Open.
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"

RID=""
SKIP_PUBLISH=0
TEST_BUILD=0
for arg in "$@"; do
  case "$arg" in
    --skip-publish) SKIP_PUBLISH=1 ;;
    --test) TEST_BUILD=1 ;;
    *) RID="$arg" ;;
  esac
done
if [ -z "$RID" ]; then
  case "$(uname -m)" in
    arm64) RID=osx-arm64 ;; x86_64) RID=osx-x64 ;;
    *) echo "unsupported architecture $(uname -m)"; exit 1 ;;
  esac
fi
[ "$(uname -s)" = "Darwin" ] || { echo "application bundles can only be built on macOS"; exit 1; }

# the version is stamped once, in Directory.Build.props; the application reads the same number
VERSION="${MILX_VERSION:-$(sed -n 's/.*<Version>\([^<]*\)<\/Version>.*/\1/p' "$ROOT/Directory.Build.props" | head -1)}"
VERSION="${VERSION:-0.0.0}"
PUBLISH="$ROOT/dist/milx-desktop-$RID"
APP_NAME="MIL-X"
BUNDLE_ID="io.github.pedronobrez.milx"
if [ "$TEST_BUILD" = "1" ]; then
  APP_NAME="MIL-X Test"
  BUNDLE_ID="io.github.pedronobrez.milx.test"
fi
APP="$ROOT/dist/$APP_NAME.app"

# 1. the published, self-contained application ------------------------------------------------
if [ "$SKIP_PUBLISH" = "0" ]; then
  "$HERE/build-gui.sh" "$RID"
fi
[ -x "$PUBLISH/MIL-X" ] || { echo "no published app at $PUBLISH (drop --skip-publish)"; exit 1; }

# 2. the icon ----------------------------------------------------------------------------------
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
ICONSET="$WORK/MIL-X.iconset"
mkdir -p "$ICONSET"
python3 "$ROOT/tools/make_icon.py" --out "$WORK/icon-1024.png" --size 1024 --variant milx >/dev/null
for spec in "16 16x16" "32 16x16@2x" "32 32x32" "64 32x32@2x" "128 128x128" "256 128x128@2x" "256 256x256" "512 256x256@2x" "512 512x512" "1024 512x512@2x"; do
  set -- $spec
  sips -z "$1" "$1" "$WORK/icon-1024.png" --out "$ICONSET/icon_$2.png" >/dev/null 2>&1
done
iconutil --convert icns "$ICONSET" --output "$WORK/MIL-X.icns"

# 3. the bundle --------------------------------------------------------------------------------
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
# a self-contained .NET application resolves its runtime next to the executable, so the whole
# publish folder (including plugins/) lives in MacOS/
ditto "$PUBLISH" "$APP/Contents/MacOS"
cp "$WORK/MIL-X.icns" "$APP/Contents/Resources/MIL-X.icns"

# Windows-only compat assemblies shipped by the SCIEX plugin: dead weight on macOS, and codesign
# refuses to walk runtimes/win/lib/net8.0 ("bundle format unrecognized").
rm -rf "$APP"/Contents/MacOS/plugins/*/runtimes/win
printf 'APPL????' > "$APP/Contents/PkgInfo"

# SDL2 for the game controller: carried when this Mac has it, so the bundle works without Homebrew.
# The application loads it at run time and runs without it, so a bundle built without is still whole.
for sdl in "${MILX_SDL2_PATH:-}" /opt/homebrew/lib/libSDL2-2.0.0.dylib /usr/local/lib/libSDL2-2.0.0.dylib; do
  if [ -n "$sdl" ] && [ -f "$sdl" ]; then
    cp -L "$sdl" "$APP/Contents/MacOS/libSDL2-2.0.0.dylib"
    chmod u+w "$APP/Contents/MacOS/libSDL2-2.0.0.dylib"
    echo "[bundle] SDL2 for the game controller: $sdl"
    # Homebrew's sdl2 is sdl2-compat: SDL2's interface over SDL3, which it opens as it loads, from
    # beside itself first — and aborts the whole process when it is not there. So SDL3 comes too.
    if grep -q "sdl2-compat" "$sdl"; then
      sdl3="$(dirname "$sdl")/libSDL3.dylib"
      if [ -f "$sdl3" ]; then
        cp -L "$sdl3" "$APP/Contents/MacOS/libSDL3.dylib"
        chmod u+w "$APP/Contents/MacOS/libSDL3.dylib"
        echo "[bundle] SDL3 behind it (sdl2-compat): $sdl3"
      else
        rm -f "$APP/Contents/MacOS/libSDL2-2.0.0.dylib"
        echo "[bundle] sdl2-compat without its SDL3 ($sdl3): left out, the controller needs SDL2 on the machine"
      fi
    fi
    break
  fi
done

document_type() { # <name> <extensions…> ; role and icon are the same for all of them
  local name="$1"; shift
  printf '    <dict>\n'
  printf '      <key>CFBundleTypeName</key><string>%s</string>\n' "$name"
  printf '      <key>CFBundleTypeRole</key><string>%s</string>\n' "$ROLE"
  printf '      <key>CFBundleTypeIconFile</key><string>MIL-X</string>\n'
  printf '      <key>LSHandlerRank</key><string>%s</string>\n' "$RANK"
  printf '      <key>CFBundleTypeExtensions</key>\n      <array>\n'
  for e in "$@"; do printf '        <string>%s</string>\n' "$e"; done
  printf '      </array>\n    </dict>\n'
}

{
  cat <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>$APP_NAME</string>
  <key>CFBundleDisplayName</key><string>$APP_NAME</string>
  <key>CFBundleExecutable</key><string>MIL-X</string>
  <key>CFBundleIdentifier</key><string>$BUNDLE_ID</string>
  <key>CFBundleIconFile</key><string>MIL-X</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>LSMinimumSystemVersion</key><string>11.0</string>
  <key>LSApplicationCategoryType</key><string>public.app-category.productivity</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSRequiresAquaSystemAppearance</key><false/>
  <key>NSHumanReadableCopyright</key><string>MIL-X — an open, cross-platform port of MS-DIAL. MS-DIAL is © RIKEN and UC Davis.</string>
PLIST
  if [ "$TEST_BUILD" = "1" ]; then
    # a test build keeps its settings apart and claims no documents: Finder stays with the official app
    cat <<PLIST
  <key>LSEnvironment</key>
  <dict>
    <key>MILX_SETTINGS_DIR</key><string>$HOME/.config/MIL-X-test</string>
  </dict>
  <key>CFBundleDocumentTypes</key>
  <array>
PLIST
  else
    echo '  <key>CFBundleDocumentTypes</key>'
    echo '  <array>'
  ROLE=Editor RANK=Owner     document_type "MIL-X project" milx
  # the project file's name before 1.0: opened here, but left to an OpenDIAL.app while one is installed
  ROLE=Editor RANK=Alternate document_type "OpenDIAL project" odproj
  ROLE=Viewer RANK=Alternate document_type "MS-DIAL project" mdproject
  ROLE=Viewer RANK=Alternate document_type "OpenQuant batch" oqproj opvproj
  ROLE=Viewer RANK=Alternate document_type "Mass spectrometry raw data" mzML mzml wiff wiff2 raw abf ibf cdf lcd qgd
  fi
  cat <<'PLIST'
  </array>
</dict>
</plist>
PLIST
} > "$APP/Contents/Info.plist"

plutil -lint "$APP/Contents/Info.plist" >/dev/null

# 4. signature ---------------------------------------------------------------------------------
# arm64 refuses to run unsigned code; ad-hoc is enough for a locally built application.
xattr -cr "$APP"
codesign --force --deep --sign - --timestamp=none "$APP" 2>/dev/null
codesign --verify --deep "$APP" && echo "[bundle] signature ok (ad-hoc)"

# Let Finder pick up the new icon and document bindings straight away — but only while there is no
# installed copy. Two registered bundles both claim .milx and Finder then picks either one.
LSREGISTER=/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister
if [ "$TEST_BUILD" = "1" ]; then
  "$LSREGISTER" -f "$APP" 2>/dev/null || true
  echo "[bundle] test build: separate identifier, settings in ~/.config/MIL-X-test, no document types"
elif [ -d /Applications/MIL-X.app ]; then
  "$LSREGISTER" -u "$APP" 2>/dev/null || true
  echo "[bundle] /Applications/MIL-X.app owns the document types; copy this build over it to update"
else
  "$LSREGISTER" -f "$APP" 2>/dev/null || true
fi
touch "$APP"

echo "[bundle] done: $APP"
if [ "$TEST_BUILD" = "1" ]; then
  echo "         install with:  ditto \"$APP\" \"$HOME/Applications/$APP_NAME.app\""
else
  echo "         install with:  ditto \"$APP\" /Applications/MIL-X.app"
fi
