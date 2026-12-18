#!/bin/bash
# Mac .dmg a make-mac.py által készített zipből. Macen fut (hdiutil kell hozzá).
# Használat: make-dmg.sh NovaLLM-Mac.zip NovaLLM-Mac.dmg
set -euo pipefail
zip="$1"; out="$2"
root="$(mktemp -d)/NovaLLM"
mkdir -p "$root"
ditto -x -k "$zip" "$root"                # a NovaLLM.app jogai és szimbolikus linkjei megmaradnak
ln -s /Applications "$root/Applications"  # megnyitáskor csak át kell húzni az appot ide
rm -f "$out"
hdiutil create -volname "NovaLLM" -srcfolder "$root" -fs HFS+ -format UDZO -ov "$out"
ls -lh "$out"
