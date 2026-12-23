#!/bin/bash
# Starts NovaLLM: the program runs in the background (so your phone can stay connected), and its window opens.
# If it is already running, it just opens the window (or brings it to the front).
# If that fails, it says what is wrong, and the details go into the log.
here="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
logdir="${XDG_STATE_HOME:-$HOME/.local/state}/novallm"; mkdir -p "$logdir"; log="$logdir/NovaLLM.log"
[ -f "$log" ] && [ "$(wc -c <"$log")" -gt 1000000 ] && mv -f "$log" "$log.old"
fail() {
  echo "NovaLLM could not start: $1" >&2
  command -v notify-send >/dev/null && notify-send "NovaLLM could not start" "$1" 2>/dev/null
  command -v zenity >/dev/null && [ -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ] && zenity --error --title "NovaLLM" --text "$1" 2>/dev/null
  exit 1
}
[ -x "$here/NovaLLM" ] || fail "Part of the app is missing. Install it again."
# Without the ICU library .NET can still run, only with simpler text handling
if ! ls /usr/lib*/libicuuc.so* /usr/lib/*/libicuuc.so* >/dev/null 2>&1; then export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1; fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1
echo "=== $(date '+%Y-%m-%d %H:%M:%S') starting NovaLLM $(cat "$here/VERSION" 2>/dev/null) ($(uname -m), $(. /etc/os-release 2>/dev/null; echo "${PRETTY_NAME:-Linux}"))" >>"$log"
from=$(wc -c <"$log")
# Its address and key: written by NovaLLM when it starts (only you can read the file)
saved="${XDG_CONFIG_HOME:-$HOME/.config}/NOVA/local.json"

# The window opens at once with a loading screen, and shows NovaLLM when it is ready (or says what went wrong)
win=; ready="${XDG_RUNTIME_DIR:-/tmp}/novallm-ready-$$"
rm -f "$ready"
if [ -z "${NOVALLM_NO_WINDOW:-}" ] && [ -x "$here/novallm-window" ]; then
  [ -e /proc/driver/nvidia/version ] && export WEBKIT_DISABLE_DMABUF_RENDERER=1 # otherwise the window can stay blank on NVIDIA
  "$here/novallm-window" "$saved" "$here/novallm.png" --wait "$ready" 2>>"$log" &
  win=$!
fi
fail() {
  [ -n "$win" ] && kill -0 "$win" 2>/dev/null && { printf 'FAIL: %s' "$1" >"$ready"; wait "$win"; exit 1; }
  echo "NovaLLM could not start: $1" >&2
  command -v notify-send >/dev/null && notify-send "NovaLLM could not start" "$1" 2>/dev/null
  command -v zenity >/dev/null && [ -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ] && zenity --error --title "NovaLLM" --text "$1" 2>/dev/null
  exit 1
}

setsid nohup "$here/NovaLLM" --no-browser "$@" >>"$log" 2>&1 </dev/null &
pid=$!
started=
for i in $(seq 1 60); do
  sleep 0.5
  if tail -c +$((from + 1)) "$log" | grep -q '^NovaLLM: \(ready\|opened\)'; then started=1; break; fi
  if ! kill -0 "$pid" 2>/dev/null; then
    tail -c +$((from + 1)) "$log" | grep -q '^NovaLLM: \(ready\|opened\)' && { started=1; break; }
    fail "It stopped right after starting. $(tail -c +$((from + 1)) "$log" | grep -v '^\s*at \|libEGL\|DRI3' | tail -n 3 | tr '\n' ' ' | cut -c1-300) (log: $log)"
  fi
done
[ -n "$started" ] || fail "It didn't start in 30 seconds. (log: $log)"
tail -c +$((from + 1)) "$log" | grep '^NovaLLM: \(ready\|opened\)' | head -n 1

[ -n "${NOVALLM_NO_WINDOW:-}" ] && exit 0

# Ready: the window shows NovaLLM now
printf ok >"$ready"
rc=127
[ -n "$win" ] && { wait "$win"; rc=$?; }
rm -f "$ready"
case $rc in 2|3|126|127) ;; *) exit 0 ;; esac # closed normally (anything else: it couldn't start)
echo "NovaLLM: the window didn't open (exit code $rc), trying another way" >>"$log"

# Without the window library (libwebkit2gtk-4.1): an app window of Chrome, Chromium, Edge or Brave, else the browser
url="$(sed -n 's/.*"port":\([0-9]*\).*"token":"\([0-9a-f]*\)".*/http:\/\/127.0.0.1:\1\/#t=\2/p' "$saved")"
[ -n "$url" ] || fail "Couldn't read $saved"
for b in google-chrome google-chrome-stable chromium chromium-browser microsoft-edge brave-browser vivaldi; do
  if command -v "$b" >/dev/null; then
    setsid "$b" --app="$url" --class=novallm --user-data-dir="$logdir/window" >/dev/null 2>&1 </dev/null &
    exit 0
  fi
done
command -v notify-send >/dev/null && notify-send "NovaLLM" "For its own window, install libwebkit2gtk-4.1 (for example: sudo apt install libwebkit2gtk-4.1-0). Opening it in your browser now." 2>/dev/null
xdg-open "$url" >/dev/null 2>&1 || fail "No window and no browser could open. Install libwebkit2gtk-4.1 (for example: sudo apt install libwebkit2gtk-4.1-0)."
