#!/usr/bin/env bash
# Run the committed x86-64 library against the real music in a booted Android emulator.
set -euo pipefail
cd "$(dirname "$0")/../.."
NDK="${ANDROID_NDK_HOME:-${ANDROID_NDK_LATEST_HOME:-}}"
if [ -z "$NDK" ]; then
  NDK="$(find "${ANDROID_HOME:?}/ndk" -mindepth 1 -maxdepth 1 -type d | sort -V | tail -n1)"
fi
case "$(uname -s)" in
  Linux) HOST=linux-x86_64; EXT= ;;
  Darwin) HOST=darwin-x86_64; EXT= ;;
  MINGW*|MSYS*) HOST=windows-x86_64; EXT=.exe; NDK="$(cygpath -u "$NDK")"; export MSYS2_ARG_CONV_EXCL=/data/local/tmp ;;
  *) exit 2 ;;
esac
TOOLS="$NDK/toolchains/llvm/prebuilt/$HOST/bin"
WORK="${TRACKER_TEST_WORK:-$(mktemp -d)}"
mkdir -p "$WORK"
LIB=natives/libopenmpt/android/x86_64/libopenmpt.so
"$TOOLS/clang$EXT" --target=x86_64-linux-android23 distribution/tests/tracker_decode.c "$LIB" \
  -Wl,-rpath,'$ORIGIN' -o "$WORK/tracker_decode"
SONAME="$("$TOOLS/llvm-readelf$EXT" -d "$LIB" | sed -n 's/.*(SONAME).*\[\(.*\)\].*/\1/p')"
: "${SONAME:?Missing library SONAME}"
ADB=(adb)
if [ -n "${ANDROID_SERIAL:-}" ]; then ADB+=(-s "$ANDROID_SERIAL"); fi
REMOTE=/data/local/tmp/peggle-tracker-test
"${ADB[@]}" shell mkdir -p "$REMOTE/music/pc" "$REMOTE/music/nights/pc"
"${ADB[@]}" push "$WORK/tracker_decode" "$REMOTE/tracker_decode"
"${ADB[@]}" push "$LIB" "$REMOTE/$SONAME"
for file in Peggle/Content.Shared/music/pc/*.mo3; do "${ADB[@]}" push "$file" "$REMOTE/music/pc/"; done
for file in Peggle/Content.Shared/music/nights/pc/*.mo3; do "${ADB[@]}" push "$file" "$REMOTE/music/nights/pc/"; done
"${ADB[@]}" shell chmod 755 "$REMOTE/tracker_decode"
"${ADB[@]}" shell "$REMOTE/tracker_decode" "$REMOTE"
