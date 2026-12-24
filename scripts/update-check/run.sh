#!/usr/bin/env bash
# Starts the packed mod through UMM again and again without the game (docs/auto-update.md): the real launcher, updater
# and mod, a local server in place of GitHub, and Unity's Mono, which the game runs on.
# run.sh <mod> [part of a scenario's name...], through ./scripts/run.sh update-check
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
build="$here/../../build"
mod="$1"
unity="${UNITY_EXE:-/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity}"
unity="${unity%/MacOS/Unity}"
mono="$(find "$unity" -path '*MonoBleedingEdge/bin/mono' -type f 2>/dev/null | head -n 1)"
if [[ -z "$mono" ]]; then
  echo "The update check needs the Unity editor's Mono. Set UNITY_EXE to the editor." >&2
  exit 1
fi

work="$build/update-check"
rm -rf "$work"
mkdir -p "$work/umm"
"${DOTNET_EXE:-dotnet}" build "$here/Launch.csproj" --configuration Release --nologo -v:quiet --output "$work/launch"
# UMM writes its log beside itself. A copy keeps the game's own log out of this.
for file in UnityModManager.dll dnlib.dll 0Harmony.dll; do
  cp "$(dirname "$UNITY_MOD_MANAGER_DLL")/$file" "$work/umm/"
done
# The zip code of the game's Mono lives in a library the editor keeps elsewhere.
home="${mono%/bin/mono}"
sed -e "s|\$mono_libdir|$home/lib|g" \
  -e "s|target=\"libMonoPosixHelper.dylib\"|target=\"$unity/Frameworks/libMonoPosixHelper.dylib\"|" \
  "$home/etc/mono/config" >"$work/mono.config"

exec node "$here/run.mjs" "$mod" "$build" "$mono" "$ADOFAI_MANAGED" "${@:2}"
