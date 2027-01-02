"""TEST-only exact archive ablation. No checkout/source mutation or publishing."""
import argparse,copy,hashlib,json,zipfile
from pathlib import Path
p=argparse.ArgumentParser()
p.add_argument('source',type=Path,help='Frozen fully packed candidate site.zip')
p.add_argument('destination',type=Path,help='Separate no-lazy TEST site.zip')
p.add_argument('--manifest',type=Path,default=Path(__file__).with_name('zoom-lazy-viewport-patch.json'))
args=p.parse_args()
assert args.source.resolve()!=args.destination.resolve(),"Never overwrite the tested candidate archive"
assert not args.destination.exists(),"Use a fresh ablation destination"
manifest=json.loads(args.manifest.read_text(encoding='utf8'))
assert len(manifest)==2 and all(c['file']=='web/viewer.mjs' for c in manifest),"Expected exactly two lazy viewport anchors"
with zipfile.ZipFile(args.source) as baseline:
 original=baseline.read('web/viewer.mjs').decode('utf8')
 changed=original
 for c in reversed(manifest):
  assert changed.count(c['new'])==1 and changed.count(c['old'])==0, "Exact reverse anchor mismatch"
  changed=changed.replace(c['new'],c['old'],1)
 restored=changed
 for c in manifest:
  assert restored.count(c['old'])==1
  restored=restored.replace(c['old'],c['new'],1)
 assert restored==original, "Two-anchor round trip must match byte for byte"
 with zipfile.ZipFile(args.destination,'w') as out:
  out.comment=baseline.comment
  for info in baseline.infolist():
   data=changed.encode('utf8') if info.filename=='web/viewer.mjs' else baseline.read(info.filename)
   out.writestr(copy.copy(info),data)
 with zipfile.ZipFile(args.destination) as out:
  assert baseline.namelist()==out.namelist() and out.testzip() is None
  different=[n for n in baseline.namelist() if baseline.read(n)!=out.read(n)]
  assert different==['web/viewer.mjs'],different
  assert out.read('web/viewer.mjs')==changed.encode('utf8')
print(json.dumps({'sourceSha256':hashlib.sha256(args.source.read_bytes()).hexdigest(),'ablationSha256':hashlib.sha256(args.destination.read_bytes()).hexdigest(),'sourceViewerSha256':hashlib.sha256(original.encode()).hexdigest(),'ablationViewerSha256':hashlib.sha256(changed.encode()).hexdigest(),'reversedAnchors':2,'differentArchiveEntries':different,'roundTripExact':True,'crcValid':True},indent=2))
