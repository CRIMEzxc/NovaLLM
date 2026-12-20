#!/bin/bash
# Starts NovaLLM in the background (if it is already running, it just opens its page in the browser).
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
setsid nohup "$here/NovaLLM" "$@" >>"$log" 2>&1 </dev/null &
pid=$!
for i in $(seq 1 60); do
  sleep 0.5
  tail -c +$((from + 1)) "$log" | grep -q '^NovaLLM: \(ready\|opened\)' && { tail -c +$((from + 1)) "$log" | grep '^NovaLLM: '; exit 0; }
  if ! kill -0 "$pid" 2>/dev/null; then
    tail -c +$((from + 1)) "$log" | grep -q '^NovaLLM: \(ready\|opened\)' && exit 0
    fail "It stopped right after starting. $(tail -c +$((from + 1)) "$log" | grep -v '^\s*at ' | tail -n 3 | tr '\n' ' ' | cut -c1-300) (log: $log)"
  fi
done
