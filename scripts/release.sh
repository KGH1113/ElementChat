#!/usr/bin/env bash
# release.sh <mod> [--yes]: publishes main as the GitHub release that installed copies update themselves from
# (docs/auto-update.md). It builds, tests and tries the package, uploads a draft, checks the upload and publishes
# it after asking. --yes does not ask. Through ./scripts/run.sh release.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
mod="$1"
repository="KGH1113/$mod"
case "$#:${2:-}" in
  1:) confirmed=0 ;;
  2:--yes) confirmed=1 ;;
  *) echo "Usage: ./scripts/run.sh release [--yes]" >&2; exit 2 ;;
esac

fail() {
  echo "Error: $*" >&2
  exit 1
}

cd "$root"
version="$(node -p 'require(process.argv[1]).Version' "$root/$mod/Info.json")"
tag="v$version"

# A release is main as GitHub has it, in a repository players can read, at a version not yet out.
gh auth status >/dev/null 2>&1 || fail "gh is not signed in. Run: gh auth login"
grep -q "https://github.com/$repository/releases/" "$mod/Updates/ModIdentity.cs" ||
  fail "Installed copies read other releases than $repository's ($mod/Updates/ModIdentity.cs)."
[[ "$(gh repo view --json nameWithOwner --jq .nameWithOwner)" == "$repository" ]] ||
  fail "origin is not $repository, which installed copies read."
[[ "$(gh repo view --json isPrivate --jq .isPrivate)" == false ]] ||
  fail "$repository is private, so no player can download from it. Make it public first."
[[ "$(git rev-parse --abbrev-ref HEAD)" == main ]] || fail "Releases are made from main."
[[ -z "$(git status --porcelain)" ]] || fail "The working tree has changes. Commit them first."
git fetch --quiet origin main
[[ "$(git rev-parse HEAD)" == "$(git rev-parse origin/main)" ]] || fail "main differs from origin/main. Push or pull first."
[[ -z "$(git ls-remote --tags origin "refs/tags/$tag")" ]] || fail "$tag is out already. Set a higher version."
if gh release view "$tag" >/dev/null 2>&1; then
  fail "$tag has a release or a draft already. Delete the draft (gh release delete $tag) or set a higher version."
fi
[[ -z "$(git -C "$ELEMENT_SOURCE_ROOT" status --porcelain -- Element.Launcher Element.Updater)" ]] ||
  fail "The shared launcher or updater has uncommitted changes ($ELEMENT_SOURCE_ROOT)."

# Nothing in there may take the answer to the question below.
"$root/scripts/run.sh" update-check </dev/null

assets=("build/$mod-macos.zip" "build/$mod-windows.zip" "build/$mod.update.json")
notes=(--generate-notes)
if [[ -f "docs/releases/$version.md" ]]; then notes=(--notes-file "docs/releases/$version.md"); fi
gh release create "$tag" "${assets[@]}" --draft --target "$(git rev-parse HEAD)" --title "$mod $version" "${notes[@]}"
uploaded="$(gh release view "$tag" --json assets --jq '.assets[] | "\(.name) \(.size)"')"
for asset in "${assets[@]}"; do
  grep -Fxq "$(basename "$asset") $(wc -c <"$asset" | tr -d '[:space:]')" <<<"$uploaded" ||
    fail "The draft's $(basename "$asset") is not the local file. Delete the draft (gh release delete $tag) and start over."
done

if [[ "$confirmed" == 0 ]]; then
  read -r -p "Publish $tag to every player now? [y/N] " answer || answer=""
  if [[ "$answer" != [yY] ]]; then
    echo "Left $tag as a draft. Publish it with: gh release edit $tag --draft=false --latest"
    exit 0
  fi
fi
gh release edit "$tag" --draft=false --latest >/dev/null

# What an installed copy reads, without signing in. GitHub can take a moment to point it at the new release.
latest="https://github.com/$repository/releases/latest/download/$mod.update.json"
for _ in 1 2 3 4 5 6 7 8 9 10; do
  if curl -fsSL "$latest" 2>/dev/null | cmp -s - "build/$mod.update.json"; then
    echo "Players now get $mod $version."
    exit 0
  fi
  sleep 3
done
fail "$tag is out, but $latest is not its manifest yet. Check that $tag is marked Latest on GitHub."
