#!/usr/bin/env bash
# Run only while the API is stopped so metadata, documents and keys share a recovery point.
set -euo pipefail
umask 077

backup_dir=/app/backups
cd "$backup_dir"

case "${1:-}" in
  create)
    id=$(date -u +%Y%m%dT%H%M%SZ)
    stage=$(mktemp -d .snapshot.XXXXXXXX)
    trap 'rm -rf -- "$stage"' EXIT
    tar -C /app -czf "$stage/records.tar.gz" data documents
    tar -C /app -czf "$stage/keys.tar.gz" keys
    (cd "$stage" && sha256sum records.tar.gz keys.tar.gz > SHA256SUMS)
    mv -T -- "$stage" "$id"
    printf '%s\n' "$id"
    ;;
  verify|restore)
    id=${2:-}
    if [[ ! "$id" =~ ^[0-9]{8}T[0-9]{6}Z$ ]]; then
      printf '%s\n' 'Provide a snapshot ID returned by create.' >&2
      exit 1
    fi
    cd "$id"
    sha256sum --check SHA256SUMS
    if [[ $1 == restore ]]; then
      for volume in /app/data /app/documents /app/keys; do
        if [[ -n $(find "$volume" -mindepth 1 -maxdepth 1 -print -quit) ]]; then
          printf 'Restore requires an empty volume at %s.\n' "$volume" >&2
          exit 1
        fi
      done
      tar --no-same-owner -C /app -xzf keys.tar.gz
      tar --no-same-owner -C /app -xzf records.tar.gz
    fi
    ;;
  *)
    printf '%s\n' 'Usage: snapshot {create|verify ID|restore ID}' >&2
    exit 2
    ;;
esac
