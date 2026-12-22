#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
case "${1:-help}" in
  build|check|install|package|ui-check) ;;
  help|--help|-h) echo 'Usage: ./scripts/run.sh build|check|ui-check|package|install'; exit 0 ;;
  *) echo "Unknown task: $1" >&2; exit 2 ;;
esac

cd "$root"
if [[ -f "$root/.env" ]]; then
  set -a
  # shellcheck disable=SC1091
  source "$root/.env"
  set +a
fi

export ADOFAI_DIR="${ADOFAI_DIR:-$HOME/Library/Application Support/Steam/steamapps/common/A Dance of Fire and Ice}"
export ADOFAI_MODS_DIR="${ADOFAI_MODS_DIR:-$ADOFAI_DIR/Mods}"
export ADOFAI_MANAGED="${ADOFAI_MANAGED:-$ADOFAI_DIR/ADanceOfFireAndIce.app/Contents/Resources/Data/Managed}"
export UNITY_MOD_MANAGER_DLL="${UNITY_MOD_MANAGER_DLL:-$ADOFAI_MANAGED/UnityModManager/UnityModManager.dll}"
if [[ -z "${DOTNET_EXE:-}" ]]; then
  DOTNET_EXE="$(command -v dotnet || printf '%s/dotnet' "${DOTNET_ROOT:-$HOME/.dotnet}")"
fi

# Only the Unity integration tests need the host's source tree.
if [[ "$1" == ui-check || "${ELEMENT_CHAT_TEST_LOCAL_KIT:-0}" == 1 ]]; then
  export ELEMENT_SOURCE_ROOT="${ELEMENT_SOURCE_ROOT:-$root/../impl-resourcepack}"
fi
if [[ "${ELEMENT_CHAT_TEST_LOCAL_KIT:-0}" == 1 ]]; then
  export ELEMENT_KIT_DLL="${ELEMENT_KIT_DLL:-$ELEMENT_SOURCE_ROOT/build/Element/ElementKit.dll}"
fi
if [[ -n "${ELEMENT_SOURCE_ROOT:-}" && -f "$ELEMENT_SOURCE_ROOT/vendor/elementui/analyzers/ElementUI.Analyzers.dll" ]]; then
  export ELEMENT_UI_ANALYZER="${ELEMENT_UI_ANALYZER:-$ELEMENT_SOURCE_ROOT/vendor/elementui/analyzers/ElementUI.Analyzers.dll}"
fi

out="$root/build"
bin="$root/ElementChat/bin/Release"
test_bin="$root/ElementChat.Tests/bin/Release/net8.0"
stage="$out/ElementChat"
destination="$ADOFAI_MODS_DIR/ElementChat"

"$DOTNET_EXE" build "$root/ElementChat.Tests/ElementChat.Tests.csproj" --configuration Release --nologo \
  -m:1 -p:UseSharedCompilation=false -p:NuGetAudit=false
if [[ "$1" == build ]]; then exit 0; fi

"$DOTNET_EXE" "$test_bin/ElementChat.Tests.dll"
if [[ "$1" == check ]]; then exit 0; fi
if [[ "$1" == ui-check ]]; then
  exec "$root/scripts/ui-check.sh" "$test_bin/ElementKit.dll"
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
