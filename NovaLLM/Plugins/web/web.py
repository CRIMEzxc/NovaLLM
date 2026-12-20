"""NovaLLM plugin: web search (DuckDuckGo) and reading web pages."""
import html, json, re, sys, urllib.parse, urllib.request
from html.parser import HTMLParser

args = json.load(sys.stdin)
mode = sys.argv[1] if len(sys.argv) > 1 else ""
UA = {"User-Agent": "Mozilla/5.0 (NovaLLM web plugin)", "Accept-Language": "hu,en;q=0.8"}

def fetch(url, data=None):
    req = urllib.request.Request(url, data=data, headers=UA)
    with urllib.request.urlopen(req, timeout=20) as r:
        raw = r.read(3_000_000)
        charset = r.headers.get_content_charset() or "utf-8"
        return raw.decode(charset, "replace"), r.headers.get_content_type()

class Text(HTMLParser):
    SKIP = {"script", "style", "noscript", "svg", "nav", "footer", "header", "form"}
    BLOCK = {"p", "div", "br", "li", "h1", "h2", "h3", "h4", "tr", "section", "article"}
    def __init__(self):
        super().__init__()
        self.out, self.skip, self.title, self.in_title = [], 0, "", False
    def handle_starttag(self, tag, attrs):
        if tag in self.SKIP: self.skip += 1
        if tag == "title": self.in_title = True
        if tag in self.BLOCK: self.out.append("\n")
    def handle_endtag(self, tag):
        if tag in self.SKIP and self.skip: self.skip -= 1
        if tag == "title": self.in_title = False
    def handle_data(self, data):
        if self.in_title: self.title += data
        elif not self.skip: self.out.append(data)

try:
    if mode == "search":
        q = str(args.get("query") or "").strip()
        page, _ = fetch("https://html.duckduckgo.com/html/", urllib.parse.urlencode({"q": q}).encode())
        results = re.findall(r'class="result__a"[^>]*href="([^"]+)"[^>]*>(.*?)</a>.*?class="result__snippet"[^>]*>(.*?)</a>', page, re.S)
        if not results:
            print("No results (or the search engine didn't answer). Try other words.")
        for href, title, snippet in results[:8]:
            href = html.unescape(href)
            target = urllib.parse.parse_qs(urllib.parse.urlparse(href).query).get("uddg", [href])[0]
            clean = lambda s: html.unescape(re.sub(r"<[^>]+>", "", s)).strip()
            print(f"- {clean(title)}\n  {target}\n  {clean(snippet)}")
    elif mode == "read":
        url = str(args.get("url") or "").strip()
        if not re.match(r"^https?://", url):
            print("Give a full address, starting with https://")
            sys.exit(1)
        page, kind = fetch(url)
        if "html" not in kind:
            print(page[:8000])
            sys.exit(0)
        p = Text()
        p.feed(page)
        text = re.sub(r"\n\s*\n+", "\n\n", re.sub(r"[ \t\r\f\v]+", " ", "".join(p.out))).strip()
        print(f"{p.title.strip()}\n{url}\n\n{text[:9000]}{chr(10) + '[... cut]' if len(text) > 9000 else ''}")
    else:
        print("Unknown mode.")
        sys.exit(1)
except Exception as e:
    print(f"Couldn't open it: {e}")
    sys.exit(1)
