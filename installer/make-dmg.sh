#!/bin/bash
# Mac .dmg from the zip made by make-mac.py. Runs on a Mac (needs hdiutil).
# Usage: make-dmg.sh NovaLLM-Mac.zip NovaLLM-Mac.dmg
set -euo pipefail
zip="$1"; out="$2"
root="$(mktemp -d)/NovaLLM"
mkdir -p "$root"
ditto -x -k "$zip" "$root"                # NovaLLM.app keeps its permissions and symbolic links
ln -s /Applications "$root/Applications"  # when opened, you only need to drag the app here
rm -f "$out"
hdiutil create -volname "NovaLLM" -srcfolder "$root" -fs HFS+ -format UDZO -ov "$out"
ls -lh "$out"
