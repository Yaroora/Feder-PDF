(()=>{
 const report=window.searchPriorityQA={done:false,error:null,results:[],metrics:{}};
 const check=(name,pass,detail=null)=>{report.results.push({name,pass:!!pass,detail});if(!pass)throw Error(name+' '+JSON.stringify(detail))};
 const wait=async(fn,name,ms=35000)=>{const end=performance.now()+ms;do{if(fn())return;await new Promise(r=>setTimeout(r,10))}while(performance.now()<end);throw Error('wait '+name)};
 (async()=>{
  const app=PDFViewerApplication,v=app.pdfViewer,doc=app.pdfDocument,fc=app.findController,bus=app.eventBus;
  if(!doc||app.pagesCount!==1000)throw Error('1000-page synthetic search fixture required');
  await v.pagesPromise;
  await wait(()=>fc._pdfDocument===doc,'find controller document ready');
  v.scrollMode=0;v.currentScaleValue='page-fit';v.currentPageNumber=900;v.scrollPageIntoView({pageNumber:900});v.update();
  await wait(()=>v.currentPageNumber===900&&v._getVisiblePages().ids.has(900)&&v.getPageView(899).renderingState===3&&!!v.getPageView(899).div.querySelector('.textLayer span'),'page900 text visible');
  check('cold text index on rendered page 900',fc._extractTextPromises.length===0&&v.currentPageNumber===900);
  const originalGet=doc.getPage,wrapped=new Map(),events=[],ac=new AbortController();let completed=0,first=null,started=0,settled=null;
  doc.getPage=function(n){return originalGet.call(this,n).then(page=>{
   if(!wrapped.has(page)){
    const getText=page.getTextContent;wrapped.set(page,getText);
    page.getTextContent=async function(options){const data=await getText.call(this,options);if(options?.disableNormalization===true)completed++;return data};
   }
   return page;
  })};
  bus.on('updatefindcontrolstate',e=>{
   events.push({state:e.state,page:fc.selected.pageIdx,match:fc.selected.matchIdx,count:{...e.matchesCount}});
   if(!first&&fc.selected.pageIdx===899&&fc.selected.matchIdx===0)first={completed,elapsedMs:performance.now()-started};
  },{signal:ac.signal});
  const find=(query='NeedleAlpha',previous=false)=>bus.dispatch('find',{source:app,type:'again',query,findPrevious:previous,caseSensitive:false,entireWord:true,highlightAll:true,matchDiacritics:false});
  const selected=(page,index)=>fc.selected.pageIdx===page-1&&fc.selected.matchIdx===index;
  const total=()=>fc._matchesCountTotal;
  const indexed=()=>fc.pageMatches.length===1000&&Array.from({length:1000},(_,i)=>Array.isArray(fc.pageMatches[i])).every(Boolean)&&fc._pendingFindMatches.size===0;
  try{
   started=performance.now();find();
   await wait(()=>!!first,'first current-page search match');
   check('first result is first match on current page',selected(900,0)&&first.completed>0,first);
   await wait(()=>!!v.getPageView(899).div.querySelector('.textLayer .highlight.selected'),'first highlight painted');
   report.metrics={firstCompletedPages:first.completed,firstSelectMs:first.elapsedMs,firstHighlightMs:performance.now()-started};
   await wait(indexed,'full text indexing');settled=performance.now()-started;
   report.metrics.fullIndexMs=settled;report.metrics.fullCompletedPages=completed;
   check('full match count and positions exact',completed===1000&&total()===4&&fc.pageMatches[99].length===1&&fc.pageMatches[899].length===2&&fc.pageMatches[998].length===1,{completed,total:total()});
   find();await wait(()=>selected(900,1),'second same-page');check('find next selects second match on same page',selected(900,1));
   find();await wait(()=>selected(999,0),'next page');check('find next selects match on page999',selected(999,0));
   find();await wait(()=>selected(100,0),'wrapped forward');check('forward wrap reaches page100',selected(100,0)&&events.some(e=>e.state===2&&e.page===99));
   find('NeedleAlpha',true);await wait(()=>selected(999,0),'backward wrap');check('backward wrap reaches page999',selected(999,0)&&events.some(e=>e.state===2&&e.page===998));
   find('NeedleAlpha',true);await wait(()=>selected(900,1),'backward previous');check('find previous selects last match on page900',selected(900,1));
   find('NeedleAlpha',true);await wait(()=>selected(900,0),'backward same page');check('find previous selects first same-page match',selected(900,0));
   find('DefinitelyAbsentFederSyntheticToken');await wait(()=>indexed()&&total()===0&&events.at(-1)?.state===1,'no result');check('new query reuses text cache and reports no matches',completed===1000&&total()===0);
   check('no runtime errors and PDF unchanged',window.errors.length===0&&!federDirty(false),{errors:window.errors});
  }finally{
   ac.abort();doc.getPage=originalGet;for(const [page,fn] of wrapped)page.getTextContent=fn;
   bus.dispatch('findbarclose',{source:app});
  }
 })().catch(e=>report.error=String(e)+' '+e.stack).finally(()=>report.done=true);
 return true;
})()
