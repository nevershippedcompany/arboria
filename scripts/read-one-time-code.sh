#!/usr/bin/env bash
# Run from the private administrative host. stdout belongs to the exec session.
set -euo pipefail

reference=${1:-}
if [[ ! "$reference" =~ ^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$ ]]; then
  printf '%s\n' 'Provide the verification reference displayed by the app.' >&2
  exit 2
fi
code_file="/run/genealogy-codes/$reference.code"
if [[ ! -f "$code_file" ]] || [[ $(find "$code_file" -mmin +9 -print -quit) ]]; then
  printf '%s\n' 'No current code is available for that reference.' >&2
  exit 1
fi
claimed="$code_file.read"
mv -- "$code_file" "$claimed"
trap 'rm -f -- "$claimed"' EXIT
cat -- "$claimed"
