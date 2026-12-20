"""NovaLLM plugin: look through one folder (read only). Nothing outside that folder can be seen."""
import json, os, sys

args = json.load(sys.stdin)
mode = sys.argv[1] if len(sys.argv) > 1 else ""
home = os.path.expanduser("~")
default = os.path.join(home, "Documents") if os.path.isdir(os.path.join(home, "Documents")) else home
root = os.path.realpath(os.path.expanduser(os.environ.get("FILES_FOLDER", "").strip() or default))

def inside(rel):
    p = os.path.realpath(os.path.join(root, str(rel or "").strip().lstrip("/\\")))
    if os.path.commonpath([p, root]) != root:
        print("That is outside the folder NovaLLM may read.")
        sys.exit(1)
    return p

def size(n):
    for unit in ("B", "KB", "MB", "GB"):
        if n < 1024:
            return f"{n:.0f} {unit}"
        n /= 1024
    return f"{n:.1f} TB"

if mode == "list":
    p = inside(args.get("path"))
    if not os.path.isdir(p):
        print("There is no such folder.")
        sys.exit(1)
    names = sorted(os.listdir(p), key=str.lower)
    print(f"{os.path.relpath(p, root) if p != root else '(top)'}: {len(names)} items")
    for n in names[:200]:
        if n.startswith("."):
            continue
        full = os.path.join(p, n)
        print(f"  {n}/" if os.path.isdir(full) else f"  {n}  ({size(os.path.getsize(full))})")
elif mode == "find":
    part = str(args.get("name") or "").lower().strip()
    hits = []
    for dirpath, dirs, files in os.walk(root):
        dirs[:] = [d for d in dirs if not d.startswith(".")]
        hits += [os.path.relpath(os.path.join(dirpath, f), root) for f in files if part in f.lower()]
        if len(hits) >= 100:
            break
    print("\n".join(hits[:100]) if hits else "No files found.")
elif mode == "read":
    p = inside(args.get("path"))
    if not os.path.isfile(p):
        print("There is no such file.")
        sys.exit(1)
    with open(p, "rb") as f:
        raw = f.read(400_000)
    if b"\0" in raw[:4000]:
        print("This is not a text file, so it can't be read here.")
        sys.exit(1)
    text = raw.decode("utf-8", "replace")
    print(text[:12000] + ("\n[... cut]" if len(text) > 12000 else ""))
else:
    print("Unknown mode.")
    sys.exit(1)
