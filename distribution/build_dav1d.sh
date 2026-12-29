#!/usr/bin/env bash
# Builds dav1d (VideoLAN's AV1 decoder; the Console edition's intro video, SexyFramework/Video/Dav1d.cs)
# from the pinned upstream source:
#   distribution/build_dav1d.sh win-x64|linux-x64|osx-x64|osx-arm64|ios-arm64|android-arm|android-arm64|android-x64
# Output: natives/dav1d/<rid>/ (dav1d.dll, libdav1d.so, libdav1d.dylib or the iOS static libdav1d.a), which the
# Peggle.Desktop / Peggle.iOS projects pick up (Android uses android/<abi>/). Matching recipe stamps skip rebuilds.
# win-x64 and Android are committed; linux-x64, osx-* and ios-arm64 are built in CI.
# Needs meson and ninja (pip install meson ninja), and nasm for the x86-64 targets (DAV1D_NASM: its folder).
# Windows (win-x64) builds with MSVC (vcvars64.bat, found through vswhere); Android with NDK r30 (ANDROID_NDK_HOME).
# Without the library the game skips the intro video.
set -euo pipefail
cd "$(dirname "$0")/.."
ROOT="$PWD"

RID="${1:?Use win-x64, linux-x64, osx-x64, osx-arm64, ios-arm64, android-arm, android-arm64 or android-x64}"
VERSION=1.6.0
SHA256=bf6e056c1260cd0de03bacc41a49c738809750c7c3544ec2629070dc512562b7
OUT="natives/dav1d/$RID"
case "$RID" in
  win-x64) LIB=dav1d.dll ;;
  linux-x64) LIB=libdav1d.so ;;
  osx-x64|osx-arm64) LIB=libdav1d.dylib ;;
  ios-arm64) LIB=libdav1d.a ;;
  android-arm) LIB=libdav1d.so; OUT=natives/dav1d/android/armeabi-v7a; TARGET=armv7a-linux-androideabi23; CPU_FAMILY=arm; CPU=armv7 ;;
  android-arm64) LIB=libdav1d.so; OUT=natives/dav1d/android/arm64-v8a; TARGET=aarch64-linux-android23; CPU_FAMILY=aarch64; CPU=aarch64 ;;
  android-x64) LIB=libdav1d.so; OUT=natives/dav1d/android/x86_64; TARGET=x86_64-linux-android23; CPU_FAMILY=x86_64; CPU=x86_64 ;;
  *) echo "Unknown platform $RID" >&2; exit 2 ;;
esac
RECIPE=$VERSION-8bit-v1
if [ -f "$OUT/$LIB" ] && [ "$(cat "$OUT/build-recipe.txt" 2>/dev/null || true)" = "$RECIPE" ]; then
  echo "dav1d for $RID is already built ($OUT/$LIB)."
  exit 0
fi
HOST="$(uname -s)"
if { [ "$RID" = linux-x64 ] && [ "$HOST" != Linux ]; } || { [[ "$RID" = osx-* || "$RID" = ios-* ]] && [ "$HOST" != Darwin ]; } \
  || { [ "$RID" = win-x64 ] && [[ "$HOST" != MINGW* && "$HOST" != MSYS* ]]; }; then
  echo "warning: dav1d for $RID can't be built on $HOST: this build won't play the intro video." >&2
  exit 0
fi

WORK="${DAV1D_WORK:-${RUNNER_TEMP:-/tmp}/dav1d-build}"
ARCHIVE="$WORK/dav1d-$VERSION.tar.xz"
mkdir -p "$WORK"
if [ ! -f "$ARCHIVE" ]; then
  curl --fail --location --retry 3 -o "$ARCHIVE" "https://downloads.videolan.org/pub/videolan/dav1d/$VERSION/dav1d-$VERSION.tar.xz"
fi
if command -v sha256sum > /dev/null; then ACTUAL="$(sha256sum "$ARCHIVE" | cut -d' ' -f1)"; else ACTUAL="$(shasum -a 256 "$ARCHIVE" | cut -d' ' -f1)"; fi
if [ "$ACTUAL" != "$SHA256" ]; then echo "dav1d archive checksum mismatch ($ACTUAL)" >&2; exit 1; fi

SRC="$WORK/$RID/dav1d-$VERSION"
BUILD="$WORK/$RID/build"
rm -rf "$WORK/$RID"
mkdir -p "$WORK/$RID"
tar -xJf "$ARCHIVE" -C "$WORK/$RID"
if [ -n "${DAV1D_NASM:-}" ]; then export PATH="$DAV1D_NASM:$PATH"; fi
MESON="${MESON:-meson}"

# The library only, 8-bit (the video is 8-bit 4:2:0), no tools, tests or log output.
OPTIONS=(--buildtype=release -Db_ndebug=true -Denable_tools=false -Denable_tests=false -Denable_examples=false
  -Dbitdepths=8 -Dlogging=false)
CROSS="$WORK/$RID/cross.txt"

mkdir -p "$OUT"
case "$RID" in
  win-x64)
    VSWHERE="/c/Program Files (x86)/Microsoft Visual Studio/Installer/vswhere.exe"
    VS="$("$VSWHERE" -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath | tr -d '\r')"
    : "${VS:?No Visual Studio with the C++ tools found}"
    # Static CRT, so the DLL needs no Visual C++ runtime installed.
    BAT="$WORK/$RID/build.bat"
    cat > "$BAT" <<EOF
@echo off
call "$VS\\VC\\Auxiliary\\Build\\vcvars64.bat" > nul || exit /b 1
"$(cygpath -w "$(command -v "$MESON")")" setup "$(cygpath -w "$BUILD")" "$(cygpath -w "$SRC")" ${OPTIONS[*]} -Ddefault_library=shared -Db_vscrt=mt || exit /b 1
"$(cygpath -w "$(command -v "$MESON")")" compile -C "$(cygpath -w "$BUILD")" || exit /b 1
EOF
    cmd //c "$(cygpath -w "$BAT")"
    cp "$BUILD/src/dav1d.dll" "$OUT/$LIB"
    ;;
  android-*)
    NDK="${ANDROID_NDK_HOME:-${ANDROID_NDK_ROOT:-}}"
    : "${NDK:?Set ANDROID_NDK_HOME to an Android NDK r30 installation}"
    case "$HOST" in
      Linux) NDK_HOST=linux-x86_64; EXT= ;;
      Darwin) NDK_HOST=darwin-x86_64; EXT= ;;
      MINGW*|MSYS*) NDK_HOST=windows-x86_64; EXT=.exe ;;
      *) echo "Unsupported NDK host: $HOST" >&2; exit 2 ;;
    esac
    TOOLS="$NDK/toolchains/llvm/prebuilt/$NDK_HOST/bin"
    if [[ "$HOST" = MINGW* || "$HOST" = MSYS* ]]; then TOOLS="$(cygpath -m "$TOOLS")"; fi
    # 16 KB ELF segment alignment (Android 15+ devices), and the plain file name as the soname.
    cat > "$CROSS" <<EOF
[binaries]
c = ['$TOOLS/clang$EXT', '--target=$TARGET']
ar = '$TOOLS/llvm-ar$EXT'
strip = '$TOOLS/llvm-strip$EXT'
[built-in options]
c_link_args = ['-Wl,-z,max-page-size=16384']
[host_machine]
system = 'android'
cpu_family = '$CPU_FAMILY'
cpu = '$CPU'
endian = 'little'
EOF
    "$MESON" setup "$BUILD" "$SRC" "${OPTIONS[@]}" -Ddefault_library=shared --cross-file "$CROSS"
    "$MESON" compile -C "$BUILD"
    cp -L "$BUILD/src/libdav1d.so" "$OUT/$LIB"
    "$TOOLS/llvm-strip$EXT" --strip-unneeded "$OUT/$LIB"
    ;;
  linux-x64)
    "$MESON" setup "$BUILD" "$SRC" "${OPTIONS[@]}" -Ddefault_library=shared
    "$MESON" compile -C "$BUILD"
    cp -L "$BUILD/src/libdav1d.so" "$OUT/$LIB"
    strip --strip-unneeded "$OUT/$LIB"
    ;;
  osx-x64|osx-arm64)
    if [ "$RID" = osx-arm64 ]; then ARCH=arm64; FAMILY=aarch64; MIN=11.0; else ARCH=x86_64; FAMILY=x86_64; MIN=10.15; fi
    cat > "$CROSS" <<EOF
[binaries]
c = ['clang', '-arch', '$ARCH', '-mmacosx-version-min=$MIN']
ar = 'ar'
strip = 'strip'
[built-in options]
c_link_args = ['-arch', '$ARCH', '-mmacosx-version-min=$MIN']
[host_machine]
system = 'darwin'
cpu_family = '$FAMILY'
cpu = '$ARCH'
endian = 'little'
EOF
    "$MESON" setup "$BUILD" "$SRC" "${OPTIONS[@]}" -Ddefault_library=shared --cross-file "$CROSS"
    "$MESON" compile -C "$BUILD"
    cp -L "$BUILD/src/libdav1d.dylib" "$OUT/$LIB"
    install_name_tool -id "@rpath/$LIB" "$OUT/$LIB"
    lipo "$OUT/$LIB" -verify_arch "$ARCH"
    ;;
  ios-arm64)
    SDK="$(xcrun --sdk iphoneos --show-sdk-path)"
    cat > "$CROSS" <<EOF
[binaries]
c = ['$(xcrun --sdk iphoneos --find clang)', '-arch', 'arm64', '-isysroot', '$SDK', '-miphoneos-version-min=15.0']
ar = '$(xcrun --sdk iphoneos --find ar)'
strip = '$(xcrun --sdk iphoneos --find strip)'
[built-in options]
c_link_args = ['-arch', 'arm64', '-isysroot', '$SDK', '-miphoneos-version-min=15.0']
[host_machine]
system = 'darwin'
subsystem = 'ios'
cpu_family = 'aarch64'
cpu = 'arm64'
endian = 'little'
EOF
    "$MESON" setup "$BUILD" "$SRC" "${OPTIONS[@]}" -Ddefault_library=static --cross-file "$CROSS"
    "$MESON" compile -C "$BUILD"
    cp "$BUILD/src/libdav1d.a" "$OUT/$LIB"
    xcrun lipo "$OUT/$LIB" -verify_arch arm64
    ;;
esac
printf '%s\n' "$RECIPE" > "$OUT/build-recipe.txt"
echo "Built $OUT/$LIB"
