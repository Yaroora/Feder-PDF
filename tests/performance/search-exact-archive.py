"""Create/verify search-only candidate from exact transport-corrected runtime."""
import copy,json,sys,zipfile
from pathlib import Path
baseline,candidate=map(Path,sys.argv[1:3])
patch=json.loads((Path(__file__).resolve().parents[2]/'search-3-priority-patch.json').read_text())
with zipfile.ZipFile(baseline) as z:
    module=z.read('web/viewer.mjs').decode()
    for p in patch:
        assert p['file']=='web/viewer.mjs' and module.count(p['old'])==1
        module=module.replace(p['old'],p['new'],1)
    module=module.encode()
    if len(sys.argv)>3 and sys.argv[3]=='--verify':
        with zipfile.ZipFile(candidate) as c:
            assert c.testzip() is None and c.namelist()==z.namelist()
            assert c.read('web/viewer.mjs')==module
            assert [n for n in z.namelist() if c.read(n)!=z.read(n)]==['web/viewer.mjs']
    else:
        with zipfile.ZipFile(candidate,'w') as c:
            for info in z.infolist():
                c.writestr(copy.copy(info),module if info.filename=='web/viewer.mjs' else z.read(info))
        with zipfile.ZipFile(candidate) as c:
            assert c.testzip() is None
            assert [n for n in z.namelist() if c.read(n)!=z.read(n)]==['web/viewer.mjs']
print('SEARCH EXACT ARCHIVE: matched transport baseline, one changed production entry web/viewer.mjs')
