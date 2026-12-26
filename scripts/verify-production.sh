#!/usr/bin/env bash
set -euo pipefail
base=${1%/}
[[ "$base" == https://* ]] || { printf '%s\n' 'Use an HTTPS production base URL.' >&2; exit 2; }
probe_dir=$(mktemp -d)
trap 'rm -rf -- "$probe_dir"' EXIT
body=$probe_dir/body
headers=$probe_dir/headers

probe() {
  local expected=$1 method=$2 path=$3 status
  shift 3
  status=$(curl --silent --show-error --proto '=https' --tlsv1.2 --max-time 20 -D "$headers" -o "$body" \
    -w '%{http_code}' -X "$method" "$base$path" "$@")
  if [[ ! "$status" =~ ^($expected)$ ]]; then
    printf '%s %s returned %s, expected %s\n' "$method" "$path" "$status" "$expected" >&2
    exit 1
  fi
  grep -qiE '^X-Robots-Tag: noindex, nofollow' "$headers"
  grep -qiE '^X-Content-Type-Options: nosniff' "$headers"
  grep -qiE '^X-Frame-Options: DENY' "$headers"
  grep -qiE '^Referrer-Policy: no-referrer' "$headers"
  grep -qiE '^X-Genealogy-Version: [a-f0-9]{40}' "$headers"
  printf '%s %s %s\n' "$status" "$method" "$path"
}

id=00000000-0000-0000-0000-000000000001
probe '200' GET /login
grep -qiE '^Content-Security-Policy:' "$headers"
probe '200' GET /robots.txt
grep -qiE '^Disallow: /' "$body"
probe '401|403' GET /api/genealogy/tree
probe '401|403' GET "/api/genealogy/documents/$id"
probe '401|403' PUT "/api/genealogy/documents/$id/upload"
probe '401|403' GET /api/accounts/me
probe '401|403' GET /api/share-links
probe '401|403' GET /api/invitations
probe '401|403' GET /api/received-invitations
probe '401|403' GET "/api/received-invitations/$id/tree"
probe '404' GET /api/shared/tree
probe '404' GET /api/shared/tree -H "X-Share-Key: $id.sonde-fictive"
jq -e '.code == "share_link.not_found"' "$body" >/dev/null
probe '401|403' POST /api/oauth/authorizations -H 'Content-Type: application/json' --data '{}'
probe '401|403' POST /mcp -H 'Content-Type: application/json' --data '{}'
grep -qiE 'resource_metadata=' "$headers"
probe '200' GET /.well-known/oauth-authorization-server
jq -e --arg base "$base" '.issuer == $base and (.code_challenge_methods_supported | contains(["S256"]))' "$body" >/dev/null
probe '200' GET /.well-known/oauth-protected-resource/mcp
jq -e --arg resource "$base/mcp" '.resource == $resource' "$body" >/dev/null
probe '401|403' GET /api/accounts/me/person
# Anyone may register: a well-formed address would be sent a code, so the probe uses one that cannot receive any.
probe '400' POST /api/registrations -H 'Content-Type: application/json' --data '{"email":"sonde-fictive","name":"Sonde fictive"}'
jq -e '.code == "account.invalid_email_address"' "$body" >/dev/null
probe '404' POST /api/logins -H 'Content-Type: application/json' --data '{"email":"sonde-fictive@example.invalid"}'
jq -e '.code == "account.not_found"' "$body" >/dev/null
for entry in logins registrations; do
  probe '404' POST "/api/$entry/$id/confirmation" -H 'Content-Type: application/json' --data '{"code":"123456"}'
  jq -e '.code == "verification.not_found"' "$body" >/dev/null
done
printf 'Version %s\n' "$(awk 'tolower($1)=="x-genealogy-version:" { gsub(/\r/, "", $2); print $2 }' "$headers" | head -n 1)"
