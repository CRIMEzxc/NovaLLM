#!/bin/bash
# Makes the Linux package: NovaLLM-Linux-<arch>.tar.gz with the program (self-contained, no .NET needed),
# its window (needs libwebkit2gtk-4.1-dev to build), a launcher and the icon. Run it on the same kind of
# processor (x64 or arm64) as the package. Usage: make-linux.sh <x64|arm64> <version>
set -euo pipefail
arch="$1"; version="$2"
root="$(cd "$(dirname "$0")/.." && pwd)"
out="$root/out/linux-$arch/novallm"
rm -rf "$out"; mkdir -p "$out"
dotnet publish "$root/NovaLLM.Mac/NovaLLM.Mac.csproj" -c Release -r "linux-$arch" --self-contained true -p:UseAppHost=true \
  -p:Version="$version" -p:DebugType=none -o "$out"
gcc -O2 -Wall "$root/installer/linux-window/novallm-window.c" -o "$out/novallm-window" $(pkg-config --cflags --libs webkit2gtk-4.1)
strip "$out/novallm-window"
cp "$root/icon.png" "$out/novallm.png"
cp "$root/installer/linux-launcher.sh" "$out/novallm"
chmod +x "$out/novallm" "$out/NovaLLM" "$out/novallm-window"
echo "$version" > "$out/VERSION"
tar -C "$root/out/linux-$arch" -czf "$root/NovaLLM-Linux-$arch.tar.gz" novallm
ls -la "$root/NovaLLM-Linux-$arch.tar.gz"
