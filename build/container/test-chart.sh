#!/usr/bin/env bash
# Installs the chart with <image> into a throwaway Kubernetes cluster and checks that a stored time survives a new pod
# (ADR 0014). Needs Docker, kind, helm, kubectl, curl and jq. Run from the repository root.
set -euo pipefail
image="${1:?usage: test-chart.sh <image>}"
cluster="rd-chart-$$"
# The operator version the owner's cluster runs
operator=0.30.0
work="$(mktemp -d)"
cookies="$work/cookies"
# A configuration of its own, so that no other cluster can be reached by mistake
export KUBECONFIG="$work/kubeconfig"
forward=""

cleanup() {
  [ -z "$forward" ] || kill "$forward" 2> /dev/null || true
  kind delete cluster --name "$cluster" > /dev/null 2>&1 || true
}
trap cleanup EXIT

fail() {
  echo "::error::$1"
  kubectl get pods,pvc,cluster -A || true
  kubectl describe pods -l app.kubernetes.io/name=runnersdesk | tail -40 || true
  kubectl logs -l app.kubernetes.io/name=runnersdesk --all-containers --tail=60 || true
  exit 1
}

# Port-forwarding ends with the pod, so it is started again for every pod.
connect() {
  [ -z "$forward" ] || kill "$forward" 2> /dev/null || true
  kubectl port-forward deployment/test-runnersdesk 5097:5080 > "$work/forward.log" 2>&1 &
  forward=$!
  for _ in $(seq 1 20); do
    [ "$(curl -s -m 3 http://localhost:5097/health/ready || true)" = Healthy ] && return 0
    sleep 1
  done
  fail "the server is not ready through its port"
}

echo "== Cluster and database operator"
helm dependency build charts/runnersdesk > /dev/null
kind create cluster --name "$cluster" --wait 90s
kind load docker-image "$image" --name "$cluster"
helm install cnpg oci://ghcr.io/cloudnative-pg/charts/cloudnative-pg --version "$operator" \
  --namespace cnpg-system --create-namespace --wait --timeout 3m > /dev/null || fail "the database operator did not start"

echo "== Chart"
# Everything else stays at the defaults of the chart. One database instance is enough here.
helm install test charts/runnersdesk --set "image.repository=${image%:*}" --set "image.tag=${image##*:}" \
  --set dependencies.postgresql.depconfig.password=only-for-this-test \
  --set dependencies.postgresql.operator.cluster.instances=1 > /dev/null || fail "the chart was not accepted"
for _ in $(seq 1 60); do
  kubectl get deployment test-runnersdesk > /dev/null 2>&1 && break
  sleep 1
done
kubectl rollout status deployment/test-runnersdesk --timeout=5m || fail "the server did not become ready"
connect
# Forwarding makes this script look as if it ran beside the server. The image must not take that for the laptop at the finish line.
[ "$(curl -s -o /dev/null -w '%{http_code}' http://localhost:5097/api/timing/join-code)" = 401 ] || fail "a stranger sees the code for joining"
# Like the ingress, which ends HTTPS. curl keeps the secure cookies, because the address is this computer.
sign_in() { # <path> <json>
  curl -sS -o /dev/null -m 30 -w '%{http_code}' -H 'X-Forwarded-Proto: https' -b "$cookies" -c "$cookies" -H 'Content-Type: application/json' -d "$2" "http://localhost:5097$1"
}
[ "$(sign_in /api/setup '{"club":"SV Musterdorf","user":"Alex","password":"warmer tee am ziel"}')" = 204 ] || fail "setting up the club failed"
tap='{"events":[{"id":"01a29992-1111-7000-8000-0000aaaaaaaa","deviceId":"01a29992-2222-7000-8000-0000bbbbbbbb",
  "timeBase":"01a29992-3333-7000-8000-0000cccccccc","seq":1,"type":"Tap","monoTs":1,"wallTs":1700000000000,"payload":null}]}'
# Joins like the Android app, which gets its key in the answer.
join="{\"code\":\"$(curl -fsS -b "$cookies" http://localhost:5097/api/timing/join-code | jq -r .code)\",\"deviceId\":\"01a29992-2222-7000-8000-0000bbbbbbbb\",\"keyInBody\":true}"
key=$(curl -fsS -H 'Content-Type: application/json' -d "$join" http://localhost:5097/api/timing/join | jq -r .key)
curl -fsS -H 'Content-Type: application/json' -H "Authorization: Bearer $key" -d "$tap" http://localhost:5097/api/timing/events \
  | jq -e '.stored | length == 1' > /dev/null || fail "the time was not stored"

echo "== Behind an ingress"
# The ingress ends TLS and names the original protocol in a header; the log shows which one the server believes in.
curl -fsS -H 'X-Forwarded-Proto: https' http://localhost:5097/api/status > /dev/null
for _ in $(seq 1 5); do
  # Not "grep -q": it would end early and fail the pipe through pipefail
  kubectl logs deployment/test-runnersdesk -c test-runnersdesk | grep 'Request finished .* GET https://.*/api/status' > /dev/null && break
  sleep 1
done
kubectl logs deployment/test-runnersdesk -c test-runnersdesk | grep 'Request finished .* GET https://.*/api/status' > /dev/null \
  || fail "the server does not notice that the ingress was called with https"

echo "== New pod"
kubectl delete pod -l app.kubernetes.io/name=runnersdesk,pod.name=main > /dev/null
kubectl rollout status deployment/test-runnersdesk --timeout=3m || fail "the new pod did not become ready"
connect
[ "$(sign_in /api/session '{"password":"warmer tee am ziel"}')" = 204 ] || fail "signing in at the new pod failed"
curl -fsS -b "$cookies" http://localhost:5097/api/timing/events | jq -e '.taps | length == 1' > /dev/null || fail "the time is gone with the new pod"
echo "The chart works."
