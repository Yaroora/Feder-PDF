import json
from pathlib import Path

def apply():
    for p in json.loads(Path("text-safety-patch-5111.json").read_text(encoding="utf-8")):
        path = Path(p["file"])
        s = path.read_text(encoding="utf-8")
        if p.get("scope"):
            a = s.index("class " + p["scope"] + " extends")
            b = s.index("class DrawingEditor extends", a)
        else:
            a, b = 0, len(s)
        segment = s[a:b]
        assert segment.count(p["old"]) == 1, p["old"][:100]
        path.write_text(s[:a] + segment.replace(p["old"], p["new"], 1) + s[b:], encoding="utf-8", newline="\n")