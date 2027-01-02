from pathlib import Path
import json
def apply():
    for c in json.loads(Path('stamp-bitmap-ownership-5112.json').read_text(encoding='utf8')):
        p=Path(c['file'])
        s=p.read_text(encoding='utf8')
        if s.count(c['old']) != 1:
            raise RuntimeError('Stamp bitmap ownership anchor missing or ambiguous: '+c['old'][:80])
        p.write_text(s.replace(c['old'],c['new'],1),encoding='utf8',newline='\n')
