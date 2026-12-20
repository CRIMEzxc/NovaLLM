"""NovaLLM plugin: open a link in the browser, or copy text to the clipboard, on this computer."""
import json, platform, re, subprocess, sys, webbrowser

args = json.load(sys.stdin)
mode = sys.argv[1] if len(sys.argv) > 1 else ""
if mode == "open":
    url = str(args.get("url") or "").strip()
    if not re.match(r"^https?://", url):
        print("Only web addresses starting with https:// can be opened.")
        sys.exit(1)
    webbrowser.open(url)
    print(f"Opened on the computer: {url}")
elif mode == "copy":
    text = str(args.get("text") or "")
    system = platform.system()
    if system == "Windows":
        subprocess.run(["powershell", "-NoProfile", "-Command", "[Console]::InputEncoding=[Text.Encoding]::UTF8; Set-Clipboard -Value ([Console]::In.ReadToEnd())"], input=text, text=True, encoding="utf-8", check=True)
    elif system == "Darwin":
        subprocess.run(["pbcopy"], input=text, text=True, encoding="utf-8", check=True)
    else:
        subprocess.run(["xclip", "-selection", "clipboard"], input=text, text=True, encoding="utf-8", check=True)
    print(f"Copied to the computer's clipboard ({len(text)} characters).")
else:
    print("Unknown mode.")
    sys.exit(1)
