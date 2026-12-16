#!/usr/bin/env bash
# Publishes the Windows and Linux packages. The macOS runtime identifier stays in the project and is not published.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="$root/artifacts"
project="$root/src/Adoracion.App/Adoracion.App.csproj"

rm -rf "$out"
mkdir -p "$out"

# A tag v0.0.0.4 stamps the assembly as 0.0.0.4 so the update check can see a later release.
version_args=()
ref="${GITHUB_REF_NAME:-}"
if [[ "$ref" == v* ]]; then
  version_args=(-p:Version="${ref#v}")
fi

dotnet publish "$project" -c Release -r win-x64 --self-contained true -p:PublishTrimmed=true -p:TrimMode=partial "${version_args[@]}" -o "$out/win-x64"
cp "$root/LICENSE" "$root/THIRD-PARTY-NOTICES.md" "$out/win-x64/"

dotnet publish "$project" -c Release -r linux-x64 --self-contained true -p:PublishTrimmed=true -p:TrimMode=partial "${version_args[@]}" -o "$out/linux-x64"
cp "$root/LICENSE" "$root/THIRD-PARTY-NOTICES.md" "$out/linux-x64/"

win="$out/win-x64"
if [[ ! -f "$win/libvlc/win-x64/libvlc.dll" ]]; then
  echo "The win-x64 publish did not include libvlc/win-x64/libvlc.dll." >&2
  find "$win" -iname 'libvlc.dll' -print >&2 || true
  exit 1
fi

cp "$root/packaging/COPYING.LIB" "$win/libvlc/COPYING.LIB"

if [[ -e "$out/linux-x64/libvlc" ]]; then
  echo "The linux-x64 publish must not include libvlc/." >&2
  exit 1
fi

rm -rf "$out/installer"
mkdir -p "$out/installer"
cp -a "$win/." "$out/installer/"

(
  cd "$win"
  zip -qr "$out/Adoracion-win-x64.zip" .
)

(
  cd "$out/linux-x64"
  tar -czf "$out/Adoracion-linux-x64.tar.gz" .
)
