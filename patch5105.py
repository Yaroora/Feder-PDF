import json
from pathlib import Path

def apply():
    for p in json.loads(Path('text-layout-patch-5105.json').read_text(encoding='utf-8-sig')):
        f=Path(p['file'])
        s=f.read_text(encoding='utf-8')
        scope=p.get('scope')
        if scope:
            start=s.index('class '+scope+' extends')
            end=s.index('class '+('DrawingEditor' if scope=='FreeTextEditor' else 'LineAnnotation')+' extends',start)
        else:
            start,end=0,len(s)
        t=s[start:end]
        if t.count(p['old'])!=1: raise ValueError('Text layout patch anchor: '+p['old'][:70])
        f.write_text(s[:start]+t.replace(p['old'],p['new'])+s[end:],encoding='utf-8',newline='\n')
