#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p .build
swiftc -O -o .build/lhan-vision main.swift \
  -framework AVFoundation -framework Vision -framework CoreMedia \
  -framework CoreImage -framework AppKit
