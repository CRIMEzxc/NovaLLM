#!/usr/bin/env python3
"""The release text from CHANGELOG.md, with the SHA-256 codes of the files. The website reads this.

Usage: release-notes.py CHANGELOG.md 3.2.0 <folder with the installers>
"""
import hashlib, os, re, sys

changelog, version, folder = sys.argv[1:4]
text = open(changelog, encoding='utf-8').read()
m = re.search(rf'^##\s+v?{re.escape(version)}\s*$(.*?)(?=^##\s|\Z)', text, re.M | re.S)
if not m:
    sys.exit(f'CHANGELOG.md has no "## {version}" section. Add one before you release.')
print(m.group(1).strip())
print()
print('### Checksums')
for name in sorted(os.listdir(folder)):
    h = hashlib.sha256()
    with open(os.path.join(folder, name), 'rb') as f:
        for block in iter(lambda: f.read(1 << 20), b''): h.update(block)
    print(f'- SHA-256 {name}: `{h.hexdigest()}`')
