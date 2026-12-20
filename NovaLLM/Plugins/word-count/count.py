# NovaLLM sends the values given by the model to standard input as JSON.
import json, sys
args = json.load(sys.stdin)
text = args.get("text", "")
print(f"{len(text.split())} words, {len(text)} characters, {len(text.splitlines()) or 1} lines")
