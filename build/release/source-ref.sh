#!/usr/bin/env bash
# Prints "SOURCE_REF=<version>" if this build can become a release, for "$GITHUB_ENV". The dialog "Über RunnersDesk" then links
# to the tag, which is created only after the build (ADR 0034). A version that already has a tag is not released again; such a
# build prints nothing and links to its commit (build/web/about.mts).
set -euo pipefail
cd "$(dirname "$0")/../.."
value() { sed -n "s:.*<$1>\(.*\)</$1>.*:\1:p" Directory.Build.props; }
version="$(value VersionPrefix)"
suffix="$(value VersionSuffix)"
[ -n "$version" ] || { echo "::error::Could not read the version from Directory.Build.props." >&2; exit 1; }
version="$version${suffix:+-$suffix}"
status=0
git ls-remote --exit-code --tags origin "refs/tags/$version" > /dev/null || status=$?
case "$status" in
  0) echo "Version $version is already released; the source of this build is its commit." >&2 ;;
  # The code for "not found"; everything else is a fault, for example of the connection.
  2) echo "SOURCE_REF=$version" ;;
  *) echo "::error::Could not ask for the tag $version." >&2; exit 1 ;;
esac
