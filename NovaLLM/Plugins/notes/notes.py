"""NovaLLM plugin: notes in one Markdown file on this computer."""
import datetime, json, os, sys

args = json.load(sys.stdin)
mode = sys.argv[1] if len(sys.argv) > 1 else ""
home = os.path.expanduser("~")
docs = os.path.join(home, "Documents") if os.path.isdir(os.path.join(home, "Documents")) else home
path = os.path.expanduser(os.environ.get("NOTES_FILE", "").strip()) or os.path.join(docs, "NovaLLM notes.md")

def notes():
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8") as f:
        return [n.strip() for n in f.read().split("\n- ") if n.strip()]

if mode == "add":
    text = " ".join(str(args.get("text") or "").split())
    if not text:
        print("The note is empty.")
        sys.exit(1)
    new = not os.path.exists(path)
    with open(path, "a", encoding="utf-8") as f:
        if new:
            f.write("# NovaLLM notes\n")
        f.write(f"\n- {datetime.datetime.now():%Y-%m-%d %H:%M}  {text}")
    print(f"Saved in {path}")
elif mode == "find":
    words = str(args.get("query") or "").lower().split()
    found = [n.lstrip("- #").strip() for n in notes() if not n.startswith("#") and all(w in n.lower() for w in words)]
    if not found:
        print("No notes found." if words else "There are no notes yet.")
    for n in found[-30:]:
        print("- " + n)
else:
    print("Unknown mode.")
    sys.exit(1)
