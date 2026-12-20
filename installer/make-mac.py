#!/usr/bin/env python3
"""Builds the Mac app (NovaLLM.app, zip) on Linux or a Mac.

Usage: make-mac.py <publish folder of the Mac project> <.NET folder arm64> <.NET folder x64> <licence.txt> <output.zip> <version> [window program]
The runtime for both processors (Apple Silicon, Intel) is included, so .NET doesn't need to be installed.
The window program (built from installer/mac-window on a Mac) is the app's main program: it starts NovaLLM with
Contents/Resources/start.sh and shows it in its own window. Without it, the app opens NovaLLM in the browser.
"""
import os, plistlib, shutil, subprocess, sys, tempfile
from PIL import Image

publish, arm, intel, licence, out, version = [os.path.abspath(a) for a in sys.argv[1:6]] + [sys.argv[6]]
window = os.path.abspath(sys.argv[7]) if len(sys.argv) > 7 else None
icon = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'icon.png')
LAUNCH = r'''#!/bin/bash
# Starts NovaLLM in the background (if it is already running, it says so). The window program runs it with
# --no-browser; run by itself, it opens NovaLLM's page in the browser.
# If that fails, a window says what is wrong, and the details go into the log.
app="$(cd "$(dirname "$0")/../.." && pwd)"; here="$app/Contents/Resources"
cpu=x64; [ "$(/usr/sbin/sysctl -n hw.optional.arm64 2>/dev/null)" = 1 ] && cpu=arm64
log="$HOME/Library/Logs/NovaLLM.log"; mkdir -p "$HOME/Library/Logs"
[ -f "$log" ] && [ "$(wc -c <"$log" 2>/dev/null || echo 0)" -gt 1000000 ] && mv -f "$log" "$log.old"
fail() {
  /usr/bin/osascript -e 'on run a' -e 'display alert (item 1 of a) message (item 2 of a) as critical' -e 'end run' \
    "NovaLLM could not start" "$1

Details are in ~/Library/Logs/NovaLLM.log" >/dev/null 2>&1
  exit 1
}
case "$app" in /Volumes/*) fail "You opened NovaLLM straight from the disk image. Drag it into the Applications folder first, then open it from there.";; esac
export DOTNET_ROOT="$here/runtime-$cpu" DOTNET_CLI_TELEMETRY_OPTOUT=1
[ -x "$DOTNET_ROOT/dotnet" ] && [ -f "$here/app/NovaLLM.dll" ] || fail "Part of the app is missing. Download NovaLLM again from the website."
echo "=== $(date '+%Y-%m-%d %H:%M:%S') starting NovaLLM __VERSION__ ($cpu, macOS $(/usr/bin/sw_vers -productVersion 2>/dev/null)) from $app" >>"$log"
from=$(wc -c <"$log")
set -m # its own process group, so it keeps running after the launcher exits
(cd "$HOME" && umask 077 && exec nohup "$DOTNET_ROOT/dotnet" "$here/app/NovaLLM.dll" "$@" >>"$log" 2>&1 </dev/null) &
pid=$!
disown
# Wait until it reports that it started (or that it opened the one already running)
for i in $(seq 1 60); do
  sleep 0.5
  tail -c +$((from + 1)) "$log" 2>/dev/null | grep -q '^NovaLLM: \(ready\|opened\)' && exit 0
  if ! kill -0 "$pid" 2>/dev/null; then
    tail -c +$((from + 1)) "$log" 2>/dev/null | grep -q '^NovaLLM: \(ready\|opened\)' && exit 0
    why=$(tail -c +$((from + 1)) "$log" 2>/dev/null | grep -v '^\s*at ' | grep -v '^\s*$' | tail -n 4 | cut -c1-300)
    fail "It stopped right after starting.${why:+

$why}"
  fi
done
exit 0
'''
with tempfile.TemporaryDirectory() as t:
    c = os.path.join(t, 'NovaLLM.app', 'Contents'); r = os.path.join(c, 'Resources')
    os.makedirs(os.path.join(c, 'MacOS')); os.makedirs(r)
    shutil.copytree(publish, os.path.join(r, 'app'), ignore=shutil.ignore_patterns('*.pdb'))
    for name, path in (('runtime-arm64', arm), ('runtime-x64', intel)):
        os.makedirs(os.path.join(r, name))
        for part in ('host', 'shared'): shutil.copytree(os.path.join(path, part), os.path.join(r, name, part))
        shutil.copy2(os.path.join(path, 'dotnet'), os.path.join(r, name, 'dotnet')); os.chmod(os.path.join(r, name, 'dotnet'), 0o755)
        shutil.copy(licence, os.path.join(r, name, 'LICENSE.txt'))
    Image.open(icon).convert('RGBA').resize((1024, 1024), Image.LANCZOS).save(os.path.join(r, 'NovaLLM.icns'))
    start = os.path.join(r, 'start.sh'); open(start, 'w').write(LAUNCH.replace('__VERSION__', version)); os.chmod(start, 0o755)
    exe = os.path.join(c, 'MacOS', 'NovaLLM')
    shutil.copy2(window or start, exe); os.chmod(exe, 0o755)
    plistlib.dump({
        'CFBundleName': 'NovaLLM', 'CFBundleDisplayName': 'NovaLLM', 'CFBundleIdentifier': 'app.novallm.desktop',
        'CFBundleExecutable': 'NovaLLM', 'CFBundleIconFile': 'NovaLLM', 'CFBundlePackageType': 'APPL', 'CFBundleInfoDictionaryVersion': '6.0',
        'CFBundleShortVersionString': version, 'CFBundleVersion': version, 'LSMinimumSystemVersion': '14.0',
        'LSArchitecturePriority': ['arm64', 'x86_64'], 'LSUIElement': window is None,
        'NSPrincipalClass': 'NSApplication', 'NSHighResolutionCapable': True,
        'NSAppTransportSecurity': {'NSAllowsLocalNetworking': True},
        'NSHumanReadableCopyright': '© 2026 NOVALabs',
        'NSLocalNetworkUsageDescription': 'Lets your phone or another computer on the same Wi-Fi connect to NovaLLM with a code.',
    }, open(os.path.join(c, 'Info.plist'), 'wb'))
    if os.path.exists(out): os.remove(out)
    subprocess.run(['zip', '-qry9', out, 'NovaLLM.app'], cwd=t, check=True)
print(out, os.path.getsize(out) // 1_000_000, 'MB')
