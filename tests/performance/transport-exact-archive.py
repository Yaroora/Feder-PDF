"""Build/verify transport-only QA archive; released baseline bytes are immutable."""
import copy,hashlib,json,sys,zipfile
from pathlib import Path
baseline,candidate=map(Path,sys.argv[1:3])
expected='c9e72db117976531ca0254a275bcb65d1565871fb5d3feec31d75a1760fe5ab6'
assert hashlib.sha256(baseline.read_bytes()).hexdigest()==expected,'exact released archive required'
patch=json.loads((Path(__file__).resolve().parents[2]/'transport-page-map-patch.json').read_text())
with zipfile.ZipFile(baseline) as z:
    module=z.read('build/pdf.mjs').decode()
    for p in patch:
        assert p['file']=='build/pdf.mjs' and module.count(p['old'])==1
        module=module.replace(p['old'],p['new'],1)
    module=module.encode()
    if len(sys.argv)>3 and sys.argv[3]=='--verify':
        with zipfile.ZipFile(candidate) as c:
            assert c.testzip() is None and c.namelist()==z.namelist()
            assert c.read('build/pdf.mjs')==module
            assert [n for n in z.namelist() if c.read(n)!=z.read(n)]==['build/pdf.mjs']
    else:
        with zipfile.ZipFile(candidate,'w') as c:
            for info in z.infolist():
                c.writestr(copy.copy(info),module if info.filename=='build/pdf.mjs' else z.read(info))
        with zipfile.ZipFile(candidate) as c:
            assert c.testzip() is None
            assert [n for n in z.namelist() if c.read(n)!=z.read(n)]==['build/pdf.mjs']
print('TRANSPORT EXACT ARCHIVE: one changed production entry build/pdf.mjs')
