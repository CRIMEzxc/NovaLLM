"""Puts the website together into a single file (with fonts and icon). Run: python build.py"""
import base64, pathlib
here = pathlib.Path(__file__).parent
b64 = lambda p: base64.b64encode((here / p).read_bytes()).decode()
fonts = ''.join(
    f"@font-face{{font-family:{fam};font-weight:{w};font-display:swap;src:url(data:font/woff2;base64,{b64(f'fonts/{f}')}) format('woff2');unicode-range:{r}}}\n"
    for fam, w, f, r in [(fam, w, f'{fam.lower()}-{part}-{w}.woff2', rng)
        for fam, ws in (('Onest', (400, 600, 700)), ('Unbounded', (600,))) for w in ws
        for part, rng in (('latin', 'U+0000-00FF,U+2000-206F,U+20AC,U+2122'), ('latin-ext', 'U+0100-02BA,U+1E00-1E9F'))])
page = (here / 'page.html').read_text('utf-8')
script = (here / 'page.js').read_text('utf-8') + '\n' + (here / 'landing.js').read_text('utf-8')
page = page.replace('%FONTS%', fonts).replace('%ICON%', 'data:image/png;base64,' + b64('icon.png')).replace('%SCRIPT%', script)
for out in (here.parent / 'website' / 'index.html', here.parent / 'NovaLLM' / 'Web' / 'index.html'):
    out.parent.mkdir(exist_ok=True)
    out.write_text(page, 'utf-8')
# The Android app gets the same page, as an app (no download section, no landing page)
app = here.parent / 'android' / 'app' / 'src' / 'main' / 'assets' / 'index.html'
app.parent.mkdir(parents=True, exist_ok=True)
app.write_text(page.replace('<head>', '<head><script>window.NOVA_APP=1</script>', 1), 'utf-8')
print(len(page) // 1024, 'KB')
