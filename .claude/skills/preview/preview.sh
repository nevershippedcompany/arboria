#!/usr/bin/env bash
# Builds the branch of the current worktree and publishes it on the tailnet, to try it from a phone.
#
#   preview.sh up       build, start and publish the preview of this branch (default)
#   preview.sh down     stop it and remove it from the tailnet (its data is kept)
#   preview.sh purge    same as down, and also forget its data
#   preview.sh status   list the previews running on this machine
#   preview.sh codes    print the last one-time codes sent by the API of this branch
#   preview.sh login    print a fresh one-click login link for the test account
#
# The preview holds a test account, created on the first `up`: TEST_EMAIL below. A login link carries a one-time
# code: it works once, within 10 minutes, after which `preview.sh login` gives a new one.
#
# Exit codes: 0 success, 2 Tailscale is not available, 1 anything else.
set -euo pipefail

root=$(git rev-parse --show-toplevel)
cd "$root"

branch=$(git branch --show-current)
branch=${branch:-$(basename "$root")}
slug=$(printf '%s' "$branch" | tr '[:upper:]' '[:lower:]' | tr -c 'a-z0-9' '-' | sed -E 's/-+/-/g; s/^-|-$//g' | cut -c1-40)
project="genealogie-preview-$slug"
compose=(docker compose -p "$project" -f compose.preview.yaml)

readonly TEST_EMAIL=johndoe@acme.com
readonly TEST_NAME="John Doe"

fail() { echo "preview: $*" >&2; exit 1; }

tailscale_dns_name() {
  command -v tailscale >/dev/null || { echo "preview: the tailscale command is not installed." >&2; exit 2; }
  local status
  status=$(tailscale status --json 2>/dev/null) || { echo "preview: Tailscale is not running." >&2; exit 2; }
  python3 -c '
import json, sys
status = json.loads(sys.argv[1])
if status.get("BackendState") != "Running":
    sys.exit("preview: Tailscale is not connected (state: %s)." % status.get("BackendState"))
print(status["Self"]["DNSName"].rstrip("."))' "$status" || exit 2
}

# The local port of the running preview of this branch, if any. The variables only satisfy the compose file.
running_port() {
  PREVIEW_PORT=0 PREVIEW_URL=none "${compose[@]}" port web 8080 2>/dev/null | awk -F: '{print $NF}' || true
}

port_in_use() { lsof -nP -iTCP:"$1" -sTCP:LISTEN >/dev/null 2>&1; }

# The port the preview of this branch already uses, or a stable one derived from the branch name that is free.
preview_port() {
  local current
  current=$(running_port)
  if [[ -n "$current" ]]; then
    echo "$current"
    return
  fi
  local port=$((5400 + $(printf '%s' "$slug" | cksum | cut -d' ' -f1) % 500))
  while port_in_use "$port" || tailscale serve status 2>/dev/null | grep -qE ":$port([^0-9]|$)"; do
    port=$((port + 1))
  done
  echo "$port"
}

up() {
  local dns_name port url
  dns_name=$(tailscale_dns_name)
  port=$(preview_port)
  url="https://$dns_name:$port"

  echo "preview: building and starting '$branch' ($project) on local port $port…"
  PREVIEW_PORT=$port PREVIEW_URL=$url "${compose[@]}" up -d --build --wait 2>&1 | tail -n 5

  for _ in $(seq 1 60); do
    curl -fsS "http://127.0.0.1:$port/config.json" >/dev/null 2>&1 && break
    sleep 1
  done
  curl -fsS "http://127.0.0.1:$port/config.json" >/dev/null || fail "the web host does not answer on port $port (see: ${compose[*]} logs)."

  tailscale serve --bg --yes --https="$port" "http://127.0.0.1:$port" >/dev/null \
    || fail "tailscale serve failed. HTTPS certificates may need enabling for the tailnet (admin console > DNS > HTTPS Certificates)."

  echo "preview: ready at $url"
  echo "PREVIEW_URL=$url"
  login
}

api_logs() { PREVIEW_PORT=0 PREVIEW_URL=none "${compose[@]}" logs --no-log-prefix api 2>/dev/null || true; }

# Asks the API for a one-time code and waits for it in the logs, where the preview writes codes instead of emailing them.
# Prints "<verification id> <code>", or nothing when the request is refused.
request_code() {
  local path=$1 body=$2 before response verification code
  before=$(api_logs | grep -c "One-time code for $TEST_EMAIL:" || true)
  response=$(curl -sS -X POST "$local_url$path" -H 'Content-Type: application/json' -d "$body")
  verification=$(printf '%s' "$response" | python3 -c 'import json, sys; print(json.load(sys.stdin).get("verificationId", ""))' 2>/dev/null || true)
  [[ -n "$verification" ]] || return 0
  for _ in $(seq 1 20); do
    code=$(api_logs | grep "One-time code for $TEST_EMAIL:" | tail -n +"$((before + 1))" | tail -n 1 | awk '{print $NF}')
    if [[ -n "$code" ]]; then
      echo "$verification $code"
      return 0
    fi
    sleep 0.5
  done
  fail "no code for $TEST_EMAIL appeared in the logs of the API."
}

# Points the API calls at the running preview of this branch.
use_running_preview() {
  local port
  port=$(running_port)
  [[ -n "$port" ]] || fail "no preview is running for '$branch': run 'preview.sh up' first."
  public_url="https://$(tailscale_dns_name):$port"
  local_url="http://127.0.0.1:$port"
}

# Creates the test account on the first run, then prints "<verification id> <code>" of a pending login into it.
pending_login() {
  local pending verification code
  pending=$(request_code /api/logins "{\"email\":\"$TEST_EMAIL\"}")
  if [[ -z "$pending" ]]; then
    read -r verification code <<<"$(request_code /api/registrations "{\"email\":\"$TEST_EMAIL\",\"name\":\"$TEST_NAME\"}")"
    [[ -n "$code" ]] || fail "the test account $TEST_EMAIL could not be registered."
    curl -fsS -X POST "$local_url/api/registrations/$verification/confirmation" -H 'Content-Type: application/json' \
      -d "{\"code\":\"$code\"}" >/dev/null || fail "the registration of $TEST_EMAIL was refused."
    echo "preview: test account $TEST_EMAIL created." >&2
    pending=$(request_code /api/logins "{\"email\":\"$TEST_EMAIL\"}")
  fi
  [[ -n "$pending" ]] || fail "the API refused to send a login code to $TEST_EMAIL."
  echo "$pending"
}

# Prints a link that logs into the test account in one click.
login() {
  local verification code
  use_running_preview
  read -r verification code <<<"$(pending_login)"
  echo "preview: one-click login as $TEST_EMAIL (single use, valid 10 minutes):"
  echo "LOGIN_URL=$public_url/login?email=$TEST_EMAIL&verification=$verification&code=$code"
}


down() {
  local port
  port=$(running_port)
  if [[ -n "$port" ]] && command -v tailscale >/dev/null; then
    tailscale serve --https="$port" off >/dev/null 2>&1 || true
  fi
  PREVIEW_PORT=0 PREVIEW_URL=none "${compose[@]}" down "$@" 2>&1 | tail -n 3
  echo "preview: '$branch' stopped."
}

status() {
  docker compose ls --all --filter "name=genealogie-preview-" 
  echo
  tailscale serve status 2>/dev/null || echo "Tailscale is not available."
}

codes() {
  PREVIEW_PORT=0 PREVIEW_URL=none "${compose[@]}" logs --no-log-prefix api 2>/dev/null \
    | grep -o 'One-time code for .*' | tail -n 5 || echo "preview: no code sent yet."
}

case "${1:-up}" in
  up) up ;;
  down) down ;;
  purge) down --volumes ;;
  status) status ;;
  codes) codes ;;
  login) login ;;
  *) fail "unknown command '$1' (up, down, purge, status, codes, login)." ;;
esac
