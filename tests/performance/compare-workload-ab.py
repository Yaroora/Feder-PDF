"""Honest paired large-PDF workload report. Process snapshots are not peak RSS."""
from pathlib import Path
import json, statistics, sys
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def stat(v):
    v=list(v);return {'min':min(v),'median':statistics.median(v),'max':max(v)} if v else None
def values(p):
    a,b=p['start'],p['end'];x=p.get('extra') or {}
    d={k:p[k] for k in ('elapsedMs','matchedCpuMs','matchedCorePercent','newProcesses','exitedProcesses','afterPrivateCommitBytes','afterWorkingSetBytes','hostPrivateCommitBytes','managedAllocatedDelta','managedHeapEstimate')}
    d.update(tabs=b['tabs'],startedTabs=b['startedTabs'],ownedProcesses=len(b['processes']),unavailable=a['unavailable']+b['unavailable'])
    for k in ('dispatchMs','visibleMs','selectedVisibleMs','foldSyncMs','unfoldSyncMs','moveSyncMs','bytes'):
        if isinstance(x.get(k),(int,float)):d[k]=x[k]
    if p['phase']=='warm-tab-switches':
        d['visibleSwitchMedianMs']=statistics.median(x['visibleMs']);d['visibleSwitchMaxMs']=max(x['visibleMs'])
    if p['phase'].startswith('scroll-'):
        f=x['final'];phase=x['phase'];r=x['rendererDelta']
        d.update(frameGapP95Ms=phase['frames']['p95'],maxFrameGapMs=phase['frames']['max'],
                 over50PerSecond=phase['framesOver50']/(phase['duration']/1000),scrollDelta=f['scrollDelta'],scrollDistance=f['scrollDistance'],
                 scrollEvents=f['scrollEvents'],deliveredWheels=f['deliveredWheels'],
                 rendererTaskMs=r['TaskDuration']*1000,rendererStyleLayoutMs=(r['LayoutDuration']+r['RecalcStyleDuration'])*1000,
                 domNodes=f['final']['domNodes'],canvasPixels=f['final']['canvasPixels'],thumbnailNodes=f['final']['thumbnailNodes'],
                 thumbnailImages=f['final']['thumbnailImages'],observedSettleMs=x['observedSettleMs'])
    return d
def main():
    root=Path(sys.argv[1]).resolve();meta=read(root/'metadata.json');runs=read(root/'summary.json')
    assert len(runs)==meta['repeats']*2 and all(r['passed'] for r in runs)
    by={}
    for r in runs:
        p=(root/r['name']).resolve();assert p.is_relative_to(root)
        rows=read(p/'workload-results.json');assert len(rows)==len({x['phase'] for x in rows})
        by[r['repeat'],r['version']]={x['phase']:x for x in rows}
    stages=list(by[1,'baseline']);report=[]
    for name in stages:
        pairs=[]
        for i in range(1,meta['repeats']+1):
            a=by[i,'baseline'][name];b=by[i,'candidate'][name]
            pair={'repeat':i,'baseline':values(a),'candidate':values(b),'sameEndTabCounts':(a['end']['tabs'],a['end']['startedTabs'])==(b['end']['tabs'],b['end']['startedTabs']),
                  'allProcessesSampled':all(p['unavailable']==0 for p in [a['start'],a['end'],b['start'],b['end']])}
            if name.startswith('scroll-'):
                fa,fb=a['extra']['final'],b['extra']['final'];ia,ib=a['extra']['initial']['initial'],b['extra']['initial']['initial']
                pair.update(sameWheelTotals=fa['wheelSignedDelta']==fb['wheelSignedDelta'] and fa['wheelAbsoluteDelta']==fb['wheelAbsoluteDelta'],
                            sameInitialGeometry=(ia['currentPage'],ia['viewport'],ia['scale'],ia['rotation'])==(ib['currentPage'],ib['viewport'],ib['scale'],ib['rotation']),
                            sameInitialCanvasPixels=ia['canvasPixels']==ib['canvasPixels'],
                            sameScrollDistance=abs(fa['scrollDelta']-fb['scrollDelta'])<=max(2,.01*abs(fa['scrollDelta'])))
            pairs.append(pair)
        ag={v:{k:stat(r[v][k] for r in pairs if r[v][k] is not None) for k in pairs[0][v]} for v in ('baseline','candidate')}
        report.append({'phase':name,'pairs':pairs,'observed':ag})
        print(name,'elapsed ms',{v:ag[v]['elapsedMs'] for v in ag},'private commit bytes',{v:ag[v]['afterPrivateCommitBytes'] for v in ag})
    (root/'comparison.json').write_text(json.dumps({'metadata':meta,'results':report,
      'notes':'Only environment-owned WebView2 processes + host; PID and start time matched across boundaries. CPU delta excludes new/exited/unavailable processes and is a lower-bound when they change. PrivateMemorySize64 = private committed bytes, not unique resident memory; summed working sets include shared pages. ManagedHeapEstimate uses GC.GetTotalMemory(false), managed allocation delta is separate; no forced GC. Post-close snapshot is not a peak/leak proof. Group toggle/move are native host synthetic actions; actual document open/copy/scroll uses WebView2. Do not claim speed if changed geometry/scroll distance, process sampling or differing cache states.'},indent=2)+'\n')
if __name__=='__main__':main()
