"""NovaLLM plugin: runs the model's Python code in a separate process, in an empty temporary folder."""
import json, subprocess, sys, tempfile

code = str(json.load(sys.stdin).get("code") or "")
if not code.strip():
    print("There is no code.")
    sys.exit(1)
with tempfile.TemporaryDirectory() as work:
    try:
        r = subprocess.run([sys.executable, "-I", "-c", code], cwd=work, capture_output=True, text=True, timeout=60, stdin=subprocess.DEVNULL)
    except subprocess.TimeoutExpired:
        print("It ran longer than 60 seconds, so it was stopped.")
        sys.exit(1)
out = (r.stdout or "").strip()
err = (r.stderr or "").strip()
if r.returncode != 0:
    print(f"Error (exit code {r.returncode}):\n{err[-4000:]}\n{out[-2000:]}".strip())
else:
    print((out or "(it printed nothing)")[:12000])
