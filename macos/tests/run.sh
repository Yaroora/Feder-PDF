#!/bin/bash
set -euo pipefail
APP="${1:-macos/dist/Feder PDF.app}"
OUT="${2:-${RUNNER_TEMP:-/tmp}/feder-macos-qa}"
mkdir -p "$OUT"
"$APP/Contents/MacOS/FederPDF" --self-test "$OUT" >"$OUT/stdout.log" 2>&1 &
pid=$!
for ((i=0;i<180;i++)); do
  if ! kill -0 "$pid" 2>/dev/null; then
    wait "$pid"
    python3 - "$OUT/report.json" <<'PY'
import json,sys
r=json.load(open(sys.argv[1]))
assert r['failed']==0 and r['passed']>=10, r
assert r['architecture'] in ('arm64','x86_64')
print(f"Native tests: {r['passed']} passed on {r['architecture']}")
PY
    exit 0
  fi
  sleep 1
done
kill "$pid" 2>/dev/null || true
echo 'FAIL: native test process exceeded 180 seconds' >&2
exit 1
