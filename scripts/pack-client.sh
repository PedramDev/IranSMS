#!/usr/bin/env bash
set -Eeuo pipefail

if [[ $# -ne 1 ]]; then
  echo "Usage: bash scripts/pack-client.sh <version>" >&2
  exit 64
fi

VERSION="$1"
if ! [[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+([-.][0-9A-Za-z.-]+)?$ ]]; then
  echo "Invalid NuGet version: $VERSION" >&2
  exit 65
fi

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT_DIR="$ROOT_DIR/artifacts/nuget"
CONTRACTS="$ROOT_DIR/src/IranSMS/IranSMS.csproj"
CLIENT="$ROOT_DIR/src/IranSMS.Extensions.DependencyInjection/IranSMS.Extensions.DependencyInjection.csproj"

rm -rf "$OUT_DIR"
mkdir -p "$OUT_DIR"

dotnet restore "$CONTRACTS"
dotnet restore "$CLIENT"

dotnet pack "$CONTRACTS" \
  --configuration Release \
  --no-restore \
  --output "$OUT_DIR" \
  /p:Version="$VERSION" \
  /p:PackageVersion="$VERSION"

dotnet pack "$CLIENT" \
  --configuration Release \
  --no-restore \
  --output "$OUT_DIR" \
  /p:Version="$VERSION" \
  /p:PackageVersion="$VERSION"

expected=(
  "IranSMS.$VERSION.nupkg"
  "IranSMS.$VERSION.snupkg"
  "IranSMS.Extensions.DependencyInjection.$VERSION.nupkg"
  "IranSMS.Extensions.DependencyInjection.$VERSION.snupkg"
)

for name in "${expected[@]}"; do
  test -s "$OUT_DIR/$name"
done

(
  cd "$OUT_DIR"
  sha256sum "${expected[@]}" | sort -k2 > SHA256SUMS
)

echo "PASS | NuGet packages created"
echo "VERSION=$VERSION"
echo "OUTPUT=$OUT_DIR"
echo "CHECKSUMS=$OUT_DIR/SHA256SUMS"
