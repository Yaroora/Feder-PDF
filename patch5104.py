import json
from pathlib import Path
def apply():
    f=Path('build/pdf.worker.mjs')
    s=f.read_text(encoding='utf-8')
    a=s.index('class InkAnnotation extends MarkupAnnotation {')
    b=s.index('class HighlightAnnotation extends MarkupAnnotation {',a)
    t=s[a:b]
    for p in json.loads(Path('ink-dot-patch.json').read_text(encoding='utf-8-sig')):
        if t.count(p['old']) != 1: raise ValueError('Missing ink dot patch anchor')
        t=t.replace(p['old'],p['new'])
    f.write_text(s[:a]+t+s[b:],encoding='utf-8',newline='\n')
