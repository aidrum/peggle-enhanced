#!/usr/bin/env bash
# Release build; extra arguments are passed to dotnet (SDK paths, signing and version properties).
# Without -p:ApplicationVersion (CI passes its build number), the versionCode is the latest GitHub release's
# (PEGGLE_RELEASE=<tag> for another), so the APK installs over that release. Offline it's the last one fetched,
# then the csproj's.
set -euo pipefail
cd "$(dirname "$0")/../.."
EDITION="${1:?Use HD, iPhone or Console}"
shift
source distribution/edition.sh
edition_info "$EDITION"

VERSION_ARGS=()
if [[ " $* " != *"ApplicationVersion="* ]]; then
  CACHE=distribution/out/android-release-build
  BUILD="$(gh release view ${PEGGLE_RELEASE:-} --json body -q .body 2>/dev/null \
    | sed -n 's/.*<!-- peggle-build [^>]*build=\([0-9][0-9]*\).*/\1/p' | head -n1 || true)"
  if [ -n "$BUILD" ]; then
    mkdir -p distribution/out
    echo "$BUILD" > "$CACHE"
    echo "versionCode $BUILD (from the GitHub release)"
  elif [ -f "$CACHE" ]; then
    BUILD="$(cat "$CACHE")"
    echo "warning: couldn't read the GitHub release; versionCode $BUILD (the last one fetched)" >&2
  else
    echo "warning: couldn't read the GitHub release; using the csproj's versionCode" >&2
  fi
  [ -n "$BUILD" ] && VERSION_ARGS=(-p:ApplicationVersion="$BUILD")
fi

dotnet build Peggle.Android -c Release -p:PeggleEdition="$EDITION" "${VERSION_ARGS[@]}" "$@"
