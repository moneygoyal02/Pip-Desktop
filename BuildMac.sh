#!/bin/bash
# Build locally with the current Apple command line developer tools.
# This is an ad-hoc development signature, not a distribution signature.
set -eu
cd "$(dirname "$0")"
out='release/Pip Desktop.app'
if [[ -e "$out" ]]; then
    printf 'Move the previous bundle first: %s\n' "$out"
    exit 1
fi
mkdir -p "$out/Contents/MacOS" "$out/Contents/Resources"
cp source/Mac/Info.plist "$out/Contents/Info.plist"
cp source/Shared/feeds.txt source/Mac/Pip.icns source/Mac/return.png "$out/Contents/Resources/"
cp source/Shared/pip.png "$out/Contents/Resources/walk.png"
xcrun clang -arch x86_64 -arch arm64 -mmacosx-version-min=11.0 -fobjc-arc -O2 \
    -framework Foundation -framework AppKit -framework CoreFoundation -framework ApplicationServices \
    source/Mac/Pip.m -o "$out/Contents/MacOS/Pip"
codesign --force --sign - "$out"
codesign --verify --strict --all-architectures --verbose=2 "$out"
lipo -archs "$out/Contents/MacOS/Pip"
