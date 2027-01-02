import json
from pathlib import Path

def apply():
 for p in json.loads(Path("modal-pdfjs-clipboard-5112.json").read_text(encoding="utf-8")):
  f=Path(p["file"]);s=f.read_text(encoding="utf-8");old=p["old"];new=p["new"]
  assert s.count(old)==1,(f,s.count(old))
  f.write_text(s.replace(old,new,1),encoding="utf-8",newline="\n")
