#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=../../scripts/lib/context.sh
source "$root/../scripts/lib/context.sh"

# A separate Unity project, so font atlas writes and imports never touch Element.Unity.
fixture="$ELEMENT_PROJECT_ROOT/build/ElementChat.Unity"
out="$ELEMENT_PROJECT_ROOT/build/ElementChat-preview"
mkdir -p "$fixture" "$out"
for folder in Assets Packages ProjectSettings; do
  mkdir -p "$fixture/$folder"
  cp -R "$ELEMENT_UNITY_PROJECT/$folder/." "$fixture/$folder/"
done
target="$fixture/Assets/GeneratedSettingsPreview"
mkdir -p "$target/Editor"
node "$ELEMENT_PROJECT_ROOT/scripts/ui-preview/prepare.mjs" "$ELEMENT_PROJECT_ROOT" "$target"
node "$root/scripts/preview.mjs" "$root" "$target"
install -m 644 "$ADOFAI_MANAGED/Newtonsoft.Json.dll" "$target/Plugins/"
export ELEMENT_CHAT_PREVIEW="$out" UI_PREVIEW_SCALE=2 UNITY_MOD_MANAGER_DLL
unset ELEMENT_CHAT_REPLAY_DLL
export ELEMENT_CHAT_BIN="$root/bin/Release"
export ELEMENT_CHAT_KIT_DLL="$ELEMENT_PROJECT_ROOT/ElementKit/bin/Release/ElementKit.dll"
versioned_library() {
  local folder="$ADOFAI_MODS_DIR/$1" version
  if [[ -f "$folder/Info.json" ]]; then
    version="$(node -p 'require(process.argv[1]).Version' "$folder/Info.json")"
    if [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ && -f "$folder/Runtime/versions/$version/$2.dll" ]]; then
      printf '%s' "$folder/Runtime/versions/$version/$2.dll"
    fi
  fi
}
installed_kit="$(versioned_library Element ElementKit)"
if [[ -n "$installed_kit" && "${ELEMENT_CHAT_TEST_LOCAL_KIT:-0}" != 1 ]]; then
  ELEMENT_CHAT_KIT_DLL="$installed_kit"
fi
ELEMENT_CHAT_REPLAY_DLL="$(versioned_library TUFReplay TUFReplay)"
export ELEMENT_CHAT_REPLAY_DLL
if ! "$UNITY_EXE" -batchmode -quit -projectPath "$fixture" \
  -executeMethod Element.Editor.SettingsPreview.RenderChat -logFile "$out/editor.log" ||
  ! grep -q '^ELEMENT_CHAT_PREVIEW_OK' "$out/editor.log"; then
  grep -E 'error CS|Exception|Failed|error:|Assertion' "$out/editor.log" | tail -30 >&2 || true
  tail -30 "$out/editor.log" >&2
  exit 1
fi
grep '^ELEMENT_CHAT_' "$out/editor.log"
echo "Screenshots in $out"
