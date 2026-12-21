#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# Reuse Element's game paths, .env overrides and toolchain without reinstalling Element.
# shellcheck source=../../scripts/lib/context.sh
source "$root/../scripts/lib/context.sh"
out="$ELEMENT_PROJECT_ROOT/build"
bin="$root/bin/Release"
test_bin="$root/Tests/bin/Release/net8.0"
stage="$out/ElementChat"
destination="$ADOFAI_MODS_DIR/ElementChat"
case "${1:-help}" in
  build|check|install|package|ui-check) ;;
  help|--help|-h) echo 'Usage: ./scripts/run.sh build|check|ui-check|package|install'; exit 0 ;;
  *) echo "Unknown task: $1" >&2; exit 2 ;;
esac

"$DOTNET_EXE" build "$root/Tests/ElementChat.Tests.csproj" --configuration Release --nologo \
  -p:AdofaiManaged="$ADOFAI_MANAGED" -p:UnityModManagerDll="$UNITY_MOD_MANAGER_DLL" \
  -m:1 -p:UseSharedCompilation=false -p:NuGetAudit=false
if [[ "$1" == build ]]; then exit 0; fi

"$DOTNET_EXE" "$test_bin/ElementChat.Tests.dll"
if [[ "$1" == check ]]; then exit 0; fi
if [[ "$1" == ui-check ]]; then
  exec "$root/scripts/ui-check.sh"
fi

mkdir -p "$stage"
install -m 644 "$bin/ElementChat.dll" "$bin/Info.json" "$stage/"
(
  cd "$out"
  zip -q -X -FS ElementChat.zip ElementChat/Info.json ElementChat/ElementChat.dll
  unzip -tq ElementChat.zip
  for file in ElementChat/Info.json ElementChat/ElementChat.dll; do
    unzip -p ElementChat.zip "$file" | cmp - "$file"
  done
)
echo "Verified $out/ElementChat.zip"

if [[ "$1" == install ]]; then
  mkdir -p "$destination"
  for file in ElementChat.dll Info.json; do
    install -m 644 "$stage/$file" "$destination/$file"
    cmp "$stage/$file" "$destination/$file"
  done
  echo "Installed and verified $destination"
fi
