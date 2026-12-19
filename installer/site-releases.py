#!/usr/bin/env python3
"""The website's release list: site/releases.js and site/neocities/releases.json from the GitHub Releases data.

Usage: site-releases.py <releases.json from the GitHub API> <repository root>
A free Neocities site can't fetch data from GitHub, so it loads this small file instead
(from jsDelivr, which serves the repository's files).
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
