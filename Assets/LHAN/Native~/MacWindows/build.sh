#!/bin/zsh
# Builds LHANWindows.bundle for Apple silicon and Intel. Restart Unity afterwards: a loaded plugin cannot be replaced.
set -e
cd "${0:a:h}"
out="../../Plugins/macOS/LHANWindows.bundle"
mkdir -p "$out/Contents/MacOS"
clang -bundle -fobjc-arc -fvisibility=hidden -O2 -Wall -mmacosx-version-min=11.0 -arch arm64 -arch x86_64 \
  -framework Cocoa -framework QuartzCore LHANWindows.m -o "$out/Contents/MacOS/LHANWindows"
cat > "$out/Contents/Info.plist" <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>LHANWindows</string>
<key>CFBundleIdentifier</key><string>com.lhan.windows</string>
<key>CFBundlePackageType</key><string>BNDL</string>
<key>CFBundleShortVersionString</key><string>1.0</string>
</dict></plist>
P
codesign --force -s - "$out"
echo "built $out"
