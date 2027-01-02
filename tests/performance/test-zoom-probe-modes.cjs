// Deterministic probe schema/ownership test only; not a native WebView benchmark.
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),path=require('node:path');
const source=fs.readFileSync(path.join(__dirname,'zoom-profiler.js'),'utf8');
for(const mode of ['detailed','lite']){
 let now=0,frame,zoomCalls=0,updates=0;
 const events=new Map();
 const eventBus={on(name,fn){events.set(name,fn)},emit(name,e){events.get(name)?.(e)}};
 const rect={left:0,top:0,right:500,bottom:500,width:500,height:500};
 const pages=Array.from({length:3},(_,i)=>({id:i+1,renderingState:3,
  viewport:{rotation:0,convertToPdfPoint:(x,y)=>[x,y],convertToViewportPoint:(x,y)=>[x,y]},
  div:{clientLeft:0,clientTop:0,dataset:{pageNumber:String(i+1)},getBoundingClientRect:()=>rect,querySelector:()=>null,querySelectorAll:()=>[]},
  update(){updates++}}));
 const original=pages.map(p=>p.update);
 const v={pagesCount:3,currentPageNumber:1,currentScale:1.25,container:{getBoundingClientRect:()=>rect,scrollLeft:0,scrollTop:0,scrollWidth:500,scrollHeight:500,clientWidth:500,clientHeight:500},
  getPageView:i=>pages[i],update(){},updateScale(scale){v.currentScale=scale;for(const p of pages)p.update();eventBus.emit('scalechanging',{scale})},refresh(){}};
 const app={pdfViewer:v,eventBus,updateZoom(scale){zoomCalls++;v.updateScale(scale);v.update();v.refresh()}};
 const ctx={PDFViewerApplication:app,document:{visibilityState:'visible',querySelectorAll:s=>s==='.page'?pages.map(p=>p.div):[]},
  performance:{now:()=>++now,memory:{usedJSHeapSize:42}},requestAnimationFrame:fn=>(frame=fn,1),PerformanceObserver:class{observe(){}takeRecords(){return[]}},
  zpDelivered:[],zpProbeMode:mode,errors:[]};ctx.window=ctx;
 vm.runInNewContext(source,ctx);
 assert.equal(pages[0].update===original[0],mode==='lite','lite must leave original page method untouched');
 const anchor=ctx.zpPoint();ctx.zpBegin();ctx.zpDelivered.push({delta:120,trusted:true,t:10},{delta:-120,trusted:true,t:30});
 app.updateZoom(1.5);frame(now+16);eventBus.emit('pagerendered',{pageNumber:1,cssTransform:false});
 app.updateZoom(1.25);frame(now+32);eventBus.emit('pagerendered',{pageNumber:2,cssTransform:true});
 const r=JSON.parse(JSON.stringify(ctx.zpFinish(anchor)));
 assert.equal(r.probeMode,mode);assert.equal(zoomCalls,2);assert.equal(updates,6);
 assert.deepEqual(r.wheelSequence,[120,-120]);assert.deepEqual(r.wheelTimingMs,[0,20]);
 assert.equal(r.wheelSignedDelta,0);assert.equal(r.wheelAbsoluteDelta,240);assert.equal(r.trustedWheels,2);
 assert.deepEqual(r.scaleSequence,[1.5,1.25]);assert.equal(r.scaleEvents,2);assert.deepEqual(r.renderSequence,[[1,false],[2,true]]);
 assert.equal(r.zoomCpu.n,2);assert.equal(r.viewerUpdateCpu.n,2);assert.equal(r.updateScaleCalls,2);assert.equal(r.refreshCalls,2);assert.equal(r.frames.n,2);
 if(mode==='lite'){assert.equal(r.pageUpdateCpu,null);assert.equal(r.pagesUpdated,null)}else{assert.equal(r.pageUpdateCpu.n,6);assert.equal(r.pagesUpdated,3)}
 console.log(`PASS ${mode}: exact input/scale/render schema and per-page ownership`);
}
