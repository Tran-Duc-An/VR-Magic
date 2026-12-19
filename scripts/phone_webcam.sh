#!/usr/bin/env bash
# Feed a phone camera into a v4l2loopback device so Unity's WebCamTexture sees it as a webcam.
# Phone: Android app "IP Webcam" -> Video preferences: resolution 640x480, landscape -> Start server.
# It shows an address like http://192.168.1.23:8080. Uniform downscale to 640 wide + centered crop to 480 high
# (keeps the principal point centered and the horizontal FOV unchanged). Padding would break
# the pinhole camera model WebcamHandSource uses (FOV is relative to the real image).
#
# Usage: scripts/phone_webcam.sh <phone-ip-or-url> [device]
#   scripts/phone_webcam.sh 192.168.1.23
#   scripts/phone_webcam.sh http://192.168.1.23:8080/video /dev/video0
set -euo pipefail

if [ $# -lt 1 ]; then
  echo "Usage: $0 <phone-ip-or-url> [device]" >&2
  exit 1
fi

src="$1"
case "$src" in
  http://*|https://*|rtsp://*) url="$src" ;;
  *:*) url="http://$src/video" ;;
  *) url="http://$src:8080/video" ;;
esac

dev="${2:-}"
if [ -z "$dev" ]; then
  for d in /sys/class/video4linux/video*; do
    [ -e "$d" ] || continue
    if grep -qi "iriun\|loopback\|dummy" "$d/name" 2>/dev/null; then dev="/dev/$(basename "$d")"; break; fi
  done
fi
if [ -z "$dev" ] || [ ! -e "$dev" ]; then
  echo "No v4l2loopback device found. Load it: sudo modprobe v4l2loopback exclusive_caps=1" >&2
  exit 1
fi

echo "Phone stream: $url"
echo "Webcam device: $dev ($(cat /sys/class/video4linux/$(basename "$dev")/name))"
echo "Ctrl-C to stop."

exec ffmpeg -hide_banner -loglevel warning \
  -fflags nobuffer -flags low_delay -probesize 32 -analyzeduration 0 \
  -i "$url" \
  -vf "scale=640:-2,crop=640:min(480\,ih),fps=30" \
  -pix_fmt yuyv422 -f v4l2 "$dev"
