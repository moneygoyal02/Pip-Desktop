#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-only
# Native preview only. Ad-hoc signing is not Developer ID or notarization.
set -euo pipefail
cd "$(dirname "$0")"
version=$(cat VERSION)
plist='source/Mac/Info.plist'
if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-preview\.[0-9]+)?$ ]]; then
    echo 'Invalid VERSION' >&2
    exit 1
fi
plutil -lint "$plist"
if [[ $(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$plist") != "${version%%-*}" ||
      $(/usr/libexec/PlistBuddy -c 'Print :PipVersion' "$plist") != "$version" ]]; then
    echo 'Mac version metadata does not match VERSION.' >&2
    exit 1
fi
name='Pip Desktop.app'
package="Pip-Desktop-${version}-macOS.zip"
if [[ -e "release/$name" || -e "release/$package" ]]; then
    echo 'Build into a clean checkout. Existing bundles and archives are not overwritten.' >&2
    exit 1
fi
mkdir -p build release
stage=$(mktemp -d "$PWD/build/mac.XXXXXXXX")
trap 'rm -rf "$stage"' EXIT
bundle="$stage/$name"
contents="$bundle/Contents"
mkdir -p "$contents/MacOS" "$contents/Resources"
cp "$plist" "$contents/Info.plist"
cp source/Mac/Pip.icns source/Mac/return.png source/Shared/feeds.txt "$contents/Resources/"
cp source/Shared/pip.png "$contents/Resources/walk.png"
cp LICENSE "$contents/Resources/LICENSE.txt"
cp PRIVACY.md "$contents/Resources/PRIVACY.txt"

flags=(-std=gnu11 -fobjc-arc -mmacosx-version-min=11.0 -O2
       -framework Foundation -framework AppKit -framework CoreFoundation -framework ApplicationServices)
# Test the actual Objective-C matcher and timing functions on the host CPU.
# Neither the test runner nor its entry point is part of the application.
xcrun clang "${flags[@]}" source/Tests/MacChecks.m -o "$stage/MacChecks"
"$stage/MacChecks" "$contents/Resources/feeds.txt"
xcrun clang -arch x86_64 -arch arm64 "${flags[@]}" source/Mac/Pip.m -o "$contents/MacOS/Pip"
lipo -verify_arch x86_64 arm64 "$contents/MacOS/Pip"
codesign --force --sign - "$bundle"
codesign --verify --strict --all-architectures --verbose=2 "$bundle"

# Use a Mac archiver to keep permissions. Verify the extracted archive too.
ditto -c -k --keepParent "$bundle" "$stage/$package"
ditto -x -k "$stage/$package" "$stage/check"
restored="$stage/check/$name"
test -x "$restored/Contents/MacOS/Pip"
cmp LICENSE "$restored/Contents/Resources/LICENSE.txt"
cmp PRIVACY.md "$restored/Contents/Resources/PRIVACY.txt"
codesign --verify --strict --all-architectures --verbose=2 "$restored"
mv "$bundle" "release/$name"
mv "$stage/$package" "release/$package"
printf 'Verified universal development archive: %s\n' "$package"
