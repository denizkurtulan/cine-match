#!/bin/bash
# Usage: tools/ios-sim.sh
# Exports the Xcode project for the iOS Simulator (Unity must be closed) and builds the .app with xcodebuild.
# Prints the .app path on the last line. Launch it with the simulator panel or: xcrun simctl install booted <app>.
set -eu
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
"$ROOT/tools/unity-exec.sh" Match3.EditorTools.IosBuild.BuildSimulator | tee /dev/stderr | grep -q "iOS simulator export Succeeded"
DERIVED="$ROOT/Builds/iOS-Sim-Derived"
xcodebuild -project "$ROOT/Builds/iOS-Sim/Unity-iPhone.xcodeproj" -scheme Unity-iPhone -configuration Debug \
  -sdk iphonesimulator -destination "generic/platform=iOS Simulator" -derivedDataPath "$DERIVED" \
  CODE_SIGNING_ALLOWED=NO -quiet build >&2
find "$DERIVED/Build/Products/Debug-iphonesimulator" -maxdepth 1 -name "*.app" | head -1
