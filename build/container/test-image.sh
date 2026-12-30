#!/usr/bin/env bash
# Starts the image the way a platform would and checks what only shows in a container (ADR 0039):
# no root, read-only file system, data surviving an update, a clean stop, and a PostgreSQL server that starts later.
set -euo pipefail
image="${1:?usage: test-image.sh <image> <version>}"
version="${2:?usage: test-image.sh <image> <version>}"
# The same version as in PostgresServer.cs
postgres=postgres:18.1-alpine
id="rd-test-$$"
cookies=$(mktemp)
hardened=(--read-only --tmpfs /tmp --cap-drop ALL --security-opt no-new-privileges)

cleanup() {
  docker rm -f "$id" "$id-db" > /dev/null 2>&1 || true
  docker volume rm "$id" > /dev/null 2>&1 || true
  docker network rm "$id" > /dev/null 2>&1 || true
}
trap 'cleanup; rm -f "$cookies"' EXIT

fail() {
  echo "::error::$1"
  docker logs "$id" 2>&1 | tail -40
  exit 1
}

# Port on the host; Docker picks a new one with every start.
url() { echo "http://$(docker port "$id" 5080/tcp | head -1)$1"; }
code() { curl -s -o /dev/null -m 5 -w '%{http_code}' "$(url "$1")" || true; }
wait_for() { # <path> <status> <seconds>
  for _ in $(seq 1 "$3"); do
    [ "$(code "$1")" = "$2" ] && return 0
    sleep 1
  done
  fail "$1 did not answer $2 within $3 s"
}

echo "== SQLite in a volume"
[ "$(docker image inspect -f '{{.Config.User}}' "$image")" = 1654 ] || fail "the image does not run as user 1654"
start_sqlite() { docker run -d --name "$id" "${hardened[@]}" -v "$id:/data" -p 127.0.0.1::5080 "$image" > /dev/null; }
start_sqlite
wait_for /health/ready 200 30
[ "$(curl -fsS "$(url /api/status)" | jq -r .version)" = "$version" ] || fail "the status does not name version $version"
for page in / /t/; do [ "$(code "$page")" = 200 ] || fail "page $page did not load"; done
[ "$(code /api/android-app)" = 200 ] || fail "the image has no Android app to hand out"
tap='{"events":[{"id":"01a29992-1111-7000-8000-0000aaaaaaaa","deviceId":"01a29992-2222-7000-8000-0000bbbbbbbb",
  "timeBase":"01a29992-3333-7000-8000-0000cccccccc","seq":1,"type":"Tap","monoTs":1,"wallTs":1700000000000,"payload":null}]}'
[ "$(curl -s -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' -d "$tap" "$(url /api/timing/events)")" = 401 ] \
  || fail "the server took a time from a phone that has not joined"
# In a container nobody is known without a sign-in, and passwords need 15 characters.
[ "$(code /api/timing/join-code)" = 401 ] || fail "a stranger sees the code for joining"
# Like a reverse proxy that ends HTTPS. curl keeps the secure cookies, because the address is this computer.
sign_in() { # <path> <json> [protocol]
  curl -sS -o /dev/null -m 30 -w '%{http_code}' -b "$cookies" -c "$cookies" -H "X-Forwarded-Proto: ${3:-https}" -H 'Content-Type: application/json' -d "$2" "$(url "$1")"
}
[ "$(sign_in /api/setup '{"club":"SV Musterdorf","user":"Alex","password":"warmer tee am ziel"}' http)" = 403 ] || fail "the server took a password without HTTPS"
[ "$(sign_in /api/setup '{"club":"SV Musterdorf","user":"Alex","password":"warmer tee"}')" = 422 ] || fail "the server took a short password"
[ "$(sign_in /api/setup '{"club":"SV Musterdorf","user":"Alex","password":"warmer tee am ziel"}')" = 204 ] || fail "setting up the club failed"
# Joins like the Android app, which gets its key in the answer.
join="{\"code\":\"$(curl -fsS -b "$cookies" "$(url /api/timing/join-code)" | jq -r .code)\",\"deviceId\":\"01a29992-2222-7000-8000-0000bbbbbbbb\",\"keyInBody\":true}"
key=$(curl -fsS -H 'Content-Type: application/json' -d "$join" "$(url /api/timing/join)" | jq -r .key)
curl -fsS -H 'Content-Type: application/json' -H "Authorization: Bearer $key" -d "$tap" "$(url /api/timing/events)" \
  | jq -e '.stored | length == 1' > /dev/null \
  || fail "the time was not stored"
docker stop -t 20 "$id" > /dev/null
[ "$(docker inspect -f '{{.State.ExitCode}}' "$id")" = 0 ] || fail "the server did not stop cleanly"
docker rm "$id" > /dev/null
start_sqlite
wait_for /health/ready 200 30
[ "$(sign_in /api/session '{"password":"warmer tee am ziel"}')" = 204 ] || fail "signing in after replacing the container failed"
curl -fsS -b "$cookies" "$(url /api/timing/events)" | jq -e '.taps | length == 1' > /dev/null || fail "the time is gone after replacing the container"
docker rm -f "$id" > /dev/null

echo "== PostgreSQL that starts after the server"
docker network create "$id" > /dev/null
docker run -d --name "$id" "${hardened[@]}" --network "$id" -p 127.0.0.1::5080 \
  -e RUNNERSDESK_DATABASE__TYPE=postgresql \
  -e "RUNNERSDESK_DATABASE__CONNECTION=Host=$id-db;Database=runnersdesk;Username=postgres;Password=test" "$image" > /dev/null
sleep 5
[ "$(docker inspect -f '{{.State.Running}}' "$id")" = true ] || fail "the server did not wait for the database"
docker run -d --name "$id-db" --network "$id" -e POSTGRES_PASSWORD=test "$postgres" > /dev/null
wait_for /health/ready 200 50
# Not grep -q: it stops reading at the first match, docker then fails on the closed pipe, and pipefail reports that.
docker logs "$id" 2>&1 | grep 'Waiting for the database' > /dev/null || fail "the log does not mention the wait"
docker stop "$id-db" > /dev/null
wait_for /health/ready 503 20
[ "$(code /health/live)" = 200 ] || fail "the server does not count as alive without its database"
docker start "$id-db" > /dev/null
wait_for /health/ready 200 30
echo "The image works."
