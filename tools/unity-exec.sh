#!/bin/bash
# Usage: tools/unity-exec.sh <Namespace.Class.Method>
# Runs an editor method headed (no -batchmode: the Personal license refuses headless runs) and quits.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP="/Applications/Unity/Hub/Editor/6000.6.7f1/Unity.app"
METHOD="${1:?method}"
if [ -e "$ROOT/Temp/UnityLockfile" ] && pgrep -f "Unity.app/Contents/MacOS/Unity -projectPath $ROOT -" >/dev/null; then
  echo "Unity Editor bu projeyi açık tutuyor, kapatın." >&2
  exit 4
fi
LOG="$ROOT/Logs/exec-run.log"
rm -f "$LOG"
# Started in the background (open -g): the editor window must not jump in front of the user's work.
open -g -n -a "$APP" --args -projectPath "$ROOT" -executeMethod "$METHOD" -quit -logFile "$LOG"
PID=""
for _ in $(seq 1 60); do
  PID=$(pgrep -nf "MacOS/Unity -projectPath $ROOT -executeMethod $METHOD")
  [ -n "$PID" ] && break
  sleep 1
done
if [ -z "$PID" ]; then echo "Unity başlamadı." >&2; exit 5; fi
while kill -0 "$PID" 2>/dev/null; do
  if grep -q "error CS" "$LOG" 2>/dev/null && grep -q "TrimDiskCacheJob\|Compilation failed\|Scripts have compiler errors" "$LOG" 2>/dev/null; then
    sleep 3; kill "$PID" 2>/dev/null; break
  fi
  sleep 2
done
# Not our child any more (open started it), so the exit code comes from the log.
CODE=0
grep -qE "error CS|Exception: " "$LOG" 2>/dev/null && CODE=1
grep -E "error CS|Exception|Match3:" "$LOG" | sort -u | head -30
exit $CODE
