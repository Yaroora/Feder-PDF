from pathlib import Path
import json

def apply():
    changes=json.loads(Path('patch5111-render.json').read_text(encoding='utf-8'))
    for p in changes:
        path=Path(p['file'])
        s=path.read_text(encoding='utf-8')
        assert s.count(p['old'])==1,p['file']+': '+p['old']
        path.write_text(s.replace(p['old'],p['new'],1),encoding='utf-8',newline='\n')