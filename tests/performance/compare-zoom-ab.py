"""Compare repeated native A/B runs; separate cache variation from matched timing."""
from pathlib import Path
import json, statistics, sys
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def stat(v):
    v=list(v)
    return {'min':min(v),'median':statistics.median(v),'max':max(v)} if v else None
def footprint(x):
    return (x['pages'],x['attachedPages'],x['canvasPixels'],tuple(sorted((a['id'],a['canvases'],a['pixels'],a['state']) for a in x['pageFootprint'])))
def summary(row):
    f,p=row['final'],row['phase']
    return {'zoomCpuP95Ms':f['zoomCpu']['p95'],'zoomCalls':f['zoomCpu']['n'],'frameGapP95Ms':p['frames']['p95'],
            'maxFrameGapMs':p['frames']['max'],'over50PerSecond':p['framesOver50']/(p['duration']/1000),
            'rendererTaskMs':row['rendererDelta']['TaskDuration']*1000,
            'rendererStyleLayoutMs':(row['rendererDelta']['LayoutDuration']+row['rendererDelta']['RecalcStyleDuration'])*1000,
            'anchorDriftCss':f['anchorDriftCss'],'deliveredEvents':f['deliveredWheels'],
            'pageUpdates':f['pageUpdateCpu']['n'],'preCanvasPixels':row['preFootprint']['canvasPixels'],'finalCanvasPixels':f['footprint']['canvasPixels'],
            'longTasksMs':f['longTasks']['total']}
def main():
    root=Path(sys.argv[1]).resolve();meta=read(root/'metadata.json');runs=read(root/'summary.json')
    assert len(runs)==len(meta['pages'])*meta['repeats']*2 and all(r['passed'] for r in runs)
    by={}
    for r in runs:
        p=(root/r['name']).resolve();assert p.is_relative_to(root)
        rows=read(p/'zoom-results.json')
        assert len(rows)==4 and len({x['label'] for x in rows})==4
        by[r['pages'],r['repeat'],r['version']]=r, {x['label']:x for x in rows}
    reports=[]
    for n in meta['pages']:
        for label in ['trackpad-burst','mouse-burst','intrinsic90-burst','intrinsic90-global90']:
            pairs=[]
            for i in range(1,meta['repeats']+1):
                a=by[n,i,'baseline'][1][label];b=by[n,i,'candidate'][1][label]
                fa,fb=a['final'],b['final'];aa,ab=a['anchor'],b['anchor']
                delivery=fa['wheelSignedDelta']==fb['wheelSignedDelta'] and fa['wheelAbsoluteDelta']==fb['wheelAbsoluteDelta']
                scale=abs(fa['scaleAfter']-fb['scaleAfter'])<.001
                geo=aa['page']==ab['page'] and abs(aa['x']-ab['x'])<=1 and abs(aa['y']-ab['y'])<=1 and all(abs(x-y)<=1 for x,y in zip(aa['pdf'],ab['pdf']))
                cache=footprint(a['preFootprint'])==footprint(b['preFootprint'])
                pairs.append({'repeat':i,'sameInputTotals':delivery,'sameScale':scale,'sameAnchorGeometry':geo,'samePreFootprint':cache,
                              'sameFinalFootprint':footprint(fa['footprint'])==footprint(fb['footprint']),'baseline':summary(a),'candidate':summary(b)})
            matched=[p for p in pairs if p['sameInputTotals'] and p['sameScale'] and p['sameAnchorGeometry'] and p['samePreFootprint']]
            def aggregate(p):
                return {v:{k:stat(r[v][k] for r in p) for k in p[0][v]} for v in ('baseline','candidate')} if p else {}
            report={'pages':n,'case':label,'allPairs':pairs,'matchedPairs':len(matched),'matchedOnly':aggregate(matched),'allObserved':aggregate(pairs)}
            reports.append(report)
            m=report['matchedOnly']
            print(n,label,'matched',len(matched),'/',len(pairs), 'frame-gap p95 ranges',
                  {v:m[v]['frameGapP95Ms'] for v in m},'task-time ranges',
                  {v:m[v]['rendererTaskMs'] for v in m})
    startup={n:{v:{k:stat(r[k] for r in runs if r['pages']==n and r['version']==v and r[k] is not None) for k in ('readyObservedMs','readyInternalMs')} for v in ('baseline','candidate')} for n in meta['pages']}
    out={'metadata':meta,'results':reports,'startup':startup,
         'caveat':'Ready observation includes process start, TEST setup and first visible raster; 50 ms polling uncertainty. Internal ready is host Ready() interval, not full launch. Timing ranges are independent runs; browser may coalesce native wheel input; compare deltas and geometry, not request count. Cache footprint differences flagged, never claim universal speedup.'}
    (root/'comparison.json').write_text(json.dumps(out,indent=2)+'\n')
    assert any(r['matchedPairs'] for r in reports),'No matched performance pairs; do not claim improvement'
if __name__=='__main__':main()
