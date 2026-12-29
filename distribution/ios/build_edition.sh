#!/usr/bin/env bash
# Builds an unsigned device IPA for sideloading. Requires macOS and the iOS workload.
set -euo pipefail
cd "$(dirname "$0")/../.."
EDITION="${1:?Use HD, iPhone or Console}"
shift
source distribution/edition.sh
edition_info "$EDITION"
OUT="distribution/out"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

dotnet build Peggle.iOS/Peggle.iOS.csproj -c Release -r ios-arm64 \
  -p:PeggleEdition="$EDITION" \
  -p:ApplicationVersion="${BUILD_NUMBER:-1}" -p:ApplicationDisplayVersion="$VERSION" \
  -p:EnableCodeSigning=false -p:CodesignRequireProvisioningProfile=false \
  -p:BuildIpa=false -p:ValidateXcodeVersion=false "$@"
if [ "$EDITION" = HD ]; then BIN=Peggle.iOS/bin/Release; else BIN="Peggle.iOS/bin/$EDITION/Release"; fi
APP="$(find "$BIN" -type d -name '*.app' -path '*ios-arm64*' | head -n1)"
if [ -z "$APP" ]; then echo "No .app found under $BIN" >&2; exit 1; fi
/usr/libexec/PlistBuddy -c "Print :CFBundleShortVersionString" -c "Print :CFBundleVersion" "$APP/Info.plist"
mkdir -p "$WORK/Payload" "$OUT"
cp -R "$APP" "$WORK/Payload/"
rm -rf "$WORK"/Payload/*.app/_CodeSignature "$WORK"/Payload/*.app/embedded.mobileprovision
# Start a fresh archive so removed resources cannot linger from an earlier build.
ZIP="$PWD/$OUT/$ARTIFACT-unsigned.ipa"
rm -f "$ZIP"
(cd "$WORK" && zip -qry "$ZIP" Payload)
echo "Built $ZIP"