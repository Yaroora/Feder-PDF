(()=>{
 const report=window.thumbLifecycleQA={done:false,error:null,results:[]};
 const check=(name,pass,detail=null)=>{report.results.push({name,pass:!!pass,detail});if(!pass)throw Error(name+' '+JSON.stringify(detail))};
 const wait=async(fn,name,ms=4000)=>{const end=performance.now()+ms;do{if(fn())return;await new Promise(r=>setTimeout(r,20))}while(performance.now()<end);throw Error('wait '+name)};
 const settle=async()=>{for(let i=0;i<8;i++)await Promise.resolve();await new Promise(r=>setTimeout(r,0))};
 const deferred=()=>{let resolve;const promise=new Promise(r=>resolve=r);return {promise,resolve}};
 (async()=>{
  const app=window.PDFViewerApplication;
  if(!app.pdfDocument||app.pagesCount!==2)throw Error('two-page synthetic fixture required');
  const realPage=await app.pdfDocument.getPage(1),Ctor=app.pdfThumbnailViewer?.constructor;
  if(typeof Ctor!=='function')throw Error('thumbnail viewer unavailable');
  const host=document.createElement('div'),container=document.createElement('div'),abort=new AbortController();
  Object.assign(host.style,{position:'fixed',left:'0',top:'0',width:'230px',height:'240px',overflow:'auto',visibility:'hidden',pointerEvents:'none'});
  host.append(container);document.body.append(host);
  const events=[],rendered=[],queue={wanted:null,turns:0,getHighestPriority(_visible,views){return views.includes(this.wanted)?this.wanted:null},renderView(t){rendered.push(t)},renderHighestPriority(){this.turns++;view.forceRendering()}};
  const view=new Ctor({container,eventBus:{dispatch:(n,d)=>events.push([n,d?.pageNumber]),on(){}},linkService:{pagesCount:10,goToPage:n=>events.push(['go',n])},renderingQueue:queue,l10n:app.l10n,manageMenu:{button:document.createElement('button')},abortSignal:abort.signal,enableSplitMerge:false,maxCanvasPixels:1000000,maxCanvasDim:2048});
  const p=(key)=>({key,rotate:0,getViewport:o=>realPage.getViewport(o)});
  const doc=(num,load)=>({numPages:num,pagesMapper:{},getPage:load,getOptionalContentConfig:()=>Promise.resolve({})});
  const create=URL.createObjectURL,revoke=URL.revokeObjectURL,toBlob=HTMLCanvasElement.prototype.toBlob;
  const blobs=new WeakSet(),live=new Set(),revoked=[],held=[];
  const input=document.createElement('canvas');input.width=60;input.height=80;input.getContext('2d').fillRect(0,0,20,20);
  URL.createObjectURL=function(blob){const url=create.call(URL,blob);if(blobs.has(blob))live.add(url);return url};
  URL.revokeObjectURL=function(url){if(live.delete(url))revoked.push(url);return revoke.call(URL,url)};
  function encode(thumb,key,hold=false){
   HTMLCanvasElement.prototype.toBlob=function(cb,...args){return toBlob.call(this,blob=>{if(blob)blobs.add(blob);if(hold)held.push(()=>cb(blob));else cb(blob)},...args)};
   try{thumb.setImage({thumbnailCanvas:input,pdfPage:p(key),scale:10})}finally{HTMLCanvasElement.prototype.toBlob=toBlob}
  }
  try{
   let d=doc(2,n=>Promise.resolve(p('A'+n)));view.setDocument(d);await wait(()=>view.getThumbnail(1),'normal list');
   check('ordinary sidebar initialization',container.children.length===2&&view.getThumbnail(0).pdfPage.key==='A1');
   const oldFirst=deferred();view.setDocument(doc(4,()=>oldFirst.promise));view.setDocument(doc(2,n=>Promise.resolve(p('B'+n))));await wait(()=>view.getThumbnail(1),'replacement list');oldFirst.resolve(p('OLD'));await settle();
   check('obsolete first-page Promise not attached to new document',container.children.length===2&&view.getThumbnail(0).pdfPage.key==='B1',{count:container.children.length,page:view.getThumbnail(0).pdfPage.key});
   const first=deferred();view.setDocument(doc(3,()=>first.promise));view.setPageLabels(['i','ii','iii']);view.pagesRotation=90;view.scrollThumbnailIntoView(2);first.resolve(p('C1'));await wait(()=>view.getThumbnail(2),'labels');
   const label=view.getThumbnail(1);check('labels rotation and aria-current survive delayed initialization',label.pageLabel==='ii'&&label.rotation===90&&label.imageContainer.ariaCurrent==='page',{label:label.pageLabel,rotation:label.rotation,current:label.imageContainer.ariaCurrent});
   let loads=0;const pending=deferred();view.setDocument(doc(3,n=>n===1?Promise.resolve(p('D1')):(loads++,pending.promise)));await wait(()=>view.getThumbnail(2),'pending list');queue.wanted=view.getThumbnail(1);rendered.length=0;queue.turns=0;
   for(let i=0;i<100;i++)view.forceRendering();
   check('100 priority requests issue one thumbnail data load',loads===1,{loads});pending.resolve(p('D2'));await wait(()=>rendered.length,'pending render');
   check('hydrated thumbnail rechecks priority and renders once',rendered.length===1&&rendered[0].id===2&&queue.turns===1,{renders:rendered.map(t=>t.id),turns:queue.turns});
   const prior=deferred();view.setDocument(doc(3,n=>n===2?prior.promise:Promise.resolve(p('E'+n))));await wait(()=>view.getThumbnail(2),'priority list');rendered.length=0;queue.wanted=view.getThumbnail(1);view.forceRendering();queue.wanted=view.getThumbnail(2);prior.resolve(p('E2'));await wait(()=>rendered.length,'latest priority');
   check('older hydration never renders ahead of current thumbnail',rendered.length===1&&rendered[0].id===3,rendered.map(t=>t.id));
   const stale=deferred();view.setDocument(doc(2,n=>n===1?Promise.resolve(p('F1')):stale.promise));await wait(()=>view.getThumbnail(1),'stale list');const detached=view.getThumbnail(1);queue.wanted=detached;rendered.length=0;view.forceRendering();view.setDocument(doc(1,n=>Promise.resolve(p('G1'))));await wait(()=>view.getThumbnail(0),'new doc');queue.wanted=null;stale.resolve(p('F2'));await settle();
   check('detached thumbnail cannot hydrate or render after replacement',!detached.pdfPage&&rendered.length===0);
   let t=view.getThumbnail(0);encode(t,'G1',true);await wait(()=>held.length===1,'old encoder held');t.update({rotation:90});held.shift()();await settle();
   check('late old encoder cannot publish stale rotated image',!t.image.src&&live.size===0&&t.renderingState===0,{url:t.image.src,live:live.size,state:t.renderingState});
   encode(t,'G1',true);await wait(()=>held.length===1,'older encoder held');t.reset();encode(t,'G1');await wait(()=>live.has(t.image.src),'new encoder published');const latest=t.image.src;held.shift()();await settle();
   check('out-of-order encoders retain newest bitmap only',t.image.src===latest&&live.size===1,{live:live.size});
   const copy=t.clone(container,2),actual=copy.imageContainer.querySelector('img'),copyURL=actual?.src;
   check('copied thumbnail uses real image node and independent URL',copy.image===actual&&copyURL!==latest&&live.has(copyURL)&&live.size===2,{same:copy.image===actual,live:live.size});
   t.reset();const copiedBlob=await (await fetch(copyURL)).blob();
   check('original release preserves readable copy URL',!live.has(latest)&&live.has(copyURL)&&copiedBlob.size>0,{size:copiedBlob.size,live:live.size});
   copy.destroy();check('copy release revokes its own URL',live.size===0,{live:live.size});
   const heldRaster=deferred();t.pdfPage.render=()=>({promise:heldRaster.promise,cancel(){}});const raster=t.draw();t.reset();heldRaster.resolve();await raster;
   check('late raster completion cannot re-enter image publication',t.renderingState===0&&!t.image.src&&live.size===0);
   const createdAt=revoked.length;
   for(let cycle=0;cycle<2;cycle++){
    view.setDocument(doc(3,n=>Promise.resolve(p('URL'+cycle+':'+n))));await wait(()=>view.getThumbnail(2),'cycle '+cycle);
    const thumbs=[0,1,2].map(i=>view.getThumbnail(i));for(let i=0;i<3;i++)encode(thumbs[i],'URL'+i);
    await wait(()=>thumbs.every(x=>live.has(x.image.src)),'three encoders complete');
   }
   view.setDocument(null);
   check('two document replacements release every owned thumbnail URL',live.size===0&&revoked.length-createdAt===6,{live:live.size,released:revoked.length-createdAt});
   // A separate actual sidebar instance with page-organizer controls exercises
   // genuine drag/drop listeners. Its bus records merge intent without ever
   // sending a request to the active synthetic PDF or host.
   const dragHost=document.createElement('div'),dragContainer=document.createElement('div'),dragAbort=new AbortController();
   Object.assign(dragHost.style,{position:'fixed',left:'0',top:'0',width:'230px',height:'240px',overflow:'auto',visibility:'hidden',pointerEvents:'none'});dragHost.append(dragContainer);document.body.append(dragHost);
   const node=()=>document.createElement('div'),button=()=>document.createElement('button'),sent=[];
   const controls={button:button(),menu:node(),copy:button(),cut:button(),delete:button(),exportSelected:button()};
   const dragView=new Ctor({container:dragContainer,eventBus:{dispatch:(n,d)=>{if(n==='saveandload')sent.push(d)},on(){}},linkService:{pagesCount:4,goToPage(){}},renderingQueue:{getHighestPriority:()=>null,renderHighestPriority(){},renderView(){}},l10n:{get:async s=>s,pause(){},resume(){}},manageMenu:controls,statusBar:{viewsManagerStatusActionLabel:node(),viewsManagerStatusActionDeselectButton:button(),viewsManagerStatusAction:node()},undoBar:{viewsManagerStatusUndo:node(),viewsManagerStatusUndoLabel:node(),viewsManagerStatusUndoButton:button(),viewsManagerStatusUndoCloseButton:button()},waitingBar:{label:node(),container:node()},enableMerge:true,enableSplitMerge:true,abortSignal:dragAbort.signal,maxCanvasPixels:1000000,maxCanvasDim:2048});
   const dragDoc=key=>({numPages:2,pagesMapper:{pagesNumber:2,hasBeenAltered:()=>false},getPage:n=>Promise.resolve(p(key+n)),getOptionalContentConfig:()=>Promise.resolve({})});
   const transfer=file=>{const d=new DataTransfer();d.items.add(file);return d};
   const fire=(name,dataTransfer)=>{const r=dragContainer.getBoundingClientRect();const e=new DragEvent(name,{bubbles:true,cancelable:true,dataTransfer,clientX:r.left+10,clientY:r.top+10});dragContainer.dispatchEvent(e);return e};
   try{
    dragView.setDocument(dragDoc('old'));await wait(()=>dragView.getThumbnail(1),'drag old');
    const file=new File([new Uint8Array([37,80,68,70,45])],'synthetic.pdf',{type:'application/pdf'});
    const dt=transfer(file);fire('dragenter',dt);if(!dragContainer.classList.contains('isDraggingFile'))throw Error('Dragenter did not activate actual handler');
    dragView.setDocument(dragDoc('new'));await wait(()=>dragView.getThumbnail(1),'drag new');fire('drop',dt);await settle();
    check('old external drag cannot merge into replacement document',!dragContainer.classList.contains('isDraggingFile')&&sent.length===0,{sent:sent.length});
    fire('dragenter',dt);fire('drop',dt);await wait(()=>sent.length===1,'fresh merge intent');
    check('legitimate new external drop reaches current document only',sent.length===1&&sent[0].data.pageInfos.length===2&&sent[0].data.pageInfos[1].document.length===5);
    const delayed=deferred(),slowFile=new File([new Uint8Array([37,80,68,70,45])],'slow.pdf',{type:'application/pdf'});let read=false;
    const slow=transfer(slowFile),ownBytes=Object.getOwnPropertyDescriptor(File.prototype,'bytes'),originalBytes=File.prototype.bytes;
    fire('dragenter',slow);
    try{Object.defineProperty(File.prototype,'bytes',{configurable:true,writable:true,value:function(){if(this.name==='slow.pdf'){read=true;return delayed.promise}return originalBytes.call(this)}});fire('drop',slow)}
    finally{if(ownBytes)Object.defineProperty(File.prototype,'bytes',ownBytes);else delete File.prototype.bytes}
    await wait(()=>read,'accepted old file read');
    dragView.setDocument(dragDoc('latest'));await wait(()=>dragView.getThumbnail(1),'latest drag doc');delayed.resolve(new Uint8Array([37,80,68,70,45]));await settle();
    check('already accepted asynchronous old file read cannot merge into new document',sent.length===1,{sent:sent.length});
    const down=()=>dragView.getThumbnail(0).imageContainer.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true,cancelable:true,button:0,buttons:1,pointerId:987,pointerType:'mouse'}));
    const dragStart=()=>{const e=new Event('dragstart',{bubbles:true,cancelable:true});dragContainer.dispatchEvent(e);return e.defaultPrevented};
    down();if(!dragStart())throw Error('Actual pre-threshold dragstart suppression not installed');
    dragView.setDocument(dragDoc('replacement'));await wait(()=>dragView.getThumbnail(1),'pointer replacement');
    check('pre-threshold pointer controller releases global dragstart on replacement',!dragStart());
    down();const suppressed=dragStart();dragContainer.dispatchEvent(new PointerEvent('pointerup',{bubbles:true,cancelable:true,button:0,buttons:0,pointerId:987,pointerType:'mouse'}));
    check('fresh pointer intent still suppresses dragstart only until release',suppressed&&!dragStart());
   }finally{dragView.setDocument(null);dragAbort.abort();dragHost.remove()}
   check('main synthetic PDF stays open and unchanged',app.pagesCount===2&&!window.federDirty(false)&&window.errors.length===0,{errors:window.errors});
  }finally{
   HTMLCanvasElement.prototype.toBlob=toBlob;
   try{view.setDocument(null)}finally{for(const url of live)revoke.call(URL,url);URL.createObjectURL=create;URL.revokeObjectURL=revoke;abort.abort();host.remove()}
  }
 })().catch(e=>report.error=String(e)+' '+e.stack).finally(()=>report.done=true);
 return true;
})()
