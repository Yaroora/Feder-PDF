"""Measure real pack.py cold/warm execution and generated disk bytes, isolated."""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse, json, shutil, statistics, subprocess, sys, time

def stage(repo,dst):
    tracked=subprocess.check_output(['git','-C',str(repo),'ls-files','-z']).decode().split('\0')
    names={n for n in tracked if n and ('/' not in n or n.startswith('web/') or n.startswith('build/'))}
    if (repo/'site-assets.txt').exists():names.add('site-assets.txt')
    for n in names:
        src=repo/n
        if src.is_file():
            to=dst/n;to.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,to)
def run(src,label,repetition):
    with TemporaryDirectory(prefix='feder-pack-bench-') as d:
        dst=Path(d);stage(src,dst)
        times=[]
        for phase in ['cold','warm']:
            t=time.perf_counter()
            subprocess.run([sys.executable,'pack.py'],cwd=dst,check=True,stdout=subprocess.DEVNULL)
            times.append((time.perf_counter()-t)*1000)
        files=[p for base in ('web','build') for p in (dst/base).rglob('*') if p.is_file()]
        return {'version':label,'repeat':repetition,'coldMs':round(times[0],1),'warmMs':round(times[1],1),
                'generatedBytes':sum(p.stat().st_size for p in files),'mapsBytes':sum(p.stat().st_size for p in files if p.suffix=='.map'),
                'siteZipBytes':(dst/'site.zip').stat().st_size}
def main():
    p=argparse.ArgumentParser();p.add_argument('baseline',type=Path);p.add_argument('candidate',type=Path);p.add_argument('--repeats',type=int,default=5);p.add_argument('--output',type=Path)
    args=p.parse_args();assert 1<=args.repeats<=20
    results=[]
    for i in range(args.repeats):
        order=[('baseline',args.baseline),('candidate',args.candidate)]
        if i%2:order.reverse()
        for label,src in order:
            row=run(src,label,i+1);results.append(row);print(json.dumps(row),flush=True)
    groups={}
    for label in ['baseline','candidate']:
        rows=[r for r in results if r['version']==label]
        groups[label]={k:{'min':min(r[k] for r in rows),'median':statistics.median(r[k] for r in rows),'max':max(r[k] for r in rows)} for k in ('coldMs','warmMs','generatedBytes','mapsBytes','siteZipBytes')}
    report={'samples':results,'summary':groups};print(json.dumps(groups,indent=2))
    if args.output:args.output.write_text(json.dumps(report,indent=2)+'\n')
if __name__=='__main__':main()
