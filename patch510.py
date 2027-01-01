import json
from pathlib import Path
def apply():
    for p in json.loads(Path("patch510.json").read_text(encoding="utf-8-sig")):
        f=Path(p["file"])
        s=f.read_text(encoding="utf-8")
        if p["old"] not in s: raise ValueError("Feder patch missing: "+str(f)+" "+p["old"][:80])
        f.write_text(s.replace(p["old"],p["new"]),encoding="utf-8",newline="\n")
