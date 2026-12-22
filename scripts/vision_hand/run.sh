#!/usr/bin/env bash
# Start the HandSpells Mac hand bridge (Apple Vision hand pose -> UDP -> Unity UdpHandLandmarkProvider).
# First run compiles VisionHands.swift with swiftc (no download, no Python packages).
# Arguments go to the binary (see --help): --fov 65, --port 5065, --mirrored.
# Simulator: --video <file.mp4> --loop --show-debug plays a clip instead of the live camera.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here"

bin=".build/vision_hands"
if [ ! -x "$bin" ] || [ VisionHands.swift -nt "$bin" ]; then
  mkdir -p .build
  echo "[bridge] compiling Vision hand tracker (swiftc)..."
  xcrun swiftc -O -swift-version 5 VisionHands.swift -o "$bin" \
    -framework AVFoundation -framework Vision -framework CoreMedia -framework CoreVideo -framework AppKit -framework Foundation
fi
exec "$bin" "$@"
