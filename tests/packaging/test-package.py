"""Regression test of the production pack.py entrypoint (no app/user files)."""
from pathlib import Path
from tempfile import TemporaryDirectory
import hashlib, json, shutil, subprocess, sys, zipfile

root=Path(__file__).resolve().parents[2]
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def contents(path):
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None and len(set(z.namelist()))==len(z.namelist())
        return {name:z.read(name) for name in z.namelist()}
def stage(dst):
    # Only source inputs necessary for pack.py, never ignored local web/build assets.
    files=[p for p in root.glob('*.py')]+[p for p in root.glob('*.json')]
    files += [root/x for x in ('site-assets.txt','pdf.zip','LICENSE','LICENSE-PDFJS.txt','WebView2-LICENSE.txt','WebView2-NOTICE.txt')]
    for line in (root/'site-assets.txt').read_text(encoding='utf-8').splitlines():
        if line.strip() and not line.lstrip().startswith('#'):
            files.append(root/line.split(None,1)[1])
    for f in files:
        target=dst/f.relative_to(root);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(f,target)
def pack(dst,ok=True):
    r=subprocess.run([sys.executable,'pack.py'],cwd=dst,capture_output=True,text=True,timeout=60)
    assert (r.returncode==0)==ok,(r.returncode,r.stdout,r.stderr)
def main():
    # In a Git checkout, missing newly tracked runtime assets must be noticed
    # before release; local untracked files remain intentionally excluded.
    if (root/'.git').exists():
        tracked=set(subprocess.check_output(['git','-C',str(root),'ls-files','-z','--','web','build']).decode().split('\0'))-{''}
        custom={line.split(None,1)[1] for line in (root/'site-assets.txt').read_text(encoding='utf-8').splitlines() if line.strip() and not line.lstrip().startswith('#')}
        with zipfile.ZipFile(root/'pdf.zip') as z:vendor=set(z.namelist())
        missing={n for n in tracked if n not in custom and n not in vendor and Path(n).suffix.lower() not in ('.map','.pdf')}
        assert not missing, 'Add intentional new runtime files to site-assets.txt: '+str(sorted(missing))
    with TemporaryDirectory(prefix='feder-package-test-') as d:
        dst=Path(d);stage(dst)
        pack(dst);bundle=dst/'site.zip';expected=sha(bundle)
        a=contents(bundle);committed=contents(root/'site.zip')
        assert a==committed,'Repack differs from bundled site.zip; regenerate bundle'
        assert {'LICENSE','LICENSE-Feder-MIT.txt','WebView2-LICENSE.txt','WebView2-NOTICE.txt','web/PDFLib-LICENSE.md','web/Lucide-LICENSE'}<=a.keys()
        assert not any(Path(n).suffix.lower() in ('.map','.pdf') for n in a)
        assert not any(p.suffix.lower() in ('.map','.pdf') for r in ('web','build') for p in (dst/r).rglob('*') if p.is_file())
        print('PASS package fresh checkout equals committed payload, licenses complete, no map/PDF extracted')
        pack(dst);assert sha(bundle)==expected
        print('PASS repeated warm pack byte-identical')
        (dst/'web'/'synthetic-local-only.txt').write_text('synthetic packaging exclusion test',encoding='utf-8')
        vendor=dst/'web'/'locale'/'locale.json';original=vendor.read_bytes();vendor.write_bytes(b'synthetic stale vendor')
        pack(dst);assert sha(bundle)==expected and vendor.read_bytes()==original
        assert 'web/synthetic-local-only.txt' not in contents(bundle)
        print('PASS stale vendor restored, stray local file excluded, same archive bytes')
        m=dst/'site-assets.txt';good=m.read_text(encoding='utf-8')
        for addition in ('text web/nonexistent-test-asset.txt','text web/../LICENSE','text web/fixture.pdf'):
            if addition.endswith('fixture.pdf'):(dst/'web'/'fixture.pdf').write_bytes(b'synthetic excluded fixture')
            m.write_text(good+addition+'\n',encoding='utf-8');pack(dst,False);assert sha(bundle)==expected
        m.write_text(good,encoding='utf-8')
        print('PASS missing/traversal/excluded custom asset rejected, previous archive intact')
        print('PACKAGE TOTAL 4 pass 0 fail; archive',expected)
if __name__=='__main__':main()
