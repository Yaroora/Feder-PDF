import json
from pathlib import Path

def apply():
    f = Path('build/pdf.worker.mjs')
    s = f.read_text(encoding='utf-8')
    for p in json.loads(Path('unicode-worker-patch-v3.json').read_text(encoding='utf-8-sig')):
        if s.count(p['old']) != 1:
            raise ValueError('Unexpected Unicode worker patch anchor')
        s = s.replace(p['old'],p['new'])
    f.write_text(s, encoding='utf-8', newline='\n')