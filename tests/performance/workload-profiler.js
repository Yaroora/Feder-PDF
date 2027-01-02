// TEST only. Measures native trusted wheel scroll in viewer and thumbnail sidebar.
(()=>{
 const app=PDFViewerApplication,v=app.pdfViewer
 const m=window.ww={active:false,target:null,frames:[],scroll:[],long:[],started:0,initial:0}
 window.zp={active:false}
 let last=performance.now()
 function frame(t){if(m.active)m.frames.push(Math.max(0,t-last));last=t;requestAnimationFrame(frame)}
 requestAnimationFrame(frame)
 const observer=new PerformanceObserver(list=>{if(m.active)for(const e of list.getEntries())m.long.push(e.duration)})
 try{observer.observe({type:'longtask'})}catch{}
 function scroll(){if(m.active)m.scroll.push({t:performance.now(),top:m.target.scrollTop})}
 function sidebarScroller(){
  for(let n=document.getElementById('thumbnailsView');n&&n.id!=='outerContainer';n=n.parentElement){
   const css=getComputedStyle(n)
   if(n.clientHeight>0&&n.scrollHeight>n.clientHeight+10&&/auto|scroll/.test(css.overflowY))return n
  }
  throw Error('Visible thumbnail scroll container unavailable')
 }
 const snapshot=()=>({
   target:m.target.id||m.target.className,top:m.target.scrollTop,maxTop:m.target.scrollHeight-m.target.clientHeight,
   targetClient:[m.target.clientWidth,m.target.clientHeight],targetScrollSize:[m.target.scrollWidth,m.target.scrollHeight],
   targetRect:(()=>{const r=m.target.getBoundingClientRect();return [r.left,r.top,r.width,r.height]})(),targetConnected:m.target.isConnected,targetRects:m.target.getClientRects().length,
   pages:v.pagesCount,currentPage:v.currentPageNumber,scale:v.currentScale,rotation:v.pagesRotation,
   visible:[...v._getVisiblePages().views].map(p=>({id:p.id,state:p.view.renderingState})),
   canvases:document.querySelectorAll('canvas').length,canvasPixels:[...document.querySelectorAll('canvas')].reduce((a,c)=>a+c.width*c.height,0),
   thumbnailNodes:document.getElementById('thumbnailsView')?.childElementCount??0,
   thumbnailCanvas:document.querySelectorAll('#thumbnailsView canvas').length,
   thumbnailImages:[...document.querySelectorAll('#thumbnailsView img')].filter(i=>i.complete&&i.naturalWidth>0).length,
   domNodes:document.querySelectorAll('*').length,viewport:[innerWidth,innerHeight],visibility:document.visibilityState
 })
 function stats(a){const s=a.slice().sort((x,y)=>x-y);return {n:s.length,p50:s[Math.floor(s.length*.5)]??null,p95:s[Math.min(s.length-1,Math.floor(s.length*.95))]??null,max:s.at(-1)??null,total:s.reduce((x,y)=>x+y,0)}}
 window.wwPrepare=kind=>{
  if(m.active)throw Error('Previous scroll probe not stopped')
  if(m.target)m.target.removeEventListener('scroll',scroll)
  m.target=kind==='sidebar'?sidebarScroller():v.container
  if(kind==='sidebar')m.target.scrollTop=Math.floor((m.target.scrollHeight-m.target.clientHeight)/2)
  m.target.addEventListener('scroll',scroll,{passive:true})
  return snapshot()
 }
 window.wwBegin=()=>{
  if(!m.target||document.visibilityState!=='visible')throw Error('Missing visible scroll target')
  const r=m.target.getBoundingClientRect()
  const x=(Math.max(0,r.left)+Math.min(innerWidth,r.right))/2,y=(Math.max(0,r.top)+Math.min(innerHeight,r.bottom))/2
  if(!Number.isFinite(x)||!Number.isFinite(y)||r.width<=0||r.height<=0)throw Error('Bad scroll origin')
  m.frames=[];m.long=[];m.scroll=[];last=performance.now();m.started=last;m.initial=m.target.scrollTop;m.active=true
  zp.active=true;zpDelivered.length=0
  return {x,y,initial:snapshot()}
 }
 window.wwFinish=(stop=true)=>{
  for(const e of observer.takeRecords())m.long.push(e.duration)
  if(stop){m.active=false;zp.active=false}
  const top=m.target.scrollTop
  return {duration:performance.now()-m.started,frames:stats(m.frames),framesOver50:m.frames.filter(x=>x>50).length,longTasks:stats(m.long),
   scrollEvents:m.scroll.length,scrollDelta:top-m.initial,scrollDistance:m.scroll.reduce((sum,x,i)=>sum+Math.abs(x.top-(i?m.scroll[i-1].top:m.initial)),0),
   wheelSignedDelta:zpDelivered.reduce((s,e)=>s+e.delta,0),wheelAbsoluteDelta:zpDelivered.reduce((s,e)=>s+Math.abs(e.delta),0),
   deliveredWheels:zpDelivered.length,trustedWheels:zpDelivered.filter(e=>e.trusted).length,final:snapshot(),errors:window.errors}
 }
 window.wwQuiet=()=>m.scroll.length>0&&performance.now()-m.scroll.at(-1).t>250
 return true
})()
