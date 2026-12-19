#!/usr/bin/env bash
# Start the HandSpells hand bridge (MediaPipe native -> UDP -> Unity UdpHandLandmarkProvider).
# First run sets up .venv and downloads the model. Arguments go to bridge.py (see --help).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here"

if [ ! -x .venv/bin/python ]; then
  python3 -m venv .venv
  .venv/bin/pip install -q --upgrade pip
  .venv/bin/pip install -q -r requirements.txt
fi
if [ ! -f models/hand_landmarker.task ]; then
  mkdir -p models
  curl -sSfL -o models/hand_landmarker.task \
    https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/latest/hand_landmarker.task
fi
exec .venv/bin/python -u bridge.py "$@"
