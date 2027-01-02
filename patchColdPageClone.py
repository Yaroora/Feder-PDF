from pathlib import Path
import json
def apply():
    for c in json.loads(Path('cold-page-clone-patch.json').read_text(encoding='utf8')):
        p=Path(c['file']);s=p.read_text(encoding='utf8')
        if s.count(c['old'])!=1:raise RuntimeError('Cold page clone anchor missing or ambiguous')
        p.write_text(s.replace(c['old'],c['new'],1),encoding='utf8',newline='\n')
