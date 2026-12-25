#!/usr/bin/env bash
# Builds the portable packages of the server for Windows and Linux into <out-dir> (ADR 0013, ADR 0034).
# Run from the repository root after `npm ci` in both web apps. Each package holds the self-contained server under app/,
# a start script that keeps the data in data/ next to it, and the licence files the AGPL asks to pass on.
set -euo pipefail
out="${1:?usage: make-packages.sh <out-dir>}"
version="$(dotnet msbuild src/RunnersDesk.Server -getProperty:Version)"
[ -n "$version" ] || { echo "::error::Could not read the version from Directory.Build.props." >&2; exit 1; }
mkdir -p "$out"
work="$(mktemp -d)"
for rid in win-x64 linux-x64; do
  name="RunnersDesk-$version-$rid"
  dir="$work/$name"
  dotnet publish src/RunnersDesk.Server -c Release -r "$rid" --self-contained true -o "$dir/app"
  # The web pages are part of the server; a package without them would start but show nothing.
  for f in wwwroot/index.html wwwroot/t/index.html wwwroot/t/sw.js; do
    [ -f "$dir/app/$f" ] || { echo "::error::$name lacks app/$f." >&2; exit 1; }
  done
  # The package brings .NET along, whose licence has to be passed on like that of every library ("Über RunnersDesk").
  grep -q "Microsoft.NETCore.App.Runtime.$rid" "$dir/app/wwwroot/libraries.json" || { echo "::error::$name does not list .NET among its libraries." >&2; exit 1; }
  cp LICENSE LICENSING.md build/package/LIESMICH-README.txt "$dir/"
  cp -r LICENSES "$dir/"
  if [ "$rid" = win-x64 ]; then
    cp build/package/start.cmd "$dir/"
    (cd "$work" && zip -qr "$OLDPWD/$out/$name.zip" "$name")
  else
    cp build/package/start.sh "$dir/"
    chmod +x "$dir/start.sh" "$dir/app/RunnersDesk.Server"
    tar -czf "$out/$name.tar.gz" -C "$work" "$name"
  fi
done
echo "version=$version"
ls -l "$out"
