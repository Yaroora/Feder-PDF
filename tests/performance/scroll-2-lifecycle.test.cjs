const assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process')
function zipEntry(zip,name){return cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read(sys.argv[2]))',zip,name],{encoding:'utf8',maxBuffer:16*1024*1024})}
function part(s,a,b){const x=s.indexOf(a),y=s.indexOf(b,x+a.length);assert(x>=0&&y>x,a);return s.slice(x,y)}
async function tasks(){for(let i=0;i<12;i++)await Promise.resolve()}
function deferred(){let resolve,reject;const promise=new Promise((r,j)=>{resolve=r;reject=j});return {promise,resolve,reject}}
function load(zip){
 const s=zipEntry(zip,'web/viewer.mjs')
 const Thumb=part(s,'class PDFThumbnailView extends RenderableView',';// ./web/pdf_thumbnail_viewer.js')
 const Viewer=part(s,'class PDFThumbnailViewer {',';// ./web/')
 const main=s.slice(s.indexOf('class PDFViewer {'))
 const ensure=part(main,main.includes('  #federPageLoadCurrent(')?'  #federPageLoadCurrent(':'  async #ensurePdfPageLoaded(','  #getScrollAhead(visible)')
 const force=part(main,'  forceRendering(currentlyVisiblePages)','  get hasEqualPageSizes()')
 const eager=part(main,main.includes('        // Initial geometry hydration follows')?'        // Initial geometry hydration follows':'        let getPagesLeft = pagesCount - 1;','      });\n      eventBus.dispatch("pagesinit"')
 const c=vm.createContext({AbortController,console:{error(){},warn(){}},Promise})
 vm.runInContext(`
 const RenderingStates={INITIAL:0,RUNNING:1,PAUSED:2,FINISHED:3},THUMBNAIL_WIDTH=100,DRAW_UPSCALE_FACTOR=2,MAX_NUM_SCALING_STEPS=3;
 const AppOptions={get:()=>1e6},SCROLL_OPTIONS={},internalOpt={},PagesCountLimit={PAUSE_EAGER_PAGE_INIT:250},SpreadMode={NONE:0},ScrollMode={HORIZONTAL:1};
 const pendingBlobs=[],liveUrls=new Map(),revoked=[],timers=[];let nextUrl=0;
 const URL={createObjectURL(blob){if(!blob)throw Error('null blob');const url='blob:mock-'+(++nextUrl);liveUrls.set(url,blob);return url},revokeObjectURL(url){revoked.push(url);liveUrls.delete(url)}}
 class Elem {
   constructor(tag){this.tag=tag;this.children=[];this.attributes={};this.style={};this.parentElement=null;this._classes=new Set();this.listeners={};this.offsetWidth=0;this.offsetLeft=this.offsetTop=this.offsetHeight=0;
    this.classList={add:(...cs)=>cs.forEach(c=>this._classes.add(c)),remove:(...cs)=>cs.forEach(c=>this._classes.delete(c)),contains:c=>this._classes.has(c),toggle:(c,b=!this._classes.has(c))=>{b?this._classes.add(c):this._classes.delete(c);return b}};
   }
   append(...nodes){for(const n of nodes){if(n.tag==='fragment'){this.append(...n.children.slice());continue}n.remove();this.children.push(n);n.parentElement=this}}
   replaceWith(n){const p=this.parentElement;if(!p)return;const i=p.children.indexOf(this);p.children[i]=n;n.parentElement=p;this.parentElement=null}
   remove(){const p=this.parentElement;if(p){p.children.splice(p.children.indexOf(this),1);this.parentElement=null}}
   setAttribute(k,v){this.attributes[k]=String(v)}removeAttribute(k){delete this.attributes[k]}
   getAttribute(k){return this.attributes[k]??null}set src(v){this.setAttribute('src',v)}get src(){return this.getAttribute('src')||''}
   set className(v){this._classes=new Set(v.split(' '))}
   cloneNode(){const e=new Elem(this.tag);e.attributes={...this.attributes};e._classes=new Set(this._classes);return e}
   set textContent(v){for(const n of this.children)n.parentElement=null;this.children=[]}
   addEventListener(n,f,o={}){(this.listeners[n]??=[]).push({f,signal:o.signal})}
   emit(n,e={}){e.preventDefault??=()=>{e.prevented=true};e.stopPropagation??=()=>{};for(const {f,signal} of this.listeners[n]||[])if(!signal?.aborted)f(e);return e}
   listenerCount(n){return (this.listeners[n]||[]).filter(x=>!x.signal?.aborted).length}
   getBoundingClientRect(){return {left:0,top:0,right:200,bottom:200}}
   scrollIntoView(){this.scrolled=true}
   getContext(){return {drawImage(){}}}
   toBlob(cb){pendingBlobs.push(cb)}
 }
 const document={createElement:t=>new Elem(t),createDocumentFragment:()=>new Elem('fragment'),activeElement:null};const window=new Elem('window');const stopEvent=e=>{e.preventDefault();e.stopPropagation()};const getComputedStyle=()=>({getPropertyValue:()=>1});class Menu{};
 const watchScroll=()=>({down:true}),getVisibleElements=({views})=>{const view=views[0];return {first:view,last:view,views:view?[{id:view.id,view,percent:100}]:[],ids:new Set(view?[view.id]:[])}};
 const isValidRotation=r=>Number.isInteger(r)&&r%90===0;
 class RenderableView{};class RenderingCancelledException extends Error{}
 class OutputScale {sx=1;sy=1;scaled=false;limitCanvas(){}}
 const setTimeout=fn=>{timers.push(fn);return timers.length};
 const getTempCanvas=()=>[new Elem('canvas'),{drawImage(){}}];
 ${Thumb}
 ${Viewer}
 const viewport=(scale=1,rotation=0)=>({width:(rotation%180?700:500)*scale,height:(rotation%180?500:700)*scale,scale,rotation,clone(o={}){return viewport(o.scale??this.scale,o.rotation??this.rotation)}});
 const page=(key,rotation=0)=>({key,rotate:rotation,getViewport:({scale=1,rotation:r=rotation}={})=>viewport(scale,r),render(){return {promise:Promise.resolve(),cancel(){}}}});
 function fixture(merge=false,split=false){const container=new Elem('div'),outer=new Elem('div');outer.append(container);
   const events=[],rendered=[],dispatched=[],queue={getHighestPriority:()=>queue.wanted,renderView:t=>{rendered.push(t);return true},renderHighestPriority:()=>{queue.turns++;return view.forceRendering()},turns:0,wanted:null};
   const button=()=>new Elem('button'),node=()=>new Elem('div'),l10n={get:async s=>s,pause(){},resume(){}};
   const view=new PDFThumbnailViewer({container,eventBus:{dispatch:(n,d)=>{events.push(n);dispatched.push({n,d})},on(){}},linkService:{pagesCount:5,goToPage:n=>events.push('go:'+n)},renderingQueue:queue,l10n,manageMenu:{button:button(),menu:node(),copy:button(),cut:button(),delete:button(),exportSelected:button()},statusBar:{viewsManagerStatusActionLabel:node(),viewsManagerStatusActionDeselectButton:button(),viewsManagerStatusAction:node()},undoBar:{viewsManagerStatusUndo:node(),viewsManagerStatusUndoLabel:node(),viewsManagerStatusUndoButton:button(),viewsManagerStatusUndoCloseButton:button()},waitingBar:{label:node(),container:node()},enableMerge:merge,enableSplitMerge:split});
   return {view,container,queue,events,rendered,dispatched}}
 const doc=(num,load)=>({numPages:num,pagesMapper:{pagesNumber:num,hasBeenAltered:()=>false},getPage:load,getOptionalContentConfig:()=>Promise.resolve({})});
 const completeImage=(thumb,key)=>{thumb.setImage({thumbnailCanvas:{width:50},pdfPage:page(key),scale:10})}
 class Main {
  #eventAC=new AbortController();#federPendingPageLoads=new WeakMap();#scaleTimeoutId=null;#scrollTimeoutId=null;
  constructor(doc,pages){this.pdfDocument=doc;this._pages=pages;this._spreadMode=SpreadMode.NONE;this._scrollMode=0;this.visible=pages[0];this.rendered=[];this.turns=0;this.renderingQueue={printing:false,getHighestPriority:()=>this.visible,renderView:v=>this.rendered.push(v),renderHighestPriority:()=>{this.turns++;this.forceRendering()}};this.capability()}
  capability(){this.resolved=0;this._pagesCapability={resolve:()=>this.resolved++}}
  replace(doc,pages){this.#eventAC.abort();this.#eventAC=new AbortController();this.#federPendingPageLoads=new WeakMap();this.pdfDocument=doc;this._pages=pages;this.visible=pages[0];this.capability()}
  #getScrollAhead(){return true}
  get isScaleUpdatePending(){return this.#scaleTimeoutId!==null}
  _getVisiblePages(){return {first:this.visible,last:this.visible,views:[{view:this.visible}],ids:new Set([this.visible?.id])}}
  ${ensure}
  ${force}
  async eager(pdfDocument=this.pdfDocument,signal=this.#eventAC.signal,pagesCount=pdfDocument.numPages){${eager}}
 }
 const mainPage=id=>({id,pdfPage:null,setPdfPage(p){this.pdfPage=p}});
 globalThis.mockWindow=window;globalThis.fixture=fixture;globalThis.doc=doc;globalThis.page=page;globalThis.completeImage=completeImage;globalThis.pendingBlobs=pendingBlobs;globalThis.liveUrls=liveUrls;globalThis.revoked=revoked;globalThis.timers=timers;globalThis.Main=Main;globalThis.mainPage=mainPage;
 `,c);return c
}
const [baseline,candidate]=process.argv.slice(2);assert(baseline&&candidate,'usage: node scroll-2-lifecycle.test.cjs baseline-site.zip candidate-site.zip')
let passed=0,baselineDefects=0
async function test(name,fn,expected,baselineExpected=null){
 const before=load(baseline),after=load(candidate)
 const a=await fn(before),b=await fn(after)
 if(baselineExpected!==null){assert.deepEqual(a,baselineExpected,name+' baseline');if(JSON.stringify(a)!==JSON.stringify(expected))baselineDefects++}
 assert.deepEqual(b,expected,name+' candidate');passed++;console.log('PASS SCROLL2',name,JSON.stringify({baseline:a,candidate:b}))
}
;(async()=>{
 await test('normal thumbnail build and current image',async c=>{const f=c.fixture(),d=c.doc(3,n=>Promise.resolve(c.page('A'+n)));f.view.setDocument(d);await tasks();const t=f.view.getThumbnail(0);c.completeImage(t,'A1');c.pendingBlobs.shift()({bytes:10});await tasks();return [f.container.children.length,t.image===t.imageContainer.children[0],c.liveUrls.size,t.renderingState]},[3,true,1,3],[3,true,1,3])
 await test('old first-page Promise must not attach thumbnails to replacement document',async c=>{const f=c.fixture(),wait=deferred();f.view.setDocument(c.doc(4,()=>wait.promise));f.view.setDocument(c.doc(2,n=>Promise.resolve(c.page('B'+n))));await tasks();wait.resolve(c.page('A1'));await tasks();return [f.container.children.length,f.view.getThumbnail(0).pdfPage.key]},[2,'B1'],[6,'A1'])
 await test('late labels, rotation and page choice before first-page hydration',async c=>{const f=c.fixture(),wait=deferred();f.view.setDocument(c.doc(3,()=>wait.promise));f.view.setPageLabels(['i','ii','iii']);f.view.pagesRotation=90;f.view.scrollThumbnailIntoView(2);wait.resolve(c.page('A1'));await tasks();const t=f.view.getThumbnail(1);return [t.pageLabel,t.rotation,t.imageContainer.ariaCurrent==='page']},['ii',90,true],[null,0,false])
 await test('100 repeated thumbnail priority requests coalesce while getPage waits',async c=>{const f=c.fixture(),wait=deferred();let calls=0;f.view.setDocument(c.doc(3,n=>n===1?Promise.resolve(c.page('A1')):(calls++,wait.promise)));await tasks();f.queue.wanted=f.view.getThumbnail(1);for(let i=0;i<100;i++)f.view.forceRendering();wait.resolve(c.page('A2'));await tasks();return [calls,f.rendered.length,f.queue.turns]},[1,1,1],[100,100,0])
 await test('thumbnail load completion re-evaluates currently visible priority',async c=>{const f=c.fixture(),wait=deferred();f.view.setDocument(c.doc(3,n=>n===2?wait.promise:Promise.resolve(c.page('A'+n))));await tasks();f.queue.wanted=f.view.getThumbnail(1);f.view.forceRendering();f.queue.wanted=f.view.getThumbnail(2);wait.resolve(c.page('A2'));await tasks();return Array.from(f.rendered,t=>t.id)},[3],[2])
 await test('obsolete thumbnail hydration cannot mutate or render detached thumb',async c=>{const f=c.fixture(),wait=deferred();f.view.setDocument(c.doc(2,n=>n===1?Promise.resolve(c.page('A1')):wait.promise));await tasks();const old=f.view.getThumbnail(1);f.queue.wanted=old;f.view.forceRendering();f.view.setDocument(c.doc(1,n=>Promise.resolve(c.page('B1'))));await tasks();wait.resolve(c.page('A2'));await tasks();return [old.pdfPage?.key??null,f.rendered.length]},[null,0],['A2',1])
 await test('document replacement releases all previous thumbnail Blob URLs',async c=>{const f=c.fixture();for(let i=0;i<4;i++){f.view.setDocument(c.doc(3,n=>Promise.resolve(c.page(i+':'+n))));await tasks();for(let j=0;j<3;j++){c.completeImage(f.view.getThumbnail(j),'p'+j);c.pendingBlobs.shift()({i,j});await tasks()}}f.view.setDocument(null);return [c.liveUrls.size,c.revoked.length]},[0,12],[12,0])
 await test('late image encoder after rotation/reset cannot publish obsolete bitmap',async c=>{const f=c.fixture();f.view.setDocument(c.doc(1,n=>Promise.resolve(c.page('A1'))));await tasks();const t=f.view.getThumbnail(0);c.completeImage(t,'A1');const late=c.pendingBlobs.shift();t.update({rotation:90});late({old:true});await tasks();return [c.liveUrls.size,t.image.src,t.imageContainer.classList.contains('missingThumbnailImage')]},[0,'',true],[1,'blob:mock-1',false])
 await test('new image wins over old encoder even if callbacks finish backwards',async c=>{const f=c.fixture();f.view.setDocument(c.doc(1,n=>Promise.resolve(c.page('A1'))));await tasks();const t=f.view.getThumbnail(0);c.completeImage(t,'A1');const old=c.pendingBlobs.shift();t.reset();c.completeImage(t,'A2');const fresh=c.pendingBlobs.shift();fresh({color:'new'});await tasks();old({color:'old'});await tasks();return [c.liveUrls.size,c.liveUrls.get(t.image.src).color]},[1,'new'],[2,'old'])
 await test('copied thumbnail owns actual DOM node and independent URL; original disposal preserves copy',async c=>{const f=c.fixture();f.view.setDocument(c.doc(1,n=>Promise.resolve(c.page('A1'))));await tasks();const t=f.view.getThumbnail(0);c.completeImage(t,'A1');c.pendingBlobs.shift()({bytes:10});await tasks();const clone=t.clone(f.container,2),shown=clone.imageContainer.children[0],same=clone.image===shown,independent=t.image.src!==shown.src;t.reset();const copyAlive=c.liveUrls.has(shown.src);clone.reset();return [same,independent,copyAlive,c.liveUrls.size]},[true,true,true,0],[false,false,false,0])
 await test('old raster task completing after reset cannot schedule an encoder',async c=>{const f=c.fixture(),wait=deferred();f.view.setDocument(c.doc(1,n=>Promise.resolve(c.page('A1'))));await tasks();const t=f.view.getThumbnail(0);t.pdfPage.render=()=>({promise:wait.promise,cancel(){}});const work=t.draw();t.reset();wait.resolve();await tasks();const queued=c.pendingBlobs.length;if(queued)c.pendingBlobs.shift()({});await work;return [queued,t.renderingState,c.liveUrls.size]},[0,0,0],[1,3,1])
 await test('null image encoder does not retain a URL or retry forever',async c=>{const f=c.fixture();f.view.setDocument(c.doc(1,n=>Promise.resolve(c.page('A1'))));await tasks();const t=f.view.getThumbnail(0);const work=t.draw();await tasks();c.pendingBlobs.shift()(null);let failed=false;try{await work}catch{failed=true}return [c.liveUrls.size,t.renderingState,failed]},[0,3,false],[0,3,true])
 await test('main eager hydration callbacks after document replacement never write new page views or resolve new capability',async c=>{const waits=[deferred(),deferred()],doc=c.doc(3,n=>waits[n-2].promise),pages=[1,2,3].map(c.mainPage),v=new c.Main(doc,pages);pages[0].pdfPage=c.page('A1');const eager=v.eager();await tasks();const newer=[1,2,3].map(c.mainPage);v.replace(c.doc(3,n=>Promise.resolve(c.page('B'+n))),newer);waits[0].resolve(c.page('A2'));waits[1].resolve(c.page('A3'));await eager;await tasks();return [newer[1].pdfPage?.key??null,newer[2].pdfPage?.key??null,v.resolved]},[null,null,0],['A2','A3',1])
 await test('100 main visible-priority requests share one missing-page load and re-evaluate after hydrate',async c=>{const wait=deferred();let loads=0;const doc=c.doc(1,n=>{loads++;return wait.promise}),p=c.mainPage(1),v=new c.Main(doc,[p]);for(let i=0;i<100;i++)v.forceRendering();wait.resolve(c.page('A1'));await tasks();return [loads,v.rendered.length,v.turns]},[1,1,1],[100,100,0])
 await test('main visible hydration after replacement does not hydrate detached page view',async c=>{const wait=deferred(),p=c.mainPage(1),v=new c.Main(c.doc(1,()=>wait.promise),[p]);v.forceRendering();v.replace(c.doc(1,n=>Promise.resolve(c.page('B1'))),[c.mainPage(1)]);wait.resolve(c.page('A1'));await tasks();return [p.pdfPage?.key??null,v.rendered.length]},[null,0],['A1',0])
 await test('main loaded detail callback cannot render a superseded detail view',async c=>{const p=c.mainPage(1);p.pdfPage=c.page('A1');const old={id:1,pageView:p,pdfPage:p.pdfPage},v=new c.Main(c.doc(1,n=>Promise.resolve(c.page('A1'))),[p]);p.detailView=old;v.visible=old;v.forceRendering();p.detailView={id:1,pageView:p,pdfPage:p.pdfPage};await tasks();return v.rendered.length},0,1)
 await test('external drag reset rejects old drop and accepts a fresh new-document drop',async c=>{const f=c.fixture(true),d=()=>c.doc(2,n=>Promise.resolve(c.page('X'+n)));f.view.setDocument(d());await tasks();const file={type:'application/pdf',bytes:async()=>new Uint8Array([1,2,3])},dataTransfer={items:[{kind:'file',type:'application/pdf'}],files:[file]};f.container.emit('dragenter',{dataTransfer});const dragging=f.container.classList.contains('isDraggingFile');f.view.setDocument(d());await tasks();const reset=f.container.classList.contains('isDraggingFile');f.container.emit('drop',{dataTransfer});await tasks();const stale=f.events.filter(x=>x==='saveandload').length;f.container.emit('dragenter',{dataTransfer});f.container.emit('drop',{dataTransfer});await tasks();return [dragging,reset,stale,f.events.filter(x=>x==='saveandload').length]},[true,false,0,1],[true,true,1,2])
 await test('drop accepted before asynchronous file read cannot merge into replaced document',async c=>{const f=c.fixture(true),d=()=>c.doc(2,n=>Promise.resolve(c.page('X'+n))),bytes=deferred();f.view.setDocument(d());await tasks();const file={type:'application/pdf',bytes:()=>bytes.promise},dataTransfer={items:[{kind:'file',type:'application/pdf'}],files:[file]};f.container.emit('dragenter',{dataTransfer});f.container.emit('drop',{dataTransfer});f.view.setDocument(d());await tasks();bytes.resolve(new Uint8Array([1,2,3]));await tasks();return f.events.filter(x=>x==='saveandload').length},0,1)
 await test('pre-threshold pointer controller reset removes global drag suppression; next gesture still releases normally',async c=>{const f=c.fixture(false,true),d=()=>c.doc(2,n=>Promise.resolve(c.page('X'+n)));f.view.setDocument(d());await tasks();const down=()=>f.container.emit('pointerdown',{target:f.view.getThumbnail(0).imageContainer,clientX:0,clientY:0,button:0,pointerId:1,layerX:0,layerY:0});down();const before=c.mockWindow.listenerCount('dragstart');f.view.setDocument(d());await tasks();const after=c.mockWindow.listenerCount('dragstart');down();const fresh=c.mockWindow.listenerCount('dragstart');c.mockWindow.emit('pointerup',{pointerId:1});return [before,after,fresh,c.mockWindow.listenerCount('dragstart')]},[1,0,1,0],[1,1,2,0])
 console.log('SCROLL2 TOTAL '+passed+' pass 0 fail; '+baselineDefects+' reproduced baseline defects/avoidable duplicate work cases')
})().catch(error=>{console.error(error);process.exitCode=1})
