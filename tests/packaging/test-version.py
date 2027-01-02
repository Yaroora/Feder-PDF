"""Fail closed if the Windows app, embedded web UI, installer guards or notes disagree."""
from pathlib import Path
import re
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
STABLE=r'[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}'
def read(name):return (ROOT/name).read_text(encoding='utf-8')
def exactly(pattern,text,label):
    values=re.findall(pattern,text,re.M)
    assert len(values)==1,f'{label}: expected exactly one version marker, got {values}'
    return values[0]
def main():
    project=ET.parse(ROOT/'Feder/Feder.csproj')
    versions=[e.text for e in project.findall('.//Version')]
    assert len(versions)==1 and isinstance(versions[0],str) and re.fullmatch(STABLE,versions[0]),f'Invalid project version: {versions}'
    v=versions[0];setup=read('Setup.cs')
    assert exactly(r'Text="Feder PDF ('+STABLE+r')";',setup,'Installer title')==v
    major,minor,patch=exactly(r'oldVersion\s*>=\s*new Version\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*0\s*\)',setup,'Installer no-downgrade guard')
    assert '.'.join((major,minor,patch))==v,'Installer no-downgrade version mismatch'
    assert exactly(r'if\(newVersion!="('+STABLE+r'\.0)"\)',setup,'Installer embedded payload guard')==v+'.0'
    registry=re.findall(r'"DisplayVersion"\s*,\s*"('+STABLE+r')"',setup)
    assert registry==[v,v],f'Install/update registry versions mismatch: {registry}'
    assert exactly(r"^const FEDER_VERSION='("+STABLE+r")'\s*$",read('web/feder.js'),'Web UI/diagnostics')==v
    title=read('RELEASE-NOTES.md').splitlines()[0]
    assert title==f'## Feder PDF {v}',f'Release notes header mismatch: {title}'
    print(f'VERSION PASS: app/UI/installer guards/registry/notes agree on {v}; expected Feder_PDF_Setup_{v}.exe')
if __name__=='__main__':main()
