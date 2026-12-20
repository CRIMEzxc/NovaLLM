"""NovaLLM plugin: currency. Today's rate from the European Central Bank, via frankfurter.dev (no key needed)."""
import json, sys, urllib.request

args = json.load(sys.stdin)
try:
    amount = float(args.get("amount") or 1)
except (TypeError, ValueError):
    amount = 1.0
src = str(args.get("from") or "").strip().upper()[:3]
dst = str(args.get("to") or "").strip().upper()[:3]
if len(src) != 3 or len(dst) != 3 or not (src + dst).isalpha():
    print("Use three-letter currency codes, e.g. EUR and HUF.")
    sys.exit(1)

def get(url):
    req = urllib.request.Request(url, headers={"User-Agent": "NovaLLM", "Accept": "application/json"})
    with urllib.request.urlopen(req, timeout=20) as r:
        return json.load(r)

def find_rate(data):
    """The rate for dst in whatever shape the answer has."""
    if isinstance(data, dict):
        if isinstance(data.get("rates"), dict) and dst in data["rates"]:
            return float(data["rates"][dst]), data.get("date", "")
        for key in ("quotes", "data", "rates"):
            if isinstance(data.get(key), list):
                return find_rate(data[key])
    if isinstance(data, list):
        for row in data:
            if isinstance(row, dict) and str(row.get("quote", row.get("currency", ""))).upper() == dst:
                return float(row.get("rate", row.get("value"))), row.get("date", "")
    return None, ""

rate, date = None, ""
for url in (f"https://api.frankfurter.dev/v2/rates?base={src}&quotes={dst}",
            f"https://api.frankfurter.dev/v1/latest?base={src}&symbols={dst}"):
    try:
        rate, date = find_rate(get(url))
        if rate:
            break
    except Exception:
        continue
if not rate:
    print(f"No rate found for {src} to {dst}. Is it a currency the European Central Bank publishes?")
    sys.exit(1)
print(f"{amount:,.2f} {src} = {amount * rate:,.2f} {dst} (1 {src} = {rate:.4f} {dst}{', ' + date if date else ''}; European Central Bank)")
