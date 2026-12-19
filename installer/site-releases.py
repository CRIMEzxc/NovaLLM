#!/usr/bin/env python3
"""A weboldal kiadáslistája: a GitHub Releases adataiból site/releases.js és site/neocities/releases.json.

Használat: site-releases.py <releases.json a GitHub API-ból> <repó gyökere>
A Neocities ingyenes oldala nem kérhet le adatot a GitHubtól, ezért ezt a kis fájlt tölti be helyette
(a jsDelivr-ről, ami a repó fájljait szolgálja ki).
"""
import json, pathlib, sys
src, root = sys.argv[1], pathlib.Path(sys.argv[2])
keep = []
for r in json.load(open(src, encoding='utf-8')):
    if r.get('draft') or r.get('prerelease'):
        continue
    keep.append({
        'tag_name': r.get('tag_name'), 'name': r.get('name'), 'published_at': r.get('published_at'),
        'body': r.get('body') or '', 'html_url': r.get('html_url'),
        'assets': [{'name': a['name'], 'size': a['size'], 'digest': a.get('digest')} for a in r.get('assets', [])],
    })
data = json.dumps(keep[:30], ensure_ascii=False, separators=(',', ':'))
(root / 'site').mkdir(exist_ok=True)
(root / 'site' / 'releases.js').write_text('window.NOVA_RELEASES=' + data + ';\n', 'utf-8')
(root / 'site' / 'neocities').mkdir(exist_ok=True)
(root / 'site' / 'neocities' / 'releases.json').write_text(data + '\n', 'utf-8')
print(len(keep), 'releases, latest', keep[0]['tag_name'] if keep else None)
