#!/usr/bin/env bash
# Smoke test for WorkflowDemo: starts shipping-app and workflow-app with `dapr run -f`,
# restocks the inventory, runs the demo's /validateOrder request and waits for COMPLETED.
# It then checks that the shipment was registered and the inventory went down by the
# ordered quantity. Exits non-zero on any failure. Always stops what it started.
#
# Run from anywhere; the script changes to the repo root. Needs Dapr initialized (Redis on
# localhost:6379 is the inventory and actor state store).
# In CI the shared helper scripts are checked out in .ci-shared/. Locally, copy them there
# or point CI_SHARED at a folder that contains ci/wait-for-http.sh and ci/wait-for-workflow.sh.
set -euo pipefail

# Job control puts the background `dapr run` in its own process group, so the EXIT trap
# can kill the group (dapr, daprd and both apps) even when `dapr stop` can't.
set -m

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
ci_dir="${CI_SHARED:-.ci-shared}/ci"
for helper in wait-for-http.sh wait-for-workflow.sh; do
  if [[ ! -x "$ci_dir/$helper" ]]; then
    echo "Missing $ci_dir/$helper. See the header of $0." >&2
    exit 2
  fi
done

run_file=WorkflowDemo/dapr.yaml
workflow_app=5049 # appPort of workflow-app
shipping_app=5051 # appPort of shipping-app
workflow_dapr=3504 # daprHTTPPort of workflow-app
shipping_dapr=3506 # daprHTTPPort of shipping-app
state_port=6379    # Redis, the state store in WorkflowDemo/Resources
log="$root/smoke-workflow.log"
instance="smoke-$$-$(date +%s)"
run_pid=""

cleanup() {
  local code=$?
  trap - EXIT
  dapr stop -f "$run_file" >/dev/null 2>&1 || true
  if [[ -n "$run_pid" ]]; then
    kill -TERM -- "-$run_pid" 2>/dev/null || true
    for _ in 1 2 3 4 5 6 7 8 9 10; do
      kill -0 "$run_pid" 2>/dev/null || break
      sleep 1
    done
    kill -KILL -- "-$run_pid" 2>/dev/null || true
    wait "$run_pid" 2>/dev/null || true
  fi
  # When a sidecar fails to start, `dapr run` exits and can leave the app it started behind
  # (it runs in its own process group), so sweep up anything launched from this checkout.
  pkill -TERM -f "$root/WorkflowDemo/(WorkflowApp|ShippingApp)/bin/" 2>/dev/null || true
  pkill -TERM -f "daprd.*$root/WorkflowDemo" 2>/dev/null || true
  if [[ $code -ne 0 && -f "$log" ]]; then
    echo "--- dapr run output (last 200 lines) ---" >&2
    tail -n 200 "$log" >&2 || true
  fi
  exit $code
}
trap cleanup EXIT
trap 'exit 143' TERM
trap 'exit 130' INT

port_open() { (exec 3<>"/dev/tcp/127.0.0.1/$1") 2>/dev/null; }

for port in "$workflow_app" "$shipping_app" "$workflow_dapr" "$shipping_dapr"; do
  if port_open "$port"; then
    echo "Something already listens on port ${port}. Stop it first (dapr stop -f $run_file)." >&2
    exit 1
  fi
done
if ! port_open "$state_port"; then
  echo "Nothing listens on port ${state_port}. The state store needs Redis (dapr init starts it)." >&2
  exit 1
fi

dotnet build WorkflowDemo/ShippingApp/ShippingApp.csproj --nologo -v q
dotnet build WorkflowDemo/WorkflowApp/WorkflowApp.csproj --nologo -v q

dapr run -f "$run_file" >"$log" 2>&1 &
run_pid=$!

"$ci_dir/wait-for-http.sh" "http://localhost:${shipping_dapr}/v1.0/healthz" 120
"$ci_dir/wait-for-http.sh" "http://localhost:${workflow_dapr}/v1.0/healthz" 120

# The "Restock inventory" request in WorkflowDemo/local.http: sets the stock to 5.
curl -fsS -X POST "http://localhost:${workflow_app}/inventory/restock" \
  -H "Content-Type: application/json" \
  -d '{"productId": "RBD1000", "quantity": 5}' -o /dev/null

# The "Schedule a workflow instance via the .NET application" request: orders 2 rubber ducks.
curl -fsS -X POST "http://localhost:${workflow_app}/validateOrder" \
  -H "Content-Type: application/json" \
  -d "{\"id\": \"$instance\", \"orderItem\": {\"productId\": \"RBD1000\", \"productName\": \"RubberDuck\", \"quantity\": 2, \"totalPrice\": 5.00}, \"contactInfo\": {\"country\": \"The Netherlands\"}}" \
  -o /dev/null

"$ci_dir/wait-for-workflow.sh" "$workflow_dapr" "$instance" 120 COMPLETED

# COMPLETED also covers the compensation path (shipment registration failed and the
# inventory update was undone), so check the output for a registered shipment.
output="$(curl -fsS "http://localhost:${workflow_dapr}/v1.0/workflows/dapr/$instance")"
if [[ "$output" != *'isRegistered\":true'* ]]; then
  echo "Expected a registered shipment. Workflow response: $output" >&2
  exit 1
fi
inventory="$(curl -fsS "http://localhost:${workflow_app}/inventory/RBD1000")"
if [[ "$inventory" != *'"quantity":3'* ]]; then
  echo "Expected the inventory to drop from 5 to 3. Got: $inventory" >&2
  exit 1
fi

echo "smoke-workflow OK"
