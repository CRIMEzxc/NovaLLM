"""NovaLLM plugin: news headlines from the Google News feed."""
import json, sys, urllib.parse, urllib.request
import xml.etree.ElementTree as ET

args = json.load(sys.stdin)
topic = str(args.get("topic") or "").strip()
lang = str(args.get("language") or "hu").strip().lower()[:2]
country = {"hu": "HU", "en": "US", "de": "DE"}.get(lang, "US")
q = f"hl={lang}&gl={country}&ceid={country}:{lang}"
url = f"https://news.google.com/rss/search?q={urllib.parse.quote(topic)}&{q}" if topic else f"https://news.google.com/rss?{q}"
try:
    req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0 NovaLLM"})
    with urllib.request.urlopen(req, timeout=20) as r:
        root = ET.fromstring(r.read())
except Exception as e:
    print(f"Couldn't get the news: {e}")
    sys.exit(1)
items = root.findall("./channel/item")[:12]
if not items:
    print("No news found for this.")
for i in items:
    source = i.findtext("source") or ""
    print(f"- {i.findtext('title')} ({source}, {i.findtext('pubDate') or ''})\n  {i.findtext('link')}")
