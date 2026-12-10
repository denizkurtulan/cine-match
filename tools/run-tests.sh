#!/bin/bash
# Usage: tools/run-tests.sh <EditMode|PlayMode> [testFilter]
# Runs Unity tests headed (no -batchmode: the Personal license refuses headless runs).
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP="/Applications/Unity/Hub/Editor/6000.6.7f1/Unity.app"
PLATFORM="${1:?EditMode or PlayMode}"
FILTER="${2:-}"
if [ -e "$ROOT/Temp/UnityLockfile" ] && pgrep -f "Unity.app/Contents/MacOS/Unity -projectPath $ROOT -" >/dev/null; then
  echo "Unity Editor bu projeyi açık tutuyor, kapatın." >&2
  exit 4
fi
RESULTS="$ROOT/Logs/$PLATFORM-results.xml"
LOG="$ROOT/Logs/$PLATFORM-run.log"
mkdir -p "$ROOT/Logs"
rm -f "$RESULTS" "$LOG"
ARGS=(-projectPath "$ROOT" -runTests -testPlatform "$PLATFORM" -testResults "$RESULTS" -logFile "$LOG")
[ -n "$FILTER" ] && ARGS+=(-testFilter "$FILTER")
# Started in the background (open -g): the editor window must not jump in front of the user's work every run.
open -g -n -a "$APP" --args "${ARGS[@]}"
PID=""
for _ in $(seq 1 60); do
  PID=$(pgrep -nf "MacOS/Unity -projectPath $ROOT -runTests")
  [ -n "$PID" ] && break
  sleep 1
done
if [ -z "$PID" ]; then echo "Unity başlamadı." >&2; exit 5; fi
# Headed Unity does not exit on compile errors; watch the log and stop it ourselves.
CODE=0
while kill -0 "$PID" 2>/dev/null; do
  if [ ! -f "$RESULTS" ] && grep -q "error CS" "$LOG" 2>/dev/null && grep -q "Compilation failed\|Scripts have compiler errors\|TrimDiskCacheJob" "$LOG" 2>/dev/null; then
    sleep 3
    kill "$PID" 2>/dev/null
    CODE=1
    break
  fi
  sleep 2
done
if [ ! -f "$RESULTS" ]; then
  echo "Sonuç dosyası yok (Unity çıkış kodu $CODE). Derleme hataları:" >&2
  grep -E "error CS|Scripting: Error|license" "$LOG" | sort -u | head -40 >&2
  exit 3
fi
python3 - "$RESULTS" <<'PY'
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
print(f"total={r.get('total')} passed={r.get('passed')} failed={r.get('failed')} skipped={r.get('skipped')}")
for tc in r.iter('test-case'):
    if tc.get('result') == 'Failed':
        msg = tc.find('failure/message')
        print("FAILED", tc.get('fullname'), "::", (msg.text or '').strip()[:400] if msg is not None else '')
sys.exit(0 if r.get('failed') == '0' else 2)
PY
