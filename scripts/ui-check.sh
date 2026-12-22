#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
host="${ELEMENT_SOURCE_ROOT:?Use ./scripts/run.sh ui-check}"
project="$host/Element.Unity"
if [[ ! -f "$host/scripts/ui-preview/prepare.mjs" || ! -d "$project/Assets" ]]; then
  echo "Unity preview needs Element's test project. Set ELEMENT_SOURCE_ROOT to the Element checkout." >&2
  exit 1
fi
UNITY_EXE="${UNITY_EXE:-/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity}"

# A separate Unity project, so font atlas writes and imports never touch Element.Unity.
fixture="$root/build/ElementChat.Unity"
out="$root/build/ElementChat-preview"
mkdir -p "$fixture" "$out"
for folder in Assets Packages ProjectSettings; do
  mkdir -p "$fixture/$folder"
  cp -R "$project/$folder/." "$fixture/$folder/"
done
target="$fixture/Assets/GeneratedSettingsPreview"
mkdir -p "$target/Editor"
node "$host/scripts/ui-preview/prepare.mjs" "$host" "$target"
node "$root/scripts/preview.mjs" "$root" "$target"
install -m 644 "$ADOFAI_MANAGED/Newtonsoft.Json.dll" "$target/Plugins/"
export ELEMENT_CHAT_PREVIEW="$out" UI_PREVIEW_SCALE=2 UNITY_MOD_MANAGER_DLL
unset ELEMENT_CHAT_REPLAY_DLL
export ELEMENT_CHAT_BIN="$root/ElementChat/bin/Release"
export ELEMENT_CHAT_KIT_DLL="$1"
versioned_library() {
  local folder="$ADOFAI_MODS_DIR/$1" version
  if [[ -f "$folder/Info.json" ]]; then
    version="$(node -p 'require(process.argv[1]).Version' "$folder/Info.json")"
    if [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ && -f "$folder/Runtime/versions/$version/$2.dll" ]]; then
      printf '%s' "$folder/Runtime/versions/$version/$2.dll"
    fi
  fi
}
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
