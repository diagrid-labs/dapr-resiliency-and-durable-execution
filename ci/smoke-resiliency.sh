#!/usr/bin/env bash
# Smoke test for ResiliencyDemo: starts validation and profile with `dapr run -f`, then runs
# the requests from ResiliencyDemo/local.http. A valid profile is accepted (201) and can be
# read back through the Location header, an invalid one is rejected (400).
# Exits non-zero on any failure. Always stops what it started.
#
# Run from anywhere; the script changes to the repo root. Needs Dapr initialized (Redis on
# localhost:6379 is the state store).
# In CI the shared helper script is checked out in .ci-shared/. Locally, copy it there
# or point CI_SHARED at a folder that contains ci/wait-for-http.sh.
set -euo pipefail

# Job control puts the background `dapr run` in its own process group, so the EXIT trap
# can kill the group (dapr, daprd and both apps) even when `dapr stop` can't.
set -m

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
ci_dir="${CI_SHARED:-.ci-shared}/ci"
if [[ ! -x "$ci_dir/wait-for-http.sh" ]]; then
  echo "Missing $ci_dir/wait-for-http.sh. See the header of $0." >&2
  exit 2
fi

run_file=ResiliencyDemo/dapr.yaml
validation_app=5045  # appPort of validation
profile_app=5047     # appPort of profile
validation_dapr=3500 # daprHTTPPort of validation
profile_dapr=3502    # daprHTTPPort of profile
state_port=6379      # Redis, the state store in ResiliencyDemo/Resources
log="$root/smoke-resiliency.log"
profile_id="smoke-$$-$(date +%s)"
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
  pkill -TERM -f "$root/ResiliencyDemo/(ValidationService|ProfileService)/bin/" 2>/dev/null || true
  pkill -TERM -f "daprd.*$root/ResiliencyDemo" 2>/dev/null || true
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

for port in "$validation_app" "$profile_app" "$validation_dapr" "$profile_dapr"; do
  if port_open "$port"; then
    echo "Something already listens on port ${port}. Stop it first (dapr stop -f $run_file)." >&2
    exit 1
  fi
done
if ! port_open "$state_port"; then
  echo "Nothing listens on port ${state_port}. The state store needs Redis (dapr init starts it)." >&2
  exit 1
fi

dotnet build ResiliencyDemo/ProfileService/ProfileService.csproj --nologo -v q
dotnet build ResiliencyDemo/ValidationService/ValidationService.csproj --nologo -v q

dapr run -f "$run_file" >"$log" 2>&1 &
run_pid=$!

"$ci_dir/wait-for-http.sh" "http://localhost:${profile_dapr}/v1.0/healthz" 120
"$ci_dir/wait-for-http.sh" "http://localhost:${validation_dapr}/v1.0/healthz" 120

# "POST valid SocialProfileDetails": must be accepted and stored by the profile service.
headers="$(curl -fsS -D - -o /dev/null -X POST "http://localhost:${validation_app}/validate" \
  -H "Content-Type: application/json" \
  -d "{\"id\": \"$profile_id\", \"name\": \"Dapr\", \"discord\": \"https://bit.ly/dapr-discord\", \"bluesky\": \"https://bsky.app/profile/daprdev.bsky.social\", \"linkedin\": \"https://www.linkedin.com/company/daprdev\"}")"
location="$(printf '%s' "$headers" | tr -d '\r' | sed -n 's/^[Ll]ocation: *//p' | head -n 1)"
if [[ -z "$location" ]]; then
  echo "The validate response has no Location header. Headers: $headers" >&2
  exit 1
fi

# "GET SocialProfileDetails": follow the Location header the way local.http does.
profile="$(curl -fsS "http://${location}")"
if [[ "$profile" != *"\"id\":\"$profile_id\""* || "$profile" != *'"name":"Dapr"'* ]]; then
  echo "Unexpected profile from $location: $profile" >&2
  exit 1
fi

# "POST invalid SocialProfileDetails": no id, so the validator must reject it.
status="$(curl -sS -o /dev/null -w '%{http_code}' -X POST "http://localhost:${validation_app}/validate" \
  -H "Content-Type: application/json" \
  -d '{"name": "Dapr", "discord": "https://bit.ly/dapr-discord", "bluesky": "https://bsky.app/profile/daprdev.bsky.social", "linkedin": "https://www.linkedin.com/company/daprdev"}')"
if [[ "$status" != "400" ]]; then
  echo "Expected 400 for the invalid profile, got $status." >&2
  exit 1
fi

echo "smoke-resiliency OK"
