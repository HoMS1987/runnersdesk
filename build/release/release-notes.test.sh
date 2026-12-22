#!/usr/bin/env bash
# Tests for release-notes.sh: each case builds a repository root in a temporary folder and checks exit code and text.
# Run: bash build/release/release-notes.test.sh (CI runs it on every pull request).
set -u
script="$(cd "$(dirname "$0")" && pwd)/release-notes.sh"
failures=0

# run <name> <expected exit> <version> <expected text or empty> ; files are prepared in $root before the call.
check() {
  local name="$1" expected_exit="$2" version="$3" expected_text="$4"
  local out="$root/notes.md" actual_exit=0
  (cd "$root" && bash "$script" "$version" "$out") >"$root/log" 2>&1 || actual_exit=$?
  if [ "$actual_exit" != "$expected_exit" ]; then
    echo "FAIL $name: exit $actual_exit, expected $expected_exit"; cat "$root/log"; failures=$((failures + 1)); return
  fi
  if [ -n "$expected_text" ] && ! grep -qF -- "$expected_text" "$out"; then
    echo "FAIL $name: notes lack '$expected_text'"; cat "$out"; failures=$((failures + 1)); return
  fi
  echo "ok   $name"
}

fresh() { root="$(mktemp -d)"; }

# Before the first meaningful release there is no CHANGELOG.md (owner's decision of 22.12.2026).
fresh
check "pre-release without changelog gets the test-build notice and generated notes" 0 "0.1.0-alpha01" "Test build"
grep -qx "mode=generated" "$root/log" || { echo "FAIL generated mode not reported"; failures=$((failures + 1)); }

fresh
check "final release without changelog is refused" 1 "0.1.0" ""

fresh
cat > "$root/CHANGELOG.md" <<'MD'
# Changelog

## [Unreleased]

## [0.2.0-rc01] - 2027-03-01

### Added

- Lap counting on phones.

## [0.1.0] - 2027-01-10

### Added

- Timing with phones.
MD
check "pre-release takes its changelog section" 0 "0.2.0-rc01" "Lap counting on phones."
grep -q "Timing with phones" "$root/notes.md" && { echo "FAIL section ran into the next version"; failures=$((failures + 1)); }

fresh
printf '# Changelog\n\n## [Unreleased]\n\n## [0.2.0-rc01] - 2027-03-01\n\n## [0.1.0] - 2027-01-10\n\n- x\n' > "$root/CHANGELOG.md"
check "empty changelog section is refused" 1 "0.2.0-rc01" ""

fresh
printf '# Changelog\n\n## [0.3.0-rc01] - 2027-03-01\n\n- y\n' > "$root/CHANGELOG.md"
check "missing changelog section is refused" 1 "0.2.0-rc02" ""

fresh
printf '# Changelog\n\n## [0.2.0] - 2027-04-01\n\n- Lap counting.\n\n## [0.2.0-rc01] - 2027-03-01\n\n- Lap counting.\n' > "$root/CHANGELOG.md"
printf '# Release Notes\n\n## [0.2.0] - 2027-04-01\n\nCount laps.\n' > "$root/RELEASE_NOTES.md"
check "final release with pre-release sections left in the changelog is refused" 1 "0.2.0" ""

fresh
printf '# Changelog\n\n## [0.2.0] - 2027-04-01\n\n- Lap counting.\n' > "$root/CHANGELOG.md"
check "final release without release notes is refused" 1 "0.2.0" ""

fresh
printf '# Changelog\n\n## [0.2.0] - 2027-04-01\n\n- Lap counting.\n' > "$root/CHANGELOG.md"
printf '# Release Notes\n\n## [0.2.0] - 2027-04-01\n\n**Lap counting** - count laps on phones.\n\n## [0.1.0] - 2027-01-10\n\nOld.\n' > "$root/RELEASE_NOTES.md"
check "final release takes its release notes section and links the changelog" 0 "0.2.0" "count laps on phones"
grep -qF "CHANGELOG.md" "$root/notes.md" || { echo "FAIL no changelog link"; failures=$((failures + 1)); }
grep -q "Old." "$root/notes.md" && { echo "FAIL release notes ran into the next version"; failures=$((failures + 1)); }

if [ "$failures" -gt 0 ]; then echo "$failures failure(s)"; exit 1; fi
echo "all release-notes tests passed"
