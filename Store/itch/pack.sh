#!/bin/bash
# Makes the two archives for itch.io out of the finished builds, and checks them.
#   bash Store/itch/pack.sh 0.9.5
# Before: Tools > Twelve Chimes > Build itch.io > Mac and Windows. The archives land next to the builds.
set -euo pipefail
version="${1:?Which version? For example: bash Store/itch/pack.sh 0.9.5}"
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../.." && pwd)"
builds="${BUILDS:-$root/TwelveChimes/Builds/Itch_$version}"
licence="$root/TwelveChimes/Assets/_Project/Art/Fonts/Lora-OFL.txt"
mac="$builds/Mac/Twelve Chimes.app"
windows="$builds/Windows/Twelve Chimes.exe"
stop() { echo "STOP: $*" >&2; exit 1; }

[ -d "$mac" ] || stop "there is no Mac build in $builds/Mac"
[ -f "$windows" ] || stop "there is no Windows build in $builds/Windows"

# Nothing that is only for us, and no raw Mixamo files: those may not be passed on.
extra="$(find "$builds/Mac" "$builds/Windows" \( -name '*_DoNotShip' -o -name '*_ButDontShipItWithYourGame' -o -iname '*.fbx' \) -print)"
[ -z "$extra" ] || stop "these files don't belong into a version for players:
$extra"

# GraphicsTrace is only compiled into test builds. Its messages are UTF-16 inside the program file.
python3 -I - "$mac/Contents/Resources/Data/Managed/Assembly-CSharp.dll" "$builds/Windows/Twelve Chimes_Data/Managed/Assembly-CSharp.dll" <<'PY' || stop "this is a test build with cheat keys. Use the menu Build itch.io, not Build Playtest."
import sys
sys.exit(any("Graphics trace: ".encode("utf-16-le") in open(f, "rb").read() for f in sys.argv[1:]))
PY

codesign --verify --deep "$mac" || stop "the Mac's seal on the app is broken: players would read 'the app is damaged'. Build it again."
shown="$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$mac/Contents/Info.plist")"
[ "$shown" = "$version" ] || stop "the Mac app says it is version $shown, not $version"

work="$(mktemp -d)"
trap 'rm -rf "${work:?}"' EXIT
for system in Windows Mac; do
    name="TwelveChimes-$version-$system"
    stage="$work/$system/Twelve Chimes"
    mkdir -p "$stage"
    ditto "$builds/$system" "$stage"
    find "$stage" -name .DS_Store -delete # Finder's own notes, only in this copy
    cp "$here/READ_ME_FIRST.txt" "$licence" "$stage/"
    # Notepad on older Windows shows a text without \r in one single line.
    [ "$system" = Windows ] && perl -pi -e 's/\r?\n/\r\n/' "$stage/READ_ME_FIRST.txt" "$stage/Lora-OFL.txt"
    rm -f "$builds/$name.zip"
    ditto -c -k --norsrc --keepParent "$stage" "$builds/$name.zip" # keeps the Mac app's links and rights
    unzip -tq "$builds/$name.zip" >/dev/null || stop "$name.zip can't be opened again"
    # The app must still be sealed after it was packed and unpacked, as it is for a player.
    if [ "$system" = Mac ]; then
        again="$work/again"
        ditto -x -k "$builds/$name.zip" "$again"
        codesign --verify --deep "$again/Twelve Chimes/Twelve Chimes.app" || stop "the app lost its seal in the archive"
    fi
    echo "$name.zip  $(( $(stat -f %z "$builds/$name.zip") / 1000000 )) MB packed, $(du -sm "$stage" | cut -f1) MB unpacked"
    (cd "$builds" && shasum -a 256 "$name.zip")
done
echo "Both archives are ready in $builds"
