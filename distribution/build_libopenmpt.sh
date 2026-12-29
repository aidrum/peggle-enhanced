#!/usr/bin/env bash
# Builds libopenmpt (the PC Music option's tracker player, SexyFramework/Music/OpenMpt.cs)
# from the pinned upstream source:
#   distribution/build_libopenmpt.sh linux-x64|osx-x64|osx-arm64|ios-arm64|android-arm|android-arm64|android-x64
# Output: natives/libopenmpt/<rid>/ (libopenmpt.so, libopenmpt.dylib or the iOS static libopenmpt.a), which the
# Peggle.Desktop / Peggle.iOS projects pick up (Android uses android/<abi>/). Matching recipe stamps skip rebuilds.
# win-x64 (the working official build) is kept unchanged. Android (NDK r30, flexible page sizes) is committed.
# No system codec libraries are used: MO3's compressed
# samples go through the library's bundled minimp3 / stb_vorbis / miniz, so the result has no dependencies
# beyond the C/C++ runtime (statically linked on Linux).
set -euo pipefail
cd "$(dirname "$0")/.."

RID="${1:?Use linux-x64, osx-x64, osx-arm64, ios-arm64, android-arm, android-arm64 or android-x64}"
VERSION=0.8.10
SHA256=95073a10d33d0ed4352f41b68edccb9636002d2626f9fd2e00b191fcaabdd876
OUT="natives/libopenmpt/$RID"
case "$RID" in
  linux-x64) LIB=libopenmpt.so ;;
  osx-x64|osx-arm64) LIB=libopenmpt.dylib ;;
  ios-arm64) LIB=libopenmpt.a ;;
  android-arm) LIB=libopenmpt.so; OUT=natives/libopenmpt/android/armeabi-v7a; TARGET=armv7a-linux-androideabi23 ;;
  android-arm64) LIB=libopenmpt.so; OUT=natives/libopenmpt/android/arm64-v8a; TARGET=aarch64-linux-android23 ;;
  android-x64) LIB=libopenmpt.so; OUT=natives/libopenmpt/android/x86_64; TARGET=x86_64-linux-android23 ;;
  *) echo "Unknown platform $RID" >&2; exit 2 ;;
esac
# A recipe stamp prevents old builds without codecs from being silently reused.
RECIPE=0.8.10-bundled-codecs-v1
if [ -f "$OUT/$LIB" ] && [ "$(cat "$OUT/build-recipe.txt" 2>/dev/null || true)" = "$RECIPE" ]; then
  echo "libopenmpt for $RID is already built ($OUT/$LIB)."
  exit 0
fi
HOST="$(uname -s)"
if { [ "$RID" = linux-x64 ] && [ "$HOST" != Linux ]; } || { [[ "$RID" = osx-* || "$RID" = ios-* ]] && [ "$HOST" != Darwin ]; }; then
  echo "warning: libopenmpt for $RID can't be built on $HOST: this build won't offer the PC Music option." >&2
  exit 0
fi

WORK="${LIBOPENMPT_WORK:-${RUNNER_TEMP:-/tmp}/libopenmpt-build}"
ARCHIVE="$WORK/libopenmpt-$VERSION.makefile.tar.gz"
mkdir -p "$WORK"
if [ ! -f "$ARCHIVE" ]; then
  curl --fail --location --retry 3 -o "$ARCHIVE" \
    "https://lib.openmpt.org/files/libopenmpt/src/libopenmpt-$VERSION+release.makefile.tar.gz"
fi
if command -v sha256sum > /dev/null; then ACTUAL="$(sha256sum "$ARCHIVE" | cut -d' ' -f1)"; else ACTUAL="$(shasum -a 256 "$ARCHIVE" | cut -d' ' -f1)"; fi
if [ "$ACTUAL" != "$SHA256" ]; then echo "libopenmpt archive checksum mismatch ($ACTUAL)" >&2; exit 1; fi

SRC="$WORK/$RID/libopenmpt-$VERSION+release"
rm -rf "$WORK/$RID"
mkdir -p "$WORK/$RID"
tar -xzf "$ARCHIVE" -C "$WORK/$RID"

# The library only, with the bundled codec fallbacks and no host libraries.
COMMON=(PKG_CONFIG=false EXAMPLES=0 OPENMPT123=0 TEST=0 DEBUG=0
  NO_ZLIB=1 NO_MPG123=1 NO_OGG=1 NO_VORBIS=1 NO_VORBISFILE=1
  NO_MINIMP3=0 NO_STBVORBIS=0
  NO_PORTAUDIO=1 NO_PORTAUDIOCPP=1 NO_PULSEAUDIO=1 NO_SDL2=1 NO_FLAC=1 NO_SNDFILE=1)
# macOS ships GNU make 3.81; a newer one (Homebrew's gmake) is used when there is one.
MAKE_CMD="$(command -v gmake || command -v make)"
JOBS="${LIBOPENMPT_JOBS:-$( (nproc || sysctl -n hw.ncpu) 2>/dev/null || echo 4)}"

mkdir -p "$OUT"
case "$RID" in
  android-*)
    NDK="${ANDROID_NDK_HOME:-${ANDROID_NDK_ROOT:-}}"
    : "${NDK:?Set ANDROID_NDK_HOME to an Android NDK r30 installation}"
    case "$HOST" in
      Linux) NDK_HOST=linux-x86_64; EXT= ;;
      Darwin) NDK_HOST=darwin-x86_64; EXT= ;;
      MINGW*|MSYS*) NDK_HOST=windows-x86_64; EXT=.exe; NDK="$(cygpath -u "$NDK")" ;;
      *) echo "Unsupported NDK host: $HOST" >&2; exit 2 ;;
    esac
    TOOLS="$NDK/toolchains/llvm/prebuilt/$NDK_HOST/bin"
    # Static libc++ and 16 KB ELF segment alignment; no separate codec or C++ shared libraries.
    LDFLAGS="-static-libstdc++ -Wl,-z,max-page-size=16384" \
      "$MAKE_CMD" -C "$SRC" -j"$JOBS" CONFIG=clang "${COMMON[@]}" \
      "CC=$TOOLS/clang$EXT --target=$TARGET" "CXX=$TOOLS/clang++$EXT --target=$TARGET" \
      "AR=$TOOLS/llvm-ar$EXT" STDCXX=c++17 STDC=c18 SHARED_LIB=1 STATIC_LIB=0 bin/libopenmpt.so
    cp -L "$SRC/bin/libopenmpt.so" "$OUT/$LIB"
    "$TOOLS/llvm-strip$EXT" --strip-unneeded "$OUT/$LIB"
    ;;
  linux-x64)
    # libstdc++ is linked in, so the library runs on older distributions than the build machine's.
    # (From the environment, so the Makefile's own LDFLAGS += still apply.)
    LDFLAGS="-static-libstdc++ -static-libgcc" \
      "$MAKE_CMD" -C "$SRC" -j"$JOBS" CONFIG=gcc "${COMMON[@]}" SHARED_LIB=1 STATIC_LIB=0 bin/libopenmpt.so
    cp -L "$SRC/bin/libopenmpt.so" "$OUT/$LIB"
    ;;
  osx-x64|osx-arm64)
    if [ "$RID" = osx-arm64 ]; then ARCH=arm64; MIN=11.0; else ARCH=x86_64; MIN=10.15; fi
    # config-macos names the library .so; .NET looks for libopenmpt.dylib.
    "$MAKE_CMD" -C "$SRC" -j"$JOBS" CONFIG=macos ARCH="$ARCH" MACOSX_VERSION_MIN="$MIN" "${COMMON[@]}" \
      SHARED_LIB=1 STATIC_LIB=0 bin/libopenmpt.so
    cp -L "$SRC/bin/libopenmpt.so" "$OUT/$LIB"
    install_name_tool -id "@rpath/$LIB" "$OUT/$LIB"
    lipo "$OUT/$LIB" -verify_arch "$ARCH"
    ;;
  ios-arm64)
    SDK="$(xcrun --sdk iphoneos --show-sdk-path)"
    TARGET="-target arm64-apple-ios15.0 -isysroot $SDK"
    "$MAKE_CMD" -C "$SRC" -j"$JOBS" CONFIG=clang "${COMMON[@]}" \
      "CC=$(xcrun --sdk iphoneos --find clang) $TARGET" \
      "CXX=$(xcrun --sdk iphoneos --find clang++) $TARGET" \
      "AR=$(xcrun --sdk iphoneos --find ar)" \
      STDCXX=c++17 STDC=c18 SHARED_LIB=0 STATIC_LIB=1 bin/libopenmpt.a
    cp "$SRC/bin/libopenmpt.a" "$OUT/$LIB"
    xcrun lipo "$OUT/$LIB" -verify_arch arm64
    ;;
esac
printf '%s\n' "$RECIPE" > "$OUT/build-recipe.txt"
echo "Built $OUT/$LIB"
