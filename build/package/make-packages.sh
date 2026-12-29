#!/usr/bin/env bash
# Builds the portable packages of the server for Windows and Linux into <out-dir> (ADR 0013, ADR 0034).
# With <apk> they also hold the Android app, which the server hands out to phones (ADR 0018); without it, it offers none.
# Run from the repository root after `npm ci` in both web apps. Each package holds the self-contained server under app/
# (for Windows with the program that shows its symbol, ADR 0045),
# a start script that keeps the data in data/ next to it, and the licence files the AGPL asks to pass on.
set -euo pipefail
out="${1:?usage: make-packages.sh <out-dir> [<apk>]}"
apk="${2:-}"
[ -z "$apk" ] || [ -f "$apk" ] || { echo "::error::There is no Android app at $apk." >&2; exit 1; }
version="$(dotnet msbuild src/RunnersDesk.Server -getProperty:Version)"
[ -n "$version" ] || { echo "::error::Could not read the version from Directory.Build.props." >&2; exit 1; }
mkdir -p "$out"
work="$(mktemp -d)"
for rid in win-x64 linux-x64; do
  name="RunnersDesk-$version-$rid"
  dir="$work/$name"
  # First, because the list of libraries is made with the web pages and names the part of .NET this program needs.
  [ "$rid" != win-x64 ] || dotnet restore src/RunnersDesk.Desktop -r "$rid" -p:SelfContained=true
  dotnet publish src/RunnersDesk.Server -c Release -r "$rid" --self-contained true -o "$dir/app"
  # The program with the symbol near the clock goes into the same folder: it is the server, but gets no web pages by itself.
  [ "$rid" != win-x64 ] || dotnet publish src/RunnersDesk.Desktop -c Release -r "$rid" --self-contained true -o "$dir/app"
  # Where the server looks for it, see AddTiming.
  if [ -n "$apk" ]; then
    mkdir "$dir/app/android"
    cp "$apk" "$dir/app/android/RunnersDesk.apk"
  fi
  # The web pages are part of the server; a package without them would start but show nothing.
  for f in wwwroot/index.html wwwroot/t/index.html wwwroot/t/sw.js; do
    [ -f "$dir/app/$f" ] || { echo "::error::$name lacks app/$f." >&2; exit 1; }
  done
  # The package brings .NET along, whose licence has to be passed on like that of every library ("Über RunnersDesk").
  grep -q "Microsoft.NETCore.App.Runtime.$rid" "$dir/app/wwwroot/libraries.json" || { echo "::error::$name does not list .NET among its libraries." >&2; exit 1; }
  # Without it the first sign-in after a start takes two to three times as long, see Directory.Build.props.
  for f in "$dir"/app/RunnersDesk*.runtimeconfig.json; do
    grep -q '"System.Runtime.TieredCompilation.QuickJitForLoops": false' "$f" || { echo "::error::$name lacks the setting for a fast first sign-in in ${f##*/}." >&2; exit 1; }
  done
  cp LICENSE LICENSING.md build/package/LIESMICH-README.txt "$dir/"
  cp -r LICENSES "$dir/"
  if [ "$rid" = win-x64 ]; then
    for f in RunnersDesk.exe de/RunnersDesk.resources.dll; do
      [ -f "$dir/app/$f" ] || { echo "::error::$name lacks app/$f." >&2; exit 1; }
    done
    grep -q "Microsoft.WindowsDesktop.App.Runtime.$rid" "$dir/app/wwwroot/libraries.json" || { echo "::error::$name does not list .NET for windows among its libraries." >&2; exit 1; }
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
