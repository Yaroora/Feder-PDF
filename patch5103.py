import json
from pathlib import Path

def apply():
    # Source web/feder.js already includes these changes. Regenerated vendor assets need them applied.
    for p in json.loads(Path('marker-lifecycle-patch-v1.json').read_text(encoding='utf-8-sig')):
        if p['file'] == 'web/feder.js':
            continue
        f=Path(p['file'])
        s=f.read_text(encoding='utf-8')
        if s.count(p['old']) != 1:
            raise ValueError('Missing marker lifecycle patch anchor')
        f.write_text(s.replace(p['old'],p['new']),encoding='utf-8',newline='\n')
    for p in json.loads(Path('text-overflow-patch.json').read_text(encoding='utf-8-sig'))['entries']:
        f=Path(p['file'])
        s=f.read_text(encoding='utf-8')
        if s.count(p['old']) != 1:
            raise ValueError('Missing text overflow patch anchor')
        f.write_text(s.replace(p['old'],p['new']),encoding='utf-8',newline='\n')

    for p in json.loads(Path('signature-dialog-patch-v2.json').read_text(encoding='utf-8-sig')):
        f=Path(p['file'])
        s=f.read_text(encoding='utf-8')
        if s.count(p['old']) != 1:
            raise ValueError('Missing signature dialog patch anchor')
        f.write_text(s.replace(p['old'],p['new']),encoding='utf-8',newline='\n')

    p=json.loads(Path('zoom-visibility-patch.json').read_text(encoding='utf-8-sig'))
    f=Path(p['file'])
    s=f.read_text(encoding='utf-8')
    if s.count(p['old']) != 1:
        raise ValueError('Missing zoom visibility patch anchor')
    f.write_text(s.replace(p['old'],p['new']),encoding='utf-8',newline='\n')

    for p in json.loads(Path('structure-viewer-patch-v3.json').read_text(encoding='utf-8-sig')):
        f=Path(p['file'])
        s=f.read_text(encoding='utf-8')
        if s.count(p['old']) != 1:
            raise ValueError('Missing structure viewer patch anchor')
        f.write_text(s.replace(p['old'],p['new']),encoding='utf-8',newline='\n')
