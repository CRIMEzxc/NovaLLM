#!/bin/bash
# Installs or updates NovaLLM on Linux with one command (no root needed):
#   curl -fsSL https://raw.githubusercontent.com/CRIMEzxc/NovaLLM/main/installer/install-linux.sh | bash
# It goes into ~/.local/share/novallm, with a "novallm" command and a menu entry. Your chats and settings are kept.
set -euo pipefail
case "$(uname -m)" in
  x86_64|amd64) arch=x64 ;;
  aarch64|arm64) arch=arm64 ;;
  *) echo "Sorry, NovaLLM runs on 64-bit Intel/AMD or ARM Linux only (this is $(uname -m))."; exit 1 ;;
esac
url="https://github.com/CRIMEzxc/NovaLLM/releases/latest/download/NovaLLM-Linux-$arch.tar.gz"
app="${XDG_DATA_HOME:-$HOME/.local/share}/novallm"
bin="$HOME/.local/bin"

echo "NovaLLM: downloading the newest version for Linux ($arch)..."
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
curl -fL --progress-bar "$url" -o "$tmp/novallm.tar.gz"
tar -xzf "$tmp/novallm.tar.gz" -C "$tmp"
[ -x "$tmp/novallm/NovaLLM" ] || { echo "The download looks broken. Please try again."; exit 1; }

# a NovaLLM that is still running would keep its files busy: stop it first (only NovaLLM's own program)
pkill -f "$app/novallm-window" 2>/dev/null || true
pkill -f "$app/NovaLLM" 2>/dev/null || true
sleep 1
rm -rf "$app"; mkdir -p "$(dirname "$app")"; mv "$tmp/novallm" "$app"
mkdir -p "$bin"; ln -sf "$app/novallm" "$bin/novallm"

apps="${XDG_DATA_HOME:-$HOME/.local/share}/applications"; mkdir -p "$apps"
cat > "$apps/novallm.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=NovaLLM
Comment=Local AI chat on your own computer
Exec=$app/novallm
Icon=$app/novallm.png
Terminal=false
StartupWMClass=novallm
Categories=Utility;Network;Chat;
DESKTOP
command -v update-desktop-database >/dev/null && update-desktop-database "$apps" 2>/dev/null || true

echo "NovaLLM $(cat "$app/VERSION") is installed: $app"
case ":$PATH:" in *":$bin:"*) ;; *) echo "Tip: add $bin to your PATH to start it with the novallm command.";; esac
# Its own window needs the WebKitGTK library, which most desktops already have
if ldd "$app/novallm-window" 2>/dev/null | grep -q "not found"; then
  echo "Note: for NovaLLM's own window, install WebKitGTK (until then it opens in a Chrome app window or your browser):"
  if command -v apt-get >/dev/null; then echo "  sudo apt install libwebkit2gtk-4.1-0"
  elif command -v dnf >/dev/null; then echo "  sudo dnf install webkit2gtk4.1"
  elif command -v pacman >/dev/null; then echo "  sudo pacman -S webkit2gtk-4.1"
  elif command -v zypper >/dev/null; then echo "  sudo zypper install libwebkit2gtk-4_1-0"
  else echo "  the webkit2gtk-4.1 package of your Linux"; fi
fi
setsid "$app/novallm" >/dev/null 2>&1 </dev/null &
echo "It is starting: NovaLLM opens in its own window in a few seconds."
echo "Next time, start it from your app menu (NovaLLM) or with: novallm"
