#!/bin/bash
# Installs or updates NovaLLM on a Mac with one command:
#   curl -fsSL https://raw.githubusercontent.com/CRIMEzxc/NovaLLM/main/installer/install-mac.sh | bash
# It downloads the newest version from GitHub Releases, puts it in Applications (replacing an older NovaLLM)
# and starts it. Your chats and settings are kept: they are not inside the app.
set -euo pipefail
URL="https://github.com/CRIMEzxc/NovaLLM/releases/latest/download/NovaLLM-Mac.zip"

echo "NovaLLM: downloading the newest version..."
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
curl -fL --progress-bar "$URL" -o "$tmp/NovaLLM-Mac.zip"
ditto -x -k "$tmp/NovaLLM-Mac.zip" "$tmp/x"
if [ ! -x "$tmp/x/NovaLLM.app/Contents/MacOS/NovaLLM" ]; then
  echo "The download looks broken. Please try again."
  exit 1
fi

# An older NovaLLM that is still running would keep its files busy: stop it first (only NovaLLM's own program).
pkill -f "NovaLLM.app/Contents/MacOS/NovaLLM" 2>/dev/null || true
pkill -f "/Contents/Resources/app/NovaLLM.dll" 2>/dev/null || true
sleep 1

dest="/Applications"
[ -w "$dest" ] || { dest="$HOME/Applications"; mkdir -p "$dest"; }
rm -rf "$dest/NovaLLM.app"
ditto "$tmp/x/NovaLLM.app" "$dest/NovaLLM.app"
version="$(/usr/bin/defaults read "$dest/NovaLLM.app/Contents/Info" CFBundleShortVersionString 2>/dev/null || echo "")"
echo "NovaLLM $version is installed: $dest/NovaLLM.app"
for old in "$dest"/NovaLLM\ [0-9]*.app; do
  [ -e "$old" ] && echo "Note: an older copy is still there: $old (you can delete it)."
done

open "$dest/NovaLLM.app"
echo "It is starting: NovaLLM opens in its own window in a few seconds. Next time, open it from Applications (or Launchpad)."
