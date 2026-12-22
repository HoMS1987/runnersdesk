#!/usr/bin/env bash
# Writes the text of a GitHub release for <version> to <out-file> (ADR 0034). Run from the repository root.
#
# - Without CHANGELOG.md (before the first meaningful release, owner's decision of 22.12.2026): pre-releases get a
#   test-build notice, and the caller adds GitHub's generated notes ("mode=generated" on stdout). A final version is
#   refused, because it needs a changelog.
# - With CHANGELOG.md: a pre-release gets its CHANGELOG section; a final version its RELEASE_NOTES section plus a link to
#   the CHANGELOG, and the CHANGELOG must no longer hold pre-release sections of that version (they are merged on the
#   final release). A missing or empty section stops the release ("mode=file").
#
# Exit code 0 when <out-file> is ready, 1 otherwise, with the reason on stderr.
set -euo pipefail
version="${1:?usage: release-notes.sh <version> <out-file>}"
out="${2:?usage: release-notes.sh <version> <out-file>}"

fail() { echo "::error::$*" >&2; exit 1; }

# Prints the section "## [<version>] ..." up to the next "## [" heading.
section() {
  awk -v v="$1" '
    index($0, "## [" v "]") == 1 { on = 1; next }
    on && /^## \[/ { exit }
    on { print }
  ' "$2"
}

has_text() { grep -q "[^[:space:]]" "$1"; }

case "$version" in
  *-*) prerelease=true ;;
  *) prerelease=false ;;
esac

if [ ! -f CHANGELOG.md ]; then
  [ "$prerelease" = true ] || fail "Final version $version needs CHANGELOG.md and RELEASE_NOTES.md."
  printf '%s\n' "Test build for trying RunnersDesk out, not for use at events." > "$out"
  echo "mode=generated"
  exit 0
fi

if [ "$prerelease" = true ]; then
  section "$version" CHANGELOG.md > "$out"
  has_text "$out" || fail "CHANGELOG.md has no section with text for $version."
else
  if grep -qF "## [$version-" CHANGELOG.md; then
    fail "CHANGELOG.md still holds pre-release sections of $version; merge them into one section first."
  fi
  [ -f RELEASE_NOTES.md ] || fail "Final version $version needs RELEASE_NOTES.md."
  section "$version" RELEASE_NOTES.md > "$out"
  has_text "$out" || fail "RELEASE_NOTES.md has no section with text for $version."
  section "$version" CHANGELOG.md > "$out.changelog"
  has_text "$out.changelog" || fail "CHANGELOG.md has no section with text for $version."
  rm -f "$out.changelog"
  printf '\nAll changes: [CHANGELOG.md](../../blob/%s/CHANGELOG.md)\n' "$version" >> "$out"
fi
echo "mode=file"
