#!/usr/bin/env bash
# Publishes the server into <dir> together with everything build/container/Dockerfile copies (ADR 0039).
# With <apk> also the Android app, which the server hands out to phones (ADR 0018).
# Run from the repository root after `npm ci` in both web apps. Then: docker build <dir>
set -euo pipefail
dir="${1:?usage: make-context.sh <dir> [<apk>]}"
apk="${2:-}"
[ -z "$apk" ] || [ -f "$apk" ] || { echo "::error::There is no Android app at $apk." >&2; exit 1; }
mkdir -p "$dir/data"
# Without a runtime identifier, so one publish holds the native SQLite library for every architecture.
dotnet publish src/RunnersDesk.Server -c Release --self-contained false -p:UseAppHost=false -o "$dir/app"
for f in wwwroot/index.html wwwroot/t/index.html wwwroot/t/sw.js \
  runtimes/linux-x64/native/libe_sqlite3.so runtimes/linux-arm64/native/libe_sqlite3.so; do
  [ -f "$dir/app/$f" ] || { echo "::error::The container lacks app/$f." >&2; exit 1; }
done
if [ -n "$apk" ]; then
  mkdir -p "$dir/app/android"
  cp "$apk" "$dir/app/android/RunnersDesk.apk"
fi
# Native libraries of systems the image does not run on
find "$dir/app/runtimes" -mindepth 1 -maxdepth 1 ! -name linux-x64 ! -name linux-arm64 -exec rm -rf {} +
cp build/container/Dockerfile LICENSE LICENSING.md "$dir/"
cp -r LICENSES "$dir/"
# An artifact of the CI does not keep empty folders.
touch "$dir/data/.keep"
du -sh "$dir"
