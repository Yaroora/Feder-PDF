const FEDER_VERSION='5.11.1'
let members=[]
const typing=t=>!!t?.closest?.('input,textarea,select,[contenteditable=true],[role=textbox]')
// The custom toolbar must activate on real keyboard events before PDF/document
// handlers see them. A keyup may arrive on a popover after focus has moved.
let fedActivationKey=null
window.addEventListener('federactivation',event=>{
 if(event.detail?.key!==fedActivationKey)return
 if(event.detail.release)fedActivationKey=null
 event.preventDefault()
})
window.addEventListener('keydown',e=>{
 const b=e.target.closest?.('#fed button')
 if(!b||document.activeElement!==b||b.disabled||e.defaultPrevented||e.isComposing||
    e.ctrlKey||e.altKey||e.metaKey||e.shiftKey||!['Enter',' '].includes(e.key)||document.querySelector('dialog[open]'))return
 e.preventDefault();e.stopImmediatePropagation()
 if(!e.repeat){fedActivationKey=e.key;b.click()}
},true)
window.addEventListener('keyup',e=>{
 if(e.key!==fedActivationKey)return
 fedActivationKey=null;e.preventDefault();e.stopImmediatePropagation()
},true)
window.addEventListener('blur',()=>fedActivationKey=null)
// Keep an explicitly focused error detail usable without invoking PDF shortcuts.
let saveErrorActivationKey=null
window.addEventListener('federactivation',e=>{
 if(e.detail?.key!==saveErrorActivationKey)return
 if(e.detail.release)saveErrorActivationKey=null
 e.preventDefault()
})
window.addEventListener('keydown',e=>{
 if(!e.target.closest?.('#federSaveError'))return
 e.stopImmediatePropagation()
 const b=e.target.closest('button')
 if(b&&!e.isComposing&&!e.ctrlKey&&!e.altKey&&!e.metaKey&&!e.shiftKey&&['Enter',' '].includes(e.key)){
  e.preventDefault()
  if(!e.repeat){saveErrorActivationKey=e.key;b.click()}
 }
},true)
window.addEventListener('keyup',e=>{
 if(e.key===saveErrorActivationKey){saveErrorActivationKey=null;e.preventDefault();e.stopImmediatePropagation()}
 else if(e.target.closest?.('#federSaveError'))e.stopImmediatePropagation()
},true)
window.addEventListener('blur',()=>saveErrorActivationKey=null)
window.addEventListener('keydown',e=>{
 if(typing(e.target)){
  if(e.ctrlKey&&['s','p'].includes(e.key.toLowerCase())||e.key==='Escape'||e.key==='Enter'&&e.target.tagName==='INPUT')return
  if(e.target.closest('.freeTextEditor')&&(e.key==='Delete'||e.key==='Backspace'||e.ctrlKey||e.metaKey)){
   e.stopImmediatePropagation()
   if((e.ctrlKey||e.metaKey)&&['g','t','w','o'].includes(e.key.toLowerCase()))e.preventDefault()
  }
  return
 }
 if(e.key==='Backspace'&&!document.querySelector('dialog[open]')){
  e.preventDefault();e.stopImmediatePropagation()
 }
},true)

window.addEventListener('keydown',e=>{
 if(!e.ctrlKey||e.altKey||typing(e.target)||document.querySelector('dialog[open]'))return
 const k=e.key.toLowerCase()
 const cmd=({g:'group',t:e.shiftKey?'reopen':'new',w:'close',tab:e.shiftKey?'prev':'next',pageup:'prev',pagedown:'next'})[k]||(/^[1-9]$/.test(k)?k:null)
 if(cmd){e.preventDefault();e.stopImmediatePropagation();chrome.webview.postMessage('tab:'+cmd)}
},true)
import icons from './icons.js'
import {createWheelZoomQueue,createPinchZoomQueue} from './feder-wheel-queue.mjs'
import './feder-modal-ui.js'
import './feder-update-ui.js'
for(const href of ['./feder-modal-ui.css','./feder-update-ui.css']){const css=document.createElement('link');css.rel='stylesheet';css.href=href;document.head.append(css)}
import {t as tr,locale as federLocale,init as initFederLocale} from './feder-i18n.js'
const $=id=>document.getElementById(id), app=window.PDFViewerApplication
const bar=document.createElement('header')
bar.id='fed'
bar.innerHTML=`<strong><svg width="25" height="25" viewBox="0 0 24 24"><path fill="#74efbf" d="M2 22 6 10 22 2 16 16 2 22Z"/><path stroke="#123738" stroke-width="1.6" d="M2 22 13 11"/><circle cx="13" cy="11" r="2" fill="#123738"/></svg>Feder</strong>
`
document.body.prepend(bar)
const home=document.createElement('section')
home.id='welcome'
$('mainContainer').append(home)
document.body.classList.add('start')
const toast=document.createElement('aside')
toast.id='notice';document.body.append(toast)
let timer
function tell(t){toast.textContent=t;toast.hidden=false;clearTimeout(timer);timer=setTimeout(()=>toast.hidden=true,3500)}
toast.hidden=true
let saveErrorOwner=null,saveErrorCard=null
function clearSaveError(owner,restoreFocus=true){
 if(!saveErrorCard||owner!==saveErrorOwner)return
 saveErrorOwner=null
 // Remove the path from the DOM once dismissed, saved, or replaced.
 const old=saveErrorCard,focused=old.contains(document.activeElement)
 const previous=old.returnFocus
 if(toast.hidden&&toast.textContent===old.querySelector('textarea').value)toast.textContent=''
 saveErrorCard=null;old.remove()
 if(restoreFocus&&focused&&previous?.isConnected&&!previous.closest('dialog,[inert]')&&!document.querySelector('dialog[open]')){
  try{previous.focus({preventScroll:true})}catch{}
 }
}
function showSaveError(owner,message){
 if(!owner||owner!==app.pdfDocument)return false
 if(saveErrorCard&&saveErrorOwner!==owner)clearSaveError(saveErrorOwner)
 if(!saveErrorCard){
  const card=document.createElement('aside')
  card.id='federSaveError';card.setAttribute('aria-labelledby','federSaveErrorTitle')
  const heading=document.createElement('h2')
  heading.id='federSaveErrorTitle';heading.setAttribute('role','alert');heading.textContent=tr('Speichern fehlgeschlagen')
  const detail=document.createElement('textarea')
  detail.id='federSaveErrorDetail';detail.readOnly=true;detail.rows=4
  detail.setAttribute('aria-label',tr('Speichern fehlgeschlagen'))
  const actions=document.createElement('footer')
  const copy=document.createElement('button'),close=document.createElement('button')
  copy.type=close.type='button';copy.id='federSaveErrorCopy';close.id='federSaveErrorClose'
  copy.textContent=tr('Kopieren');close.textContent=tr('Schliessen')
  copy.onclick=async()=>{
   const value=detail.value
   try{
    await navigator.clipboard.writeText(value)
    if(saveErrorCard===card&&detail.value===value)copy.textContent=tr('Kopiert')
   }catch{
    if(saveErrorCard===card&&detail.value===value){
     detail.focus({preventScroll:true});detail.select();copy.textContent=tr('Mit Strg+C kopieren')
    }
   }
  }
  close.onclick=()=>clearSaveError(saveErrorOwner)
  card.addEventListener('focusin',e=>{
   const previous=e.relatedTarget
   if(previous?.isConnected&&!card.contains(previous)&&previous!==document.body&&!previous.closest('dialog,[inert]'))card.returnFocus=previous
  })
  actions.append(copy,close);card.append(heading,detail,actions)
  saveErrorCard=card;document.body.append(card)
 }
 saveErrorOwner=owner
 saveErrorCard.querySelector('textarea').value=message
 saveErrorCard.querySelector('#federSaveErrorCopy').textContent=tr('Kopieren')
 return true
}
await app.initializedPromise
const send=m=>chrome.webview.postMessage(m),ui=()=>app.pdfViewer?._layerProperties?.annotationEditorUIManager
const button=(id,name,label,tip=label)=>'<button id="'+id+'" title="'+tip+'" aria-label="'+tip+'">'+icons[name]+(label?'<span>'+label+'</span>':'')+'</button>'
bar.insertAdjacentHTML('beforeend',[
 button('open','folder-open','Öffnen','PDF öffnen (Strg+O)'),'<i></i>',
 button('undo','undo-2','','Rückgängig'),button('redo','redo-2','','Wiederholen'),'<i></i>',
 button('mouse','mouse','','Mausmodus (Esc)'),button('pen','pen-line','Stift'),button('mark','highlighter','Marker'),button('palette','chevron-down','','Farbe und Stärke'),
 button('rub','eraser','Radierer'),button('rule','ruler','Lineal'),button('textTool','type','Text'),button('shapes','shapes','Formen'),button('cut','scissors','Schneider'),
 button('sign','signature','','Unterschrift'),button('rotate','rotate-cw','','Drehen (Umschalt für Gegenrichtung)'),
 '<span class="space"></span><small id="status"></small>',button('history','history','','Versionsverlauf'),button('prefs','settings-2','','Einstellungen'),
 button('write','save','Speichern','Original speichern (Strg+S)')].join(''))
$('write').className='mint'
$('write').insertAdjacentHTML('afterbegin',icons.check)
$('palette').insertAdjacentHTML('afterbegin','<b></b>')
const panel=document.createElement('div');panel.id='tools';panel.hidden=true;panel.tabIndex=-1;document.body.append(panel)
for(const id of ['palette','history']){$(id).setAttribute('aria-controls','tools');$(id).setAttribute('aria-expanded','false')}
const colors=['#15191e','#677383','#b7c2ca','#ffffff','#dd293e','#fa7919','#ffdf32','#915026','#34bd53','#087243','#13c9c4','#188be6','#2549ce','#7834ce','#ce38bc','#ff88ac']
const names='Schwarz Grau Silber Weiß Rot Orange Gelb Braun Grün Dunkelgrün Türkis Hellblau Blau Violett Magenta Rosa'.split(' ')
const pastels=['#fff000','#d7ff15','#73ff24','#19ef85','#ff912e','#ff605b','#ff53bd','#ff9ed8','#04e6b9','#00dbe9','#36bcff','#779aff','#a47aff','#d879ff','#ffbf19','#b5c5d1']
const pastelNames='Zitrone Limette Apfel Minze Orange Koralle Gelb Aprikose Türkis Cyan Himmelblau Kornblume Lavendel Flieder Pink Rosa'.split(' ')
const pens=()=>tool==='mark'?pastels:colors
const viewer=$('viewerContainer')
const loader=document.createElement('div')
loader.id='federLoad';loader.hidden=true;loader.setAttribute('role','status')
loader.textContent='PDF wird geladen …';viewer.parentElement.append(loader)
let loadGeneration=0
function loading(start){
 loadGeneration++
 loader.hidden=!start
}
function pageReady(){
 const token=loadGeneration
 if(loader.hidden||!app.pdfDocument)return
 requestAnimationFrame(()=>{
  if(token!==loadGeneration)return
  const v=app.pdfViewer,p=v?.getPageView(v.currentPageNumber-1)
  if(p?.renderingState===3&&p.div.querySelector('canvas,.xfaLayer'))loading(false)
 })
}
for(const name of ['pagerendered','pagesloaded','updateviewarea'])app.eventBus.on(name,()=>{if(!loader.hidden)pageReady()})
// Ordinary Ctrl-wheel input is evaluated in order, but laid out once per frame.
// A changed pointer origin is flushed first so each anchor keeps its meaning.
// Both wheel sources share geometry and gesture guards, including width changes.
const zoomSnapshot=()=>{const v=app.pdfViewer;return {
 doc:app.pdfDocument,scale:v?.currentScale,rotation:v?.pagesRotation,mode:v?.scrollMode,
 page:v?.scrollMode===3?v.currentPageNumber:null,
 left:viewer.scrollLeft,top:viewer.scrollTop,
 allowed:!!app.pdfDocument&&!v.isInPresentationMode&&
  document.visibilityState!=='hidden'&&!app.overlayManager.active&&
  !active&&!cutting&&!objectDrag&&!batchBusy&&!multiDrag&&!textMove&&!textWidthDrag}}
const zoomBatchOptions={
 snapshot:zoomSnapshot,apply:(factor,origin)=>app.updateZoom(null,factor,origin),
 requestFrame:callback=>requestAnimationFrame(callback),cancelFrame:id=>cancelAnimationFrame(id)
}
const wheelZoom=createWheelZoomQueue(zoomBatchOptions)
const pinchZoom=createPinchZoomQueue(zoomBatchOptions)
app.federWheelZoom=(ticks,origin)=>{pinchZoom.flush();wheelZoom.push(ticks,origin)}
// A pointerdown was already hit-tested: never move its page during capture.
// New editing gestures cancel only the still-unpainted wheel remainder.
window.addEventListener('pointerdown',()=>{wheelZoom.cancel();pinchZoom.cancel()},true)
window.addEventListener('keydown',()=>{wheelZoom.flush();pinchZoom.flush()},true)
window.addEventListener('wheel',e=>{if(!e.ctrlKey&&!e.metaKey){wheelZoom.flush();pinchZoom.flush()}},true)
window.addEventListener('blur',()=>{wheelZoom.cancel();pinchZoom.cancel()})
document.addEventListener('visibilitychange',()=>{if(document.hidden){wheelZoom.cancel();pinchZoom.cancel()}})
// Native Windows precision touchpads send small Ctrl-wheel deltas, even during momentum scrolling.
let physicalCtrl=false
window.addEventListener('keydown',e=>{if(e.key==='Control')physicalCtrl=true},true)
window.addEventListener('keyup',e=>{if(e.key==='Control')physicalCtrl=false},true)
window.addEventListener('blur',()=>{physicalCtrl=false})
window.addEventListener('wheel',e=>{
 if((!viewer.contains(e.target)&&!e.target.closest?.('#multiBox,#objectBox'))||!e.ctrlKey||e.deltaMode!==0||physicalCtrl||Math.abs(e.deltaY)>=100||!app.pdfDocument||!e.deltaY)return
 wheelZoom.flush()
 e.preventDefault();e.stopImmediatePropagation()
 pinchZoom.push(-e.deltaY/100,[e.clientX,e.clientY])
},{capture:true,passive:false})

// A release outside the WebView may omit pointerup. Only an actual
// non-touch hover/released capture for the same pointer can clear this gate.
function clearReleasedPagePointer(e){
 if(e.isTrusted&&active===e.pointerId&&(e.pointerType==='mouse'||e.pointerType==='pen')&&e.buttons===0&&!(e.pressure>0))active=0
}
function installPageGestures(){
 const contacts=new Map(),pens=new Set()
 let base=null,frame=0,coast=0,guard=0,velocity=0,moved=false
 const blockEvent=e=>{e.stopImmediatePropagation();if(e.cancelable)e.preventDefault()}
 const inPage=e=>viewer.contains(e.target)||!!e.target.closest?.('#multiBox,#objectBox')
 function halt(){
  cancelAnimationFrame(frame);cancelAnimationFrame(coast)
  frame=coast=velocity=0
 }
 function reset(){
  halt();base=null;moved=false
  app.touchPinchEndCallback()
 }
 function reject(){
  for(const p of contacts.values())p.ignore=true
  reset()
 }
 function clear(){
  reset();contacts.clear();pens.clear();guard=0
 }
 function position(){
  const pts=[...contacts.values()].filter(p=>!p.ignore)
  if(!pts.length||pts.length>2)return null
  const [a,b=a]=pts
  return {x:(a.x+b.x)/2,y:(a.y+b.y)/2,d:pts.length===1?0:Math.hypot(a.x-b.x,a.y-b.y),t:performance.now()}
 }
 function draw(){
  frame=0
  const next=position()
  if(!next||!base||!app.pdfDocument||pens.size)return
  const dx=next.x-base.x,dy=next.y-base.y
  if(!moved&&Math.max(Math.hypot(dx,dy),Math.abs(next.d-base.d))<5)return
  moved=true
  if(next.d>=24&&base.d>=24&&Math.abs(next.d-base.d)>=1){
   app.touchPinchCallback([base.x,base.y],base.d,next.d,dx,dy)
  }else{
   app.touchPanCallback(dx,dy)
   if(!next.d&&dy)velocity=.35*velocity+.65*dy/Math.max(10,next.t-base.t)
   if(next.d>=24&&base.d>=24)next.d=base.d
  }
  base=next
 }
 function glide(speed){
  let last=performance.now(),v=Math.max(-2.7,Math.min(2.7,speed))
  function step(t){
   const dt=Math.max(0,Math.min(34,t-last));last=t
   v*=Math.exp(-dt/175)
   if(Math.abs(v)<.06||pens.size||!app.pdfDocument)return
   app.touchPanCallback(0,v*dt);coast=requestAnimationFrame(step)
  }
  coast=requestAnimationFrame(step)
 }
 function handle(e){
  const id=e.pointerId,down=e.type==='pointerdown',move=e.type==='pointermove'
  if(e.pointerType!=='touch'){
   if(move)clearReleasedPagePointer(e)
   if(down)halt()
   if(e.pointerType==='pen'){
    if(down){pens.add(id);reject()}
    else if(!move&&pens.delete(id))guard=performance.now()+180
   }
   return
  }
  if(!contacts.has(id)&&!inPage(e))return
  blockEvent(e)
  const large=Math.max(e.width,e.height)>44
  if(down){
   reset()
   if(e.isTrusted&&viewer.hasPointerCapture(id)===false)viewer.setPointerCapture(id)
   if(contacts.size)for(const other of contacts.values())other.swipe=false
   const swipe=!contacts.size&&app.pdfViewer?.scrollMode===3
   contacts.set(id,{swipe,startY:e.clientY,startX:e.clientX,top:viewer.scrollTop<=18,bottom:viewer.scrollTop+viewer.clientHeight>=viewer.scrollHeight-18,x:e.clientX,y:e.clientY,ignore:large||pens.size>0||performance.now()<guard})
   if(contacts.size>2)reject()
   base=position()
   return
  }
  const p=contacts.get(id)
  if(!p)return
  if(move){
   if(p.ignore)return
   if(large){p.ignore=true;reset();base=position();return}
   p.x=e.clientX;p.y=e.clientY
   if(!frame)frame=requestAnimationFrame(draw)
   return
  }
  if(frame){cancelAnimationFrame(frame);draw()}
  const speed=e.type==='pointerup'&&contacts.size===1&&!p.ignore&&base&&!base.d&&performance.now()-base.t<60?velocity:0
  contacts.delete(id);reset();base=position()
  const dy=p.y-p.startY
  if(p.swipe&&!p.ignore&&e.type==='pointerup'&&Math.abs(dy)>Math.max(75,Math.abs(p.x-p.startX))&&app.pdfViewer.scrollMode===3){
   if(dy<0&&p.bottom){app.pdfViewer.nextPage();return}
   if(dy>0&&p.top){app.pdfViewer.previousPage();return}
  }
  if(Math.abs(speed)>.25)glide(speed)
 }
 for(const type of ['pointerdown','pointermove','pointerup','pointercancel']){
  window.addEventListener(type,handle,{capture:true,passive:false})
 }
 // Stop the second (TouchEvent) stream from also activating PDF.js zoom or a synthetic mouse click.
 for(const type of ['touchstart','touchmove','touchend','touchcancel','click','dblclick','contextmenu']){
  window.addEventListener(type,e=>{
   if(inPage(e)&&(type.startsWith('touch')||e.pointerType==='touch'||e.sourceCapabilities?.firesTouchEvents))blockEvent(e)
  },{capture:true,passive:false})
 }
 window.addEventListener('wheel',halt,true)
 window.addEventListener('blur',clear)
 document.addEventListener('visibilitychange',clear)
 return clear
}
const clearPageGestures=installPageGestures()


const preferredColor=()=>colors.includes(localStorage.textColor)?localStorage.textColor:colors[11]
window.federTextColor=preferredColor
// Preferences are independent of the document. A missing/corrupt palette must
// not prevent the viewer from starting, and one invalid field must not discard
// the other valid settings.
function loadPenParams(raw){
 let data
 try{data=JSON.parse(raw||'null')}catch{}
 const read=(id,limit,min,max,index,width)=>{
  const pair=data?.[id],n=Array.isArray(pair)?pair[0]:null,w=Array.isArray(pair)?pair[1]:null
  return [Number.isInteger(n)&&n>=0&&n<limit?n:index,Number.isFinite(w)&&w>=min&&w<=max?w:width]
 }
 return {pen:read('pen',colors.length,1,8,0,2),mark:read('mark',pastels.length,8,24,6,12)}
}
const params=loadPenParams(localStorage.federPens)
let tool='pen',erase=false,rubId=null,dirty=false,rev=0,busy=false,autosave=localStorage.federAuto!=='off',delay,again=false,queuedCopy=false,closing=false,blobFile,docName,job,active=0,cutting=false
const ink=()=>app.pdfViewer?.annotationEditorMode===15,marker=()=>app.pdfViewer?.annotationEditorMode===9
let lastSaved=0,autoDue=0,composingText=false
function autoSaveBlocked(){
 return !!(restorePending||active||cutting||objectDrag||batchBusy||multiDrag||textMove||textWidthDrag||textGesture||
   straight||moveGuide||ctrlPress||marquee||draft||eraserSession||rubId!==null||busy||composingText||document.querySelector('dialog[open]')||ui()?.federHasPendingImage||
   focusEditor?.isInEditMode()&&focusEditor.isEmpty()&&(
    !!focusEditor.annotationElementId||app.pdfDocument?.annotationStorage.has(focusEditor.id)||
    app.pdfThumbnailViewer?.hasStructuralChanges()))
}
let lastStatus=null
const statusDateFormat=new Intl.DateTimeFormat(federLocale,{dateStyle:'short',timeStyle:'medium'}),statusTimeFormat=new Intl.DateTimeFormat(federLocale,{hour:'2-digit',minute:'2-digit'})
function status(t){
 const detail=localStorage.federSaveDetail,key=[t,dirty,lastSaved,autosave,detail]
 if(lastStatus&&key.every((v,i)=>v===lastStatus[i]))return
 const el=$('status'),failed=t==='Fehler',pending=t==='Speichern …',clean=!dirty&&lastSaved&&!failed&&!pending
 const date=lastSaved?statusDateFormat.format(lastSaved):''
 el.dataset.state=failed?'error':pending?'busy':dirty?'dirty':clean?'saved':'idle'
 const label=document.createElement('span')
 label.textContent=tr(clean?'Gespeichert':t==='Geändert'?'Nicht gespeichert':t==='Auto aktiv'?'Autospeichern an':t==='Auto aus'?'Autospeichern aus':t)
 el.replaceChildren(label)
 if(clean){
  const stamp=document.createElement('time');stamp.dateTime=new Date(lastSaved).toISOString()
  stamp.textContent=detail==='date'?date:statusTimeFormat.format(lastSaved)
  el.append(stamp)
 }
 // Compose complete translated sentences, rather than asking the DOM
 // observer to infer a language from a compound German tooltip.
 el.title=(label.textContent?label.textContent+'. ':'')+(date?tr('Zuletzt gespeichert am {0}.').replace('{0}',date)+' ':'')+tr(autosave?'Autospeichern ist aktiviert.':'Autospeichern ist deaktiviert.')
 $('write').title=tr('Original speichern (Strg+S)')+'. '+el.title
 lastStatus=key
}
function changed(){
 if($('write').classList.contains('savedNow')){$('write').classList.remove('savedNow');$('write').querySelector('span').textContent='Speichern'}
 if(!app.pdfDocument)return
 if(!cutting)cutRedo=null
 if(!dirty){dirty=true;queueMicrotask(()=>app.setTitle())}
 rev++;status('Geändert');schedule()
}
function schedule(){
 clearTimeout(delay)
 if(!autosave||!fileOriginalReady()||!window.federDirty(false)){autoDue=0;return}
 const wait=1000*Number(localStorage.saveDelay||3)
 autoDue||=Date.now()+wait
 delay=setTimeout(()=>{
  if(autoSaveBlocked()){autoDue=0;schedule();return}
  autoDue=0;save(false,false,true)
 },Math.max(100,autoDue-Date.now()))
}
window.federModified=changed
function finishEdit(){
 const ed=document.activeElement?.closest?.('.freeTextEditor')?.federEditor||focusEditor
 if(ed?.isInEditMode()&&ed.div.isConnected&&!ed.isEmpty())ed.commit()
 ui()?.endCurrentEditing()
}
// An IME candidate is not final text. Host close checks and Save must not
// commit the draft until compositionend (normal focus behavior remains intact).
window.federDirty=(commit=true)=>{if(commit&&!composingText)finishEdit();return !!(composingText||dirty||app.pdfThumbnailViewer?.hasStructuralChanges()||app._mergedDocumentNeedsSaving)}
app.eventBus.on('pagesedited',e=>{
 if(['move','paste','delete','cut','cancelDelete'].includes(e.type)){
  rev++;status(window.federDirty(false)?'Geändert':'Gespeichert');schedule()
 }
})
app.eventBus.on('documentinit',()=>{if(app._mergedDocumentNeedsSaving){rev++;status('Geändert');schedule()}})
window.addEventListener('drop',e=>{
 if(!e.target.closest?.('#viewerContainer,#landing,body.start #welcome')||cutting)return
 const files=Array.from(e.dataTransfer.files).filter(f=>/\.pdf$/i.test(f.name))
 if(files.length){e.preventDefault();e.stopImmediatePropagation();chrome.webview.postMessageWithAdditionalObjects('batch',files)}
},true)
const taggedFileLoads=globalThis.FEDER_FILE_TOKENS===true,taggedFileOwner=globalThis.FEDER_FILE_OWNER_TOKENS===true
const pendingFileLoads=new Map(),maxPendingFileLoads=16
let activeFileUrl=null,fileOpenGeneration=0,activeFileGeneration=0,fileOpenPending=null,activeFileTicket=null,fileResetGeneration=-1
function fileOriginalReady(){return fileOpenPending===null&&activeFileGeneration===fileOpenGeneration}
function abandonFileAssociation(){
 activeFileGeneration=null
 if(fileResetGeneration===fileOpenGeneration)return
 fileResetGeneration=fileOpenGeneration
 // Native association is exact-ticket scoped on current Windows; the
 // older Mac host still receives its untagged reset message.
 try{send(taggedFileOwner&&activeFileTicket?'reset:'+activeFileTicket:'reset')}catch{}
}
window.federFile=f=>{
 if(!f)return
 if(!taggedFileLoads){
  // Older hosts (including the Mac beta) still use the untagged protocol.
  const previous=blobFile;blobFile=f
  try{chrome.webview.postMessageWithAdditionalObjects('file',[f])}catch(e){blobFile=previous;tell(e.message)}
  return
 }
 if(pendingFileLoads.size>=maxPendingFileLoads){tell(tr('Zu viele PDF-Öffnungen laufen bereits. Bitte erneut versuchen.'));return}
 const ticket=crypto.randomUUID()
 if(pendingFileLoads.has(ticket)){tell(tr('Zu viele PDF-Öffnungen laufen bereits. Bitte erneut versuchen.'));return}
 pendingFileLoads.set(ticket,f)
 try{chrome.webview.postMessageWithAdditionalObjects('file:'+ticket,[f])}catch(e){pendingFileLoads.delete(ticket);tell(e.message)}
}
function takePendingFile(ticket){
 if(!taggedFileLoads){const f=blobFile;blobFile=null;return f}
 if(typeof ticket!=='string')return null
 const f=pendingFileLoads.get(ticket);pendingFileLoads.delete(ticket);return f
}
function releasePendingFile(ticket){
 if(!taggedFileLoads){blobFile=null;return true}
 return typeof ticket==='string'&&pendingFileLoads.delete(ticket)
}
function releaseActiveFileUrl(){
 if(activeFileUrl){URL.revokeObjectURL(activeFileUrl);activeFileUrl=null}
}
async function openFederFile(f,ticket){
 const generation=++fileOpenGeneration,previous=activeFileUrl
 fileOpenPending=generation;activeFileTicket=typeof ticket==='string'?ticket:null
 clearTimeout(delay);autoDue=0
 let url=null
 try{
  url=URL.createObjectURL(f)
  abortCutForFileOpen()
  await app.open({url,originalUrl:encodeURIComponent(f.name)})
  if(generation!==fileOpenGeneration){URL.revokeObjectURL(url);return false}
  if(!app.pdfDocument)throw Error(tr('Datei noch nicht bereit.'))
  // Keep the current Blob URL live for any lazy range reads. Only retire the
  // previous document's URL after the replacement has successfully opened.
  activeFileUrl=url;activeFileGeneration=generation
  // Genuine File replacement must never inherit another PDF's crop bytes.
  cutUndo=cutRedo=null
  if(saveErrorOwner&&saveErrorOwner!==app.pdfDocument)clearSaveError(saveErrorOwner,false)
  if(previous&&previous!==url)URL.revokeObjectURL(previous)
  return true
 }catch(e){
  if(url)URL.revokeObjectURL(url)
  if(generation!==fileOpenGeneration)return false
  abandonFileAssociation()
  throw e
 }finally{if(fileOpenPending===generation)fileOpenPending=null}
}
$('open').onclick=()=>send('open')
app.eventBus.on('documenterror',e=>{loading(false);if(saveErrorOwner&&saveErrorOwner!==app.pdfDocument)clearSaveError(saveErrorOwner,false);tell(e.message);document.body.classList.add('start');abandonFileAssociation()})
app.eventBus.on('pagesinit',()=>{document.body.classList.remove('start');state()})
const original=async(live=false)=>{
 if(ui()?.federHasPendingImage)throw Error(tr('Das Bild wird noch geladen. Bitte warte kurz.'))
 if(!live)finishEdit()
 const unmeasured=ui()?.federUnmeasuredTextPages?.()||[]
 if(unmeasured.length)throw Error('Textfeldabmessungen noch nicht bereit. Bitte Seite '+unmeasured.join(', ')+' öffnen und erneut speichern. Änderungen bleiben offen.')
 const doc=app.pdfDocument
 if(app.pdfThumbnailViewer?.hasStructuralChanges()){
  const {pageInfos,copyLevels}=app.pdfThumbnailViewer.getStructuralChanges()
  const data=await doc.extractPages(pageInfos,copyLevels)
  if(!data)throw Error('Seiten konnten nicht exportiert werden')
  return data
 }
 return doc.annotationStorage.size?doc.saveDocument():doc.getData()
}
let structureSaveLock=null,restorePending=null,saveIntentDoc=null,saveIntentGeneration=null,saveOwnerDoc=null,saveOwnerGeneration=null
function releaseStructureSave(){if(structureSaveLock!==null){document.body.inert=structureSaveLock;structureSaveLock=null}}
function clearSaveReceipt(job){if(job){clearTimeout(job.receiptTimer);job.receiptTimer=null}}
function awaitSaveReceipt(owner){
 const deadline=performance.now()+60000
 const retry=()=>{
  owner.receiptTimer=null
  if(job!==owner||owner.terminal||!owner.endSent)return
  if(!saveJobCurrent(owner)||performance.now()>=deadline){
   owner.terminal=true;fail(tr('Speicherbestätigung fehlt. Bitte erneut speichern.'));return
  }
  // Only repeat the terminal query. Data packets are never retransmitted.
  try{send('save:'+owner.ticket+':end')}catch{}
  owner.receiptTimer=setTimeout(retry,3000)
 }
 clearSaveReceipt(owner)
 owner.receiptTimer=setTimeout(retry,3000)
}
function sameSaveDocument(doc,generation){return doc===app.pdfDocument&&generation===fileOpenGeneration}
function saveJobCurrent(owner){return sameSaveDocument(owner.sourceDoc,owner.fileGeneration)&&fileOriginalReady()&&owner.fileTicket===activeFileTicket}
function currentSaveIntents(){return sameSaveDocument(saveIntentDoc,saveIntentGeneration)}
function resetSaveIntents(){saveIntentDoc=null;saveIntentGeneration=null;closing=false;again=false;queuedCopy=false}
function ownSaveIntents(doc,generation){if(saveIntentDoc!==doc||saveIntentGeneration!==generation){resetSaveIntents();saveIntentDoc=doc;saveIntentGeneration=generation}}
function settleObsoleteSave(owner,message,generation=saveOwnerGeneration){
 // Only this exact operation may release its receipt, busy state and lock.
 // The replacement might already have its own explicitly queued request.
 if(saveOwnerDoc!==owner||saveOwnerGeneration!==generation)return false
 releaseStructureSave();clearSaveReceipt(job);job=null;busy=false;saveOwnerDoc=null;saveOwnerGeneration=null
 if(!currentSaveIntents())resetSaveIntents()
 if(!sameSaveDocument(manualSaveDoc,manualSaveGeneration)){manualSave=false;manualSaveDoc=manualSaveGeneration=null}
 if(message)tell(message)
 if(app.pdfDocument&&currentSaveIntents())drainSaveRequests()
 else schedule()
 return true
}
function fail(message,owner=job?.sourceDoc??saveOwnerDoc,generation=job?.fileGeneration??saveOwnerGeneration){
 if(owner&&!sameSaveDocument(owner,generation)){if(!settleObsoleteSave(owner,message,generation))tell(message);return}
 releaseStructureSave();trace('Dateiaktion fehlgeschlagen');manualSave=false;manualSaveDoc=manualSaveGeneration=null;clearSaveReceipt(job);job=null;busy=false;saveOwnerDoc=saveOwnerGeneration=null;resetSaveIntents();status('Fehler')
 // Ordinary notices retain their original timer. A current save failure
 // needs a durable, selectable local message, not a disappearing toast.
 if(showSaveError(owner,String(message||tr('Speichern fehlgeschlagen')))){
  toast.textContent=message;toast.hidden=true;clearTimeout(timer)
 }else tell(message)
 clearTimeout(delay)
}
// Save Copy has its own queued intent. Never turn a copy request into an original write.
function drainSaveRequests(){
 if(!currentSaveIntents()){resetSaveIntents();schedule();return}
 if(!fileOriginalReady()){
  // Failed/pending association cannot drain an original write or close.
  if(queuedCopy&&fileOpenPending===null){queuedCopy=false;closing=false;again=false;void save(false,true);return}
  resetSaveIntents();schedule();return
 }
 if(again||closing&&window.federDirty(false)){again=false;void save();return}
 if(queuedCopy){queuedCopy=false;void save(false,true);return}
 if(closing){resetSaveIntents();send('close'+(taggedFileOwner?':'+activeFileTicket:''));return}
 resetSaveIntents();schedule()
}
async function save(close=false,copy=false,live=false){
 const sourceDoc=app.pdfDocument,sourceGeneration=fileOpenGeneration,sourceFileTicket=activeFileTicket
 if(!sourceDoc||restorePending)return
 // Native may already have accepted the replacement path while PDF.js
 // still presents the previous proxy. Never serialize it to that path.
 // After failure, a deliberate Save Copy may rescue the visible old PDF.
 if(fileOpenPending!==null||!copy&&!fileOriginalReady()){
  if(!live){manualSave=false;manualSaveDoc=manualSaveGeneration=null;tell(tr('Datei noch nicht bereit.'))}
  return
 }
 if(live&&autoSaveBlocked()){schedule();return}
 if(ui()?.federHasPendingImage){if(!busy&&manualSaveDoc===sourceDoc){manualSave=false;manualSaveDoc=null}tell(tr('Das Bild wird noch geladen. Bitte warte kurz.'));return}
 if(composingText){manualSave=false;manualSaveDoc=manualSaveGeneration=null;tell("Bitte die Bearbeitung zuerst abschließen.");return}
 if(batchBusy||multiDrag||textMove||textWidthDrag||objectDrag){tell("Bitte die Bearbeitung zuerst abschließen.");return}
 ownSaveIntents(sourceDoc,sourceGeneration)
 if(!copy&&!window.federDirty(!live)&&!busy){closing||=close===true;status('Gespeichert');savedFeedback();drainSaveRequests();return}
 closing||=close===true
 if(cutting){tell('Schneider zuerst abschließen');closing=false;return}
 if(busy){if(copy)queuedCopy=true;else again=true;return}
 busy=true;saveOwnerDoc=sourceDoc;saveOwnerGeneration=sourceGeneration;clearTimeout(delay)
 try{
  if(!live)finishEdit()
  else if(focusEditor?.isInEditMode())ui().addToAnnotationStorage(focusEditor)
  const at=rev,rebase=!copy&&!!app.pdfThumbnailViewer?.hasStructuralChanges()
  if(rebase){structureSaveLock=document.body.inert;document.body.inert=true}
  status('Speichern …')
  const bytes=await original(live)
  if(!sameSaveDocument(sourceDoc,sourceGeneration)||!copy&&(!fileOriginalReady()||sourceFileTicket!==activeFileTicket)){
   fail(tr('Speicherbestätigung fehlt. Bitte erneut speichern.'),sourceDoc,sourceGeneration);return
  }
  if(copy){
   app.downloadManager.download(bytes,'',docName,true)
   busy=false;saveOwnerDoc=saveOwnerGeneration=null;status(dirty?'Geändert':'');drainSaveRequests();return
  }
  if(taggedFileOwner&&!sourceFileTicket){fail(tr('Datei noch nicht bereit.'),sourceDoc,sourceGeneration);return}
  job={at,bytes,offset:0,sourceDoc,fileGeneration:sourceGeneration,fileTicket:sourceFileTicket,rebase,ticket:crypto.randomUUID()}
  send('save:'+job.ticket+':begin'+(taggedFileOwner?':'+sourceFileTicket:''))
 }catch(e){fail(e.message,sourceDoc,sourceGeneration)}
}
window.federSave=save
// Only the isolated native TEST host advertises this numeric lifetime probe.
if(globalThis.FEDER_TEST_SAVE_JOB===true)window.federSaveJobState=()=>job?{ticket:job.ticket,endSent:!!job.endSent,rebase:job.rebase,hasBytes:job.bytes!=null,bytes:job.bytes?.byteLength??0}:null
$('write').onclick=()=>{if(app.pdfDocument&&!cutting){manualSave=true;manualSaveDoc=app.pdfDocument;manualSaveGeneration=fileOpenGeneration}save()}
chrome.webview.addEventListener('message',async({data:m})=>{
 try{
 switch(m.action){
 case 'spell':showSpelling(m);break
 case 'languageChoice':{
  if(!['de','en','fr','it','es'].includes(m.choice))break
  const before=globalThis.FEDER_LANGUAGE_CHOICE||globalThis.FEDER_LANGUAGE||'de',field=$('locale')
  globalThis.FEDER_LANGUAGE_AUTHORITATIVE=true;globalThis.FEDER_LANGUAGE_CHOICE=m.choice
  // A delayed authoritative reply must not overwrite a different unsaved
  // selection in a settings dialog that the user just reopened.
  if(field&&field.value===before)field.value=m.choice
  break
 }
 case 'activate':if(app.pdfDocument){app.pdfViewer.update()};break
 case 'load':{
  const f=takePendingFile(m.ticket)
  if(!f)break // stale, duplicate or unrelated native reply; never open another File
  const generation=fileOpenGeneration+1,priorDoc=app.pdfDocument,priorName=docName,priorSaved=lastSaved,priorSpot=resumeSpot
  lastSaved=Date.parse(m.saved)||0;loading(true)
  try{resumeSpot=m.spot?JSON.parse(m.spot):null}catch{resumeSpot=null}
  docName=f.name
  try{
   if(await openFederFile(f,m.ticket)){dirty=false;status(dirty?'Geändert':autosave?'Auto aktiv':'Auto aus')}
  }catch(e){
   if(generation===fileOpenGeneration&&app.pdfDocument===priorDoc){docName=priorName;lastSaved=priorSaved;resumeSpot=priorSpot}
   throw e
  }
  break
 }
 case 'file-forwarded':if(taggedFileLoads)releasePendingFile(m.ticket);break
 case 'next':{
  if(!job||m.ticket!==job.ticket||job.terminal||job.endSent)return
  if(!saveJobCurrent(job)){
   try{send('save:'+job.ticket+':abort')}catch{}
   job.terminal=true;fail(tr('Speicherbestätigung fehlt. Bitte erneut speichern.'));break
  }
  const prefix='save:'+job.ticket+':'
  const b=job.bytes.subarray(job.offset,job.offset+524288)
  job.offset+=b.length
  if(!b.length){
   job.endSent=true
   // The native receiver has every byte. Terminal retry only repeats end,
   // never data. Keep the serialized buffer only for a same-file rebase.
   if(!job.rebase)job.bytes=null
   send(prefix+'end');awaitSaveReceipt(job)
  }
  else if(b.toBase64)send(prefix+'data:'+b.toBase64())
  else{
   let raw=''
   for(let i=0;i<b.length;i+=16384)raw+=String.fromCharCode(...b.subarray(i,i+16384))
   send(prefix+'data:'+btoa(raw))
  }
  break
 }
 case 'saved':{
  const completed=job;if(!completed||m.ticket!==completed.ticket||completed.terminal||!completed.endSent)break
  completed.terminal=true;clearSaveReceipt(completed)
  if(!saveJobCurrent(completed)){settleObsoleteSave(completed.sourceDoc,undefined,completed.fileGeneration);break}
  clearSaveError(completed.sourceDoc)
  lastSaved=Date.parse(m.saved)||Date.now();autoDue=0;trace('Original gespeichert')
  if(completed.at===rev&&completed.sourceDoc===app.pdfDocument){
   if(completed.rebase){
    // The actual native write is acknowledged. Reopen only these exact saved bytes;
    // never discard a newer revision or a different document.
    resumeSpot=spot();mouseMode();loading(true)
    const openingGeneration=fileOpenGeneration
    try{
     await app.open({data:completed.bytes.slice(),filename:docName})
     await app.pdfViewer.firstPagePromise
     if(!app.pdfDocument)throw Error('PDF gespeichert, konnte aber nicht erneut geöffnet werden.')
    }catch(e){
     if(openingGeneration!==fileOpenGeneration){settleObsoleteSave(completed.sourceDoc);break}
     // The native save really completed; the current same-file reopen did
     // not. Surface that distinction and never drain its failed close/copy.
     loading(false);fail(tr('PDF gespeichert, konnte aber nicht erneut geöffnet werden.'),app.pdfDocument);break
    }
    if(openingGeneration!==fileOpenGeneration){settleObsoleteSave(completed.sourceDoc);break}
    releaseActiveFileUrl()
    // This is the acknowledged same-file rebase, not an unrelated new File.
    // Carry its explicit queued close/save/copy into the rebased proxy only.
    if(saveIntentDoc===completed.sourceDoc)saveIntentDoc=app.pdfDocument
    if(manualSaveDoc===completed.sourceDoc)manualSaveDoc=app.pdfDocument
    cutUndo=cutRedo=null
   }
   dirty=false;delete app._annotationStorageModified;delete app._mergedDocumentNeedsSaving;app.setTitle()
  }
  releaseStructureSave()
  if(!window.federDirty(false))savedFeedback()
  job=null;busy=false;saveOwnerDoc=saveOwnerGeneration=null;status(window.federDirty(false)?'Geändert':'Gespeichert')
  drainSaveRequests()
  break
 }
 case 'save-error':if(job&&m.ticket===job.ticket&&!job.terminal){job.terminal=true;if(saveJobCurrent(job))loading(false);fail(m.message,job.sourceDoc,job.fileGeneration)}break
 case 'load-error':if(releasePendingFile(m.ticket)&&!job){if(!taggedFileLoads)loading(false);tell(m.message)}break
 case 'restore-approved':{
  if(restorePending||busy||cutting||window.federDirty()){tell('Zuerst Änderungen speichern');break}
  if(typeof m.ticket!=='string'||typeof m.id!=='string')break
  const pending=restorePending={ticket:m.ticket,inert:document.body.inert}
  document.body.inert=true
  try{send('restore:'+pending.ticket+':'+m.id)}catch(e){restorePending=null;document.body.inert=pending.inert;throw e}
  break
 }
 case 'restore-error':{
  if(!restorePending||m.ticket!==restorePending.ticket)break
  const pending=restorePending;restorePending=null;document.body.inert=pending.inert;tell(m.message)
  break
 }
 case 'history':historyPanel(m.list,m.request,m.page,m.more);break
 case 'history-error':historyError(m.request,m.message);break
 case 'notice':tell(m.text);break
 case 'deactivate':active=0;cancelSelectionDrag();settleTextDrags();resetToolSwitch();clearPageGestures();insertJob++;ctrlTap=ctrlPress=null;if(!cutting&&app.pdfDocument)mouseMode();break
 case 'usage':updateUsage(m);break

 }
 }catch(e){
  if(job&&['next','saved','save-error'].includes(m.action)&&m.ticket===job.ticket){
   try{send('save:'+job.ticket+':abort')}catch{}
   fail(e.message)
  }else if(m.action==='load'&&!job){loading(false);fail(e.message)}
  else tell(e.message)
 }
})
let panelAnchor=null,panelKeyAction=null,pendingHistory=null,historySequence=0
function cancelHistory(){if(pendingHistory){if(pendingHistory.tagged)pendingHistory=null;else pendingHistory.wanted=false}}
const pagedHistory=globalThis.FEDER_HISTORY_PAGES===true
function requestHistory(page=0){
 const doc=app.pdfDocument,tagged=globalThis.FEDER_HISTORY_TOKENS===true,paged=tagged&&pagedHistory
 if(!tagged&&pendingHistory){pendingHistory.wanted=true;pendingHistory.wantDoc=doc;return}
 pendingHistory={id:String(++historySequence),tagged,paged,page,doc,wantDoc:doc,wanted:true}
 send(tagged?'history:'+pendingHistory.id+(paged?':'+page:''):'history')
}
function historyError(request,message){
 const p=pendingHistory
 if(!p||(p.tagged?request!==p.id:request!=null))return
 pendingHistory=null
 if(p.wanted&&p.wantDoc===app.pdfDocument)tell(message)
}
function pop(id,html){
 if(panelAnchor&&panelAnchor!==$(id))panelAnchor.setAttribute('aria-expanded','false')
 panelAnchor=$(id);panelAnchor.setAttribute('aria-expanded','true')
 panelKeyAction=null;panel.setAttribute('role','region');panel.setAttribute('aria-labelledby','toolsHeading')
 panel.style.top='';panel.innerHTML=html;panel.querySelector('h3').id='toolsHeading';panel.hidden=false
 const x=panelAnchor.getBoundingClientRect().left
 panel.style.left=Math.max(6,Math.min(x,innerWidth-panel.offsetWidth-10))+'px'
}
const panelItems=()=>[...panel.querySelectorAll('button,input,select,textarea,[tabindex]')].filter(el=>!el.disabled&&el.tabIndex>=0&&el.getClientRects().length)
function focusPanel(preferred){
 // A delayed history response must never steal focus from a different control.
 if(document.activeElement===panelAnchor||panel.contains(document.activeElement))
  (preferred||panelItems()[0]||panel).focus({preventScroll:true})
}
function hide(restoreFocus=false){
 const anchor=panelAnchor
 if(!anchor&&!pendingHistory&&!panelKeyAction&&panel.hidden)return
 panelAnchor=null;panelKeyAction=null;cancelHistory()
 if(anchor===$('history')&&pagedHistory){try{send('history-close')}catch{}}
 if(anchor)anchor.setAttribute('aria-expanded','false')
 panel.removeAttribute('role');panel.removeAttribute('aria-labelledby');panel.hidden=true
 if(restoreFocus&&anchor?.isConnected&&!anchor.disabled)anchor.focus({preventScroll:true})
}
panel.addEventListener('focusout',e=>{if(panelAnchor&&!panel.hidden&&e.relatedTarget&&!panel.contains(e.relatedTarget)&&e.relatedTarget!==panelAnchor)hide()})
window.addEventListener('keydown',e=>{
 if(!panelAnchor||panel.hidden||(!panel.contains(e.target)&&e.target!==panelAnchor))return
 if(e.key==='Escape'&&!e.isComposing){e.preventDefault();e.stopImmediatePropagation();hide(true);return}
 if(panel.contains(e.target)&&!e.isComposing){
  if(panelKeyAction?.(e)){e.preventDefault();e.stopImmediatePropagation();return}
  if(e.target.matches('button')&&!e.ctrlKey&&!e.altKey&&!e.metaKey&&['Enter',' '].includes(e.key)){e.preventDefault();e.stopImmediatePropagation();if(!e.repeat)e.target.click();return}
  if(e.target.id==='weight'&&e.key==='Enter'){e.preventDefault();e.stopImmediatePropagation();e.target.blur();hide(true);return}
  if(!typing(e.target)&&['ArrowLeft','ArrowRight','ArrowUp','ArrowDown','Home','End','Delete','Backspace'].includes(e.key)){e.preventDefault();e.stopImmediatePropagation();return}
 }
 if(e.key!=='Tab'||e.ctrlKey||e.altKey||e.metaKey||!panel.contains(e.target))return
 const items=panelItems(),first=items[0],last=items.at(-1)
 if(e.shiftKey&&(e.target===first||!first)){e.preventDefault();e.stopImmediatePropagation();hide(true)}
 else if(!e.shiftKey&&(e.target===last||!last)){
  const controls=[...bar.querySelectorAll('button')].filter(b=>!b.disabled&&b.tabIndex>=0&&b.getClientRects().length)
  const next=controls[controls.indexOf(panelAnchor)+1]||panelAnchor
  e.preventDefault();e.stopImmediatePropagation();hide();next?.focus({preventScroll:true})
 }
},true)
document.addEventListener('pointerdown',e=>{if(!panel.contains(e.target)&&!e.target.closest?.('#palette,#history'))hide();if(e.target.closest?.('.page'))active=e.pointerId},true)
for(const evt of ['pointerup','pointercancel'])window.addEventListener(evt,e=>{if(active===e.pointerId)active=0},true)
window.addEventListener('blur',()=>{active=0})
$('history').onclick=()=>{if(!panel.hidden&&panelAnchor===$('history'))hide(true);else{hide();requestHistory()}}
$('history').addEventListener('blur',()=>cancelHistory())
function historyPanel(list,request,page=0,more=false){
 const p=pendingHistory
 if(!p||(p.tagged?request!==p.id:request!=null)||p.paged&&p.page!==page)return
 pendingHistory=null
 if(!p.wanted||p.wantDoc!==app.pdfDocument)return
 if(p.doc!==p.wantDoc){requestHistory();return}
 const ownedFocus=document.activeElement===$('history')||panel.contains(document.activeElement)
 pop('history','<h3>Versionsverlauf</h3><p>Frühere Stände auf diesem PC. Zum Wiederherstellen anklicken.</p>'+(list.length?'':page>0?'<p>Diese Version ist nicht mehr verfügbar.</p>':'<p>Noch keine Versionen.</p>'))
 panel.scrollTop=0
 if(p.paged&&(page>0||more)){
  const pager=document.createElement('div');pager.className='historyPager';pager.dataset.page=String(page)
  for(const [id,label,disabled,next] of [['historyPrev','Vorherige Seite',page===0,page-1],['historyNext','Nächste Seite',!more,page+1]]){
   const b=document.createElement('button');b.type='button';b.id=id;b.textContent=tr(label);b.disabled=disabled;b.onclick=()=>requestHistory(next);pager.append(b)
  }
  panel.append(pager)
 }
 const stampCounts=new Map()
 for(const item of list){const key=item.id.slice(0,19);stampCounts.set(key,(stampCounts.get(key)||0)+1)}
 for(const item of list){
  const b=document.createElement('button')
  const generated=/^\d{4}-\d{2}-\d{2} \d{2}-\d{2}-\d{2}(?:-\d{3})?\.pdf$/i.test(item.id),prefix=item.id.slice(0,19)
  const milliseconds=generated&&stampCounts.get(prefix)>1&&/-\d{3}\.pdf$/i.test(item.id)?'.'+item.id.slice(20,23):''
  const stamp=generated?prefix.replace(/ (\d+)-(\d+)-(\d+)/,' $1:$2:$3')+milliseconds:item.id
  const date=document.createElement('span'),size=document.createElement('small')
  date.textContent=stamp;size.textContent=Math.ceil(item.size/1024)+' KB'
  b.type='button';b.className='historyRow';b.dataset.versionId=item.id;b.append(date,size)
  b.title=tr('Diese Version wiederherstellen')+': '+item.id;b.setAttribute('aria-label',tr('Diese Version wiederherstellen')+': '+stamp+', '+item.id+', '+size.textContent)
  b.onclick=()=>{
   if(restorePending||busy||cutting||window.federDirty()){tell('Zuerst Änderungen speichern');return}
   hide();send('restorePrompt:'+item.id)
  }
  panel.append(b)
 }
 panelKeyAction=e=>{
  const rows=panelItems(),i=rows.indexOf(e.target)
  if(i<0||e.ctrlKey||e.altKey||e.metaKey)return false
  const next=e.key==='Home'?0:e.key==='End'?rows.length-1:e.key==='ArrowDown'?(i+1)%rows.length:e.key==='ArrowUp'?(i+rows.length-1)%rows.length:null
  if(next===null)return false
  rows[next].focus({preventScroll:true});return true
 }
 if(ownedFocus)(panel.querySelector('.historyRow')||panelItems()[0]||panel).focus({preventScroll:true})
}
const scale=()=>send('scale:'+(localStorage.federScale||100))
scale()
for(const cmd of ['undo','redo'])$(cmd).onclick=()=>ui()?.[cmd]()
let lastPaletteColor,modeIntent=0,pendingAreaIntent=0
// Deferred PDF.js editor focus must not restore an obsolete tool selection.
globalThis.federModeIntent=()=>modeIntent
function state(){
 const mode=app.pdfViewer?.annotationEditorMode,body=document.body.classList
 const selecting=!!pendingAreaIntent||members.length>0||body.contains('objectSelected')||body.contains('auxSelected')
 const selected=cutting?'cut':selecting?'mouse':body.contains('drawingShapes')?'shapes':erase?'rub':document.getElementById('guide')?'rule':mode===15?'pen':mode===9?'mark':mode===3?'textTool':mode===101?'sign':'mouse'
 body.toggle('federTextPlacement',mode===3&&selected==='textTool')
 for(const id of ['mouse','pen','mark','rub','cut','shapes','rule','textTool','sign']){const b=$(id),v=String(id===selected);if(b.getAttribute('aria-pressed')!==v)b.setAttribute('aria-pressed',v)}
 const disabled=$('editorInkButton').disabled;for(const id of ['mouse','pen','mark','rub','palette','cut','rule','textTool','sign','shapes']){const b=$(id);if(b.disabled!==disabled)b.disabled=disabled}
 document.body.classList.toggle('erase',erase)
 // The explicit drawing tool owns left-button gestures even over an existing editor.
 // Mouse/selected-object mode and Text/Signature keep their normal hit targets.
 body.toggle('federDrawingThrough',!selecting&&!cutting&&['pen','mark','rub','rule','shapes'].includes(selected))
 document.body.classList.toggle('inking',ink()&&!selecting)
 const color=pens()[params[tool][0]];if(lastPaletteColor!==color){$('palette').querySelector('b').style.background=color;lastPaletteColor=color}
}
function apply(){
 if(!(tool==='pen'?ink():marker()))return
 const [n,w]=params[tool]
 for(const [type,value] of [[tool==='pen'?21:31,pens()[n]],[tool==='pen'?22:32,w]])ui()?.federDefaults(type,value)
 state()
}
function palette(){
 const [n,w]=params[tool],p=tool==='pen'
 pop('palette','<h3>'+(p?'Stift':'Marker')+'</h3><div id="swatches" role="radiogroup" aria-label="Farbe und Stärke">'+pens().map((c,i)=>'<button type="button" role="radio" aria-checked="'+(i===n)+'" tabindex="'+(i===n?0:-1)+'" title="'+(p?names:pastelNames)[i]+'" aria-label="'+(p?names:pastelNames)[i]+'" class="'+(i===n?'picked':'')+'"></button>').join('')+'</div><label>Linienstärke <input class="numWidth" type="number" id="weight" min="'+(p?1:8)+'" max="'+(p?20:24)+'" value="'+w+'"></label>')
 const update=()=>{localStorage.federPens=JSON.stringify(params);apply()}
 const swatches=[...$('swatches').children]
 function pickColor(i,focus=false){
  params[tool][0]=i;update()
  // Updating in place keeps focus and the accessible selection state stable.
  swatches.forEach((b,j)=>{const checked=i===j;b.classList.toggle('picked',checked);b.setAttribute('aria-checked',String(checked));b.tabIndex=checked?0:-1})
  if(focus)swatches[i].focus({preventScroll:true})
 }
 swatches.forEach((b,i)=>{b.style.backgroundColor=pens()[i];b.onclick=()=>pickColor(i)})
 panelKeyAction=e=>{
  const i=swatches.indexOf(e.target)
  if(i<0||e.ctrlKey||e.altKey||e.metaKey)return false
  const cols=Math.max(1,getComputedStyle($('swatches')).gridTemplateColumns.split(' ').length)
  const move={ArrowLeft:-1,ArrowRight:1,ArrowUp:-cols,ArrowDown:cols}[e.key]
  const next=e.key==='Home'?0:e.key==='End'?swatches.length-1:move===undefined?null:(i+move+swatches.length)%swatches.length
  if(next===null)return false
  pickColor(next,true);return true
 }
 const weight=$('weight')
 bindNumber(weight,()=>params[tool][1],w=>{params[tool][1]=w;update()})
 focusPanel(swatches[n])
}
function select(id,show=false){
 if(cutting)cancelCut()
 const on=id==='pen'?ink():marker()
 hide();ui()?.unselectAll();tool=id;erase=false
 if(!on)app.pdfViewer.annotationEditorMode={mode:id==='pen'?15:9}
 else apply()
 state();if(show)palette()
}
for(const id of ['pen','mark'])$(id).onclick=()=>{
 if(id==='mark'&&markSelected())return
 // Ruler also uses mode 15; an explicit Pen choice must leave the ruler.
 if(id==='pen'&&guide)clearGuide()
 if(!erase&&(id==='pen'?ink():marker())){hide();return}
 select(id)
}
$('palette').onclick=()=>!panel.hidden&&panelAnchor===$('palette')?hide(true):select(tool,true)
$('rub').onclick=()=>{if(erase){mouseMode();return}select('pen',false);erase=true;state()}
new MutationObserver(state).observe($('editorInkButton'),{attributes:true,attributeFilter:['disabled']})
app.eventBus.on('federannotationeditormodeerror',()=>tell(tr('Werkzeug nicht verfügbar. Erneut versuchen.')))
app.eventBus.on('annotationeditormodechanged',()=>{
 if(!ink())erase=false
 if((ink()||marker())&&!ui()?.firstSelectedEditor&&!waiting&&!picked){tool=ink()?'pen':'mark';apply()}
 state()
})
state()
function removeAt(e){
 const page=e.target.closest?.('.page');if(!page||!ui())return
 const x=e.clientX,y=e.clientY
 for(const ed of ui().getEditors(+page.dataset.pageNumber-1)){
  if(!['ink','highlight'].includes(ed.editorType)||!ed.div?.isConnected||ed.deleted)continue
  const r=ed.div.getBoundingClientRect()
  if(x<r.left-6||y<r.top-6||x>r.right+6||y>r.bottom+6)continue
  const path=$('path_'+ed._drawId)
  if(path){
   const svg=path.ownerSVGElement,m=svg.getScreenCTM()
   if(m){
    const ctx=removeAt.ctx??=document.createElement('canvas').getContext('2d')
    const stroke=ed.editorType==='ink'?parseFloat(getComputedStyle(path).strokeWidth):0
    ctx.lineWidth=Math.max(14,Number.isFinite(stroke)?stroke+2:14);ctx.lineCap='round';ctx.lineJoin='round'
    const d=path.getAttribute('d'),key=[m.a,m.b,m.c,m.d,m.e,m.f],cache=removeAt.paths??=new WeakMap()
    let c=cache.get(path)
    if(!c||c.d!==d||key.some((v,i)=>v!==c.key[i])){const p=new Path2D();p.addPath(new Path2D(d),m);c={d,key,p};cache.set(path,c)}
    const p=c.p
    if(!(ed.editorType==="highlight"?ctx.isPointInPath(p,x,y)||ctx.isPointInStroke(p,x,y):ctx.isPointInStroke(p,x,y)))continue
   }
  }
  ui().federErase(ed);changed();break
 }
}
// WebView2 can deliver the first pen contact before PDF.js has enabled its ink layer.
let ctrlPress=null,insertJob=0
function pickingMode(){
 return !guide&&!erase&&!shapeKind&&!cutting&&
  (app.pdfViewer.annotationEditorMode===0||!!(pendingAreaIntent||members.length||picked||auxiliary||waiting))
}
function ctrlStart(e){
 if(!pickingMode())return
 if(e.button!==0||e.pointerType!=='mouse'||!ui()||cutting||block||e.target.closest?.('dialog,#guide,[data-grip],[data-corner],.federTextEdge,.federTextWidth'))return
 const x=e.clientX,y=e.clientY
 const page=e.target.closest('.page')||(groupBox.contains(e.target)||boxUI.contains(e.target)?pageUnder(x,y):null)
 const second=!e.shiftKey&&ctrlTap&&(!ctrlTap.object||e.ctrlKey||e.metaKey)&&page===ctrlTap.page&&e.timeStamp-ctrlTap.time<750&&Math.hypot(ctrlTap.x-x,ctrlTap.y-y)<=16
 if(!page||(!e.ctrlKey&&!e.metaKey&&!second)){ctrlTap=null;insertJob++;return}
 if(e.target.isContentEditable)return
 stop(e)
 const index=+page.dataset.pageNumber-1
 const object=!!e.target.closest('.freeTextAnnotation,.highlightAnnotation,.inkAnnotation,.stampAnnotation')||[...ui().getEditors(index)].some(ed=>{
  if(!editable(ed))return false
  const r=ed.div.getBoundingClientRect()
  return x>=r.left&&x<=r.right&&y>=r.top&&y<=r.bottom
 })
 ctrlPress={page,x,y,index,object,second,id:e.pointerId}
 if(e.isTrusted)viewer.setPointerCapture(e.pointerId)
}
function ctrlEnd(e){
 if(!ctrlPress||ctrlPress.id!==e.pointerId)return
 stop(e)
 const {page,x,y,index,object,second}=ctrlPress;ctrlPress=null
 if(e.type==='pointercancel'||Math.hypot(e.clientX-x,e.clientY-y)>16){ctrlTap=null;trace('Strg: Bewegung oder Abbruch',page);return}
 if(!second){
  ctrlTap={x,y,page,object,time:e.timeStamp}
  trace(object?'Strg: Objektauswahl':'Strg: erster Klick',page)
  if(object&&!shapeKind&&!guide&&!erase&&!batchBusy)selectArea({add:true,index,x,y},true)
  return
 }
 insertTextAt(page,x,y,'Strg+Doppelklick')
}
function insertTextAt(page,x,y,source){
 ctrlTap=ctrlPress=null
 trace(source+': Text angefordert',page)
 const ticket=++insertJob,index=+page.dataset.pageNumber-1,doc=app.pdfDocument
 const pr=page.getBoundingClientRect(),px=(x-pr.left-page.clientLeft)/page.clientWidth,py=(y-pr.top-page.clientTop)/page.clientHeight
 const until=performance.now()+3000
 function prepare(){
  if(insertJob!==ticket||doc!==app.pdfDocument)return
  if(batchBusy&&performance.now()<until){requestAnimationFrame(prepare);return}
  resetToolSwitch();clearMulti();clearPick();stopShapes();hide();clearGuide();erase=false
  if(focusEditor?.isInEditMode())focusEditor.commitOrRemove()
  ui().unselectAll();focusEditor=null
  if(app.pdfViewer.annotationEditorMode!==3)app.pdfViewer.annotationEditorMode={mode:3}
  requestAnimationFrame(insert)
 }
 function insert(){
  if(insertJob!==ticket||app.pdfDocument!==doc){trace('Text: andere Aktion',page);return}
  const layer=ui()?.getLayer(index)
  if(!isText()||!layer?.div?.isConnected||ui()?.getMode()!==3||layer.div.classList.contains('nonEditing')||!layer.federTextReady()){
   if(performance.now()<until){requestAnimationFrame(insert);return}
   trace('Text: Ebene nicht bereit, Modus '+ui()?.getMode(),page)
   tell('Textfeld nicht bereit. F8 öffnet die Diagnose.');return
  }
  const r=layer.div.getBoundingClientRect()
  const ed=layer.createAndAddNewEditor({offsetX:px*r.width,offsetY:py*r.height},false,{color:preferredColor(),fontSize:txtSize})
  if(!ed?.editorDiv){trace('Text: kein Eingabefeld',page);tell('Textfeld konnte nicht geöffnet werden.');return}
  function focus(retries){
   if(insertJob!==ticket||app.pdfDocument!==doc||!isText())return
   if(!ed.editorDiv?.isConnected){
    if(retries&&performance.now()<until){requestAnimationFrame(insert);return}
    trace('Text: Feld entfernt',page);return
   }
   ed.editorDiv.focus({preventScroll:true})
   if(document.activeElement!==ed.editorDiv&&retries){requestAnimationFrame(()=>focus(retries-1));return}
   trace(document.activeElement===ed.editorDiv?'Text: Eingabe aktiv':'Text: Fokus fehlt',page)
  }
  focus(2)
 }
 prepare()
}
window.addEventListener('pointerdown',ctrlStart,true)
window.addEventListener('pointerup',ctrlEnd,true)
window.addEventListener('pointercancel',ctrlEnd,true)
window.addEventListener('blur',()=>{ctrlTap=ctrlPress=null})
window.addEventListener('dblclick',e=>{if((e.ctrlKey||e.metaKey)&&viewer.contains(e.target))stop(e)},true)

function installToolSwitch(){
 let automatic=false,writing=null,pending=[],frame=0,deadline=0,back=false
 const modified=e=>e.ctrlKey||e.metaKey
 function releaseQueuedCapture(id){
  try{if(viewer.hasPointerCapture(id))viewer.releasePointerCapture(id)}catch{}
 }
 function cancel(){
  const queued=pending;automatic=back=false;writing=null;pending=[]
  cancelAnimationFrame(frame);frame=0
  for(const stroke of queued)releaseQueuedCapture(stroke.id)
 }
 // A partly buffered stroke has not yet reached PDF.js. Cancel only that
 // unconsumed gesture on focus/capture loss; a finished buffered stroke remains valid.
 function interruptQueued(id=null){
  const discarded=pending.filter(s=>!s.done&&(id===null||s.id===id))
  pending=pending.filter(s=>!discarded.includes(s))
  if(id===null||discarded.some(s=>s.id===writing))writing=null
  for(const stroke of discarded)releaseQueuedCapture(stroke.id)
  if(!pending.length&&frame){cancelAnimationFrame(frame);frame=0}
 }
 function plain(){
  return !members.length&&!marquee&&!batchBusy&&!cutting&&!block&&!shapeKind&&!erase&&!guide&&!picked&&!waiting&&!auxiliary&&!objectDrag&&!textGesture
 }
 function flush(){
  frame=0
  while(pending.length){
   const stroke=pending[0]
   if(stroke.doc!==app.pdfDocument||(!stroke.done&&!viewer.hasPointerCapture(stroke.id))){
    pending.shift();if(writing===stroke.id)writing=null;releaseQueuedCapture(stroke.id);continue
   }
   const layer=ui()?.getLayer(stroke.page)?.div
   if(!layer?.isConnected||ui().getMode()!==15||!ink()||layer.classList.contains('nonEditing')){
    if(performance.now()<deadline)frame=requestAnimationFrame(flush)
    else{cancel();tell('Stift konnte nicht aktiviert werden.')}
    return
   }
   pending.shift()
   if(!stroke.done){
    try{layer.setPointerCapture(stroke.id)}catch{if(writing===stroke.id)writing=null;releaseQueuedCapture(stroke.id);continue}
   }
   for(const sample of stroke.events)layer.dispatchEvent(sample)
  }
  if(back&&writing===null&&automatic)mouseMode()
 }
 function queue(e,stroke){
  stop(e)
  const samples=e.type==='pointermove'?e.getCoalescedEvents?.():null
  for(const p of samples?.length?samples:[e]){
   stroke.events.push(new PointerEvent(e.type,{bubbles:true,cancelable:true,view:window,
    clientX:p.clientX,clientY:p.clientY,pointerType:'pen',pointerId:stroke.id,isPrimary:true,
    button:e.button,buttons:e.buttons,pressure:p.pressure,tiltX:p.tiltX,tiltY:p.tiltY}))
  }
 }
 function handle(e){
  if(!e.isTrusted||e.pointerType==='touch')return
  const down=e.type==='pointerdown',move=e.type==='pointermove',end=!down&&!move
  if(writing===e.pointerId&&e.pointerType==='pen'){
   const last=pending.at(-1)
   if(end)writing=null
   if(last&&!last.done){queue(e,last);last.done=end}
   return
  }
  if(e.pointerType==='mouse'&&(!automatic||writing!==null||(!down&&(e.buttons||!(e.movementX||e.movementY)))))return
  if(move&&e.pointerType==='pen'&&ink())return
  if(end||!viewer.contains(e.target)||!app.pdfDocument||!ui()||!plain())return
  const v=app.pdfViewer
  if(e.pointerType==='mouse'){
   if(!automatic||writing!==null||(!down&&(e.buttons||!(e.movementX||e.movementY))))return
   if(pending.length){back=true;if(down)stop(e);return}
   if(v.annotationEditorMode===15&&!modified(e)){
    mouseMode()
    // The hit test still refers to the previous ink layer until the next pointer event.
    if(down&&e.target.classList.contains('annotationEditorLayer')&&!ctrlTap)stop(e)
   }
   return
  }
  if(e.pointerType!=='pen'||modified(e)||e.buttons>1||down&&e.button!==0||move&&e.buttons)return
  const page=e.target.closest('.page')
  if(!page||$('editorInkButton').disabled||e.target.closest('input,textarea,select,button,[contenteditable=true]'))return
  if(v.annotationEditorMode!==0&&v.annotationEditorMode!==15)return
  if(!down&&!e.movementX&&!e.movementY)return
  if(!down&&v.annotationEditorMode===15)return
  automatic=true;back=false
  if(v.annotationEditorMode===0){
   hide();tool='pen';v.annotationEditorMode={mode:15}
  }
  if(!down)return
  writing=e.pointerId
  if(!pending.length&&e.target===ui().getLayer(+page.dataset.pageNumber-1)?.div&&ink())return
  const stroke={page:+page.dataset.pageNumber-1,id:e.pointerId,doc:app.pdfDocument,events:[],done:false}
  pending.push(stroke);queue(e,stroke)
  viewer.setPointerCapture(e.pointerId)
  deadline=performance.now()+2500
  if(!frame)frame=requestAnimationFrame(flush)
 }
 for(const type of ['pointerdown','pointermove','pointerup','pointercancel'])window.addEventListener(type,handle,true)
 bar.addEventListener('click',e=>{
  if(e.target.closest('#mouse,#textTool,#pen,#mark,#rub,#rule,#shapes,#cut,#sign,#rotate'))cancel()
 },true)
 app.eventBus.on('annotationeditormodechanged',e=>{if(e.mode!==15)cancel()})
 window.addEventListener('blur',()=>interruptQueued())
 window.addEventListener('lostpointercapture',e=>{
  clearReleasedPagePointer(e)
  // A normal transfer to the ink layer has already popped the stroke.
  if(e.target===viewer&&pending.some(s=>s.id===e.pointerId&&!s.done))interruptQueued(e.pointerId)
 },true)
 return cancel
}
const resetToolSwitch=installToolSwitch()

let batchBusy=0,multiDrag=null,marquee=null,lastBox=0,suppressMenu=0,eraserSession=null
// Only a deliberate tool choice invalidates an outstanding promotion or
// insertion. Zoom, scroll and external focus changes do not end editing.
function invalidateModeIntent(){
 modeIntent++;pendingAreaIntent=0;insertJob++;ctrlTap=ctrlPress=null
 cancelSelectionDrag();cancelPenErase(false);cancelTextGesture();rubId=null
}
bar.addEventListener('click',e=>{
 if(e.target.closest('#mouse,#textTool,#pen,#mark,#rub,#rule,#shapes,#cut,#sign,#rotate,#palette'))invalidateModeIntent()
},true)
const groupBox=document.createElement('div')
groupBox.id='multiBox'
for(let i=0;i<4;i++){
 const handle=document.createElement('i');handle.dataset.corner=i;groupBox.append(handle)
}
const editable=ed=>ed&&!ed.deleted&&ed.div?.isConnected&&!ed.isEmpty()&&['ink','highlight','stamp','signature','freetext'].includes(ed.editorType)
function clearMulti(){
 for(const ed of members)ed.div?.classList.remove('federChosen')
 members=[];groupBox.remove()
 if(multiDrag){multiDrag.preview.clear();multiDrag=null}
}
function bounds(items){
 let left=Infinity,right=-Infinity,top=Infinity,bottom=-Infinity
 for(const ed of items){
  const r=ed.div.getBoundingClientRect()
  left=Math.min(left,r.left);top=Math.min(top,r.top);right=Math.max(right,r.right);bottom=Math.max(bottom,r.bottom)
 }
 return {left,right,top,bottom,width:right-left,height:bottom-top}
}
function placeFrame(el,l,t,r,b){
 Object.assign(el.style,{left:l+'px',top:t+'px',width:r-l+'px',height:b-t+'px'})
}
function refreshMulti(){
 lastBox=0
 if(!members.length||multiDrag)return
 if(!members.every(editable)){mouseMode();return}
 const r=bounds(members),v=viewer.getBoundingClientRect()
 placeFrame(groupBox,r.left-5,r.top-5,r.right+5,r.bottom+5)
 groupBox.style.clipPath='inset('+[v.top-r.top+5,r.right-v.right+5,r.bottom-v.bottom+5,v.left-r.left+5].map(n=>Math.max(-8,n)+'px').join(' ')+')'
}
function markMany(list){
 clearMulti();clearPick();ui()?.unselectAll()
 members=[...new Set(list.filter(editable))]
 if(!members.length){mouseMode();return}
 for(const ed of members)ed.div.classList.add('federChosen')
 document.body.append(groupBox);refreshMulti()
 state()
}
function postponeBox(){if(members.length&&!lastBox)lastBox=requestAnimationFrame(refreshMulti)}
viewer.addEventListener('scroll',postponeBox,{passive:true})
window.addEventListener('resize',postponeBox)
for(const name of ['scalechanging','rotationchanging'])app.eventBus.on(name,postponeBox)
bar.addEventListener('click',e=>{if(members.length&&e.target.closest('button')){clearMulti();if(e.target.closest('#pen')){stop(e);select('pen')}}},true)
async function sessionLayer(index,stillCurrent=()=>true){
 const doc=app.pdfDocument
 if(!stillCurrent())return null
 if(!doc||!ui())throw Error('PDF noch nicht bereit.')
 if(![3,9,13,15,101].includes(app.pdfViewer.annotationEditorMode))app.pdfViewer.annotationEditorMode={mode:15}
 const limit=performance.now()+3500
 do{
  if(!stillCurrent())return null
  const layer=ui()?.getLayer(index)
  if(layer?.div?.isConnected&&!layer.div.classList.contains('nonEditing')&&ui().getMode()>0&&layer.federReady?.()!==false)return layer
  await new Promise(resolve=>setTimeout(resolve,16))
 }while(performance.now()<limit&&doc===app.pdfDocument)
 if(!stillCurrent())return null
 throw Error('Die Seite wird noch geladen.')
}
async function selectArea(g,point=false){
 const intent=++modeIntent,doc=app.pdfDocument
 const stillCurrent=()=>intent===modeIntent&&doc===app.pdfDocument
 insertJob++;cancelPenErase(false);pendingAreaIntent=intent;state()
 batchBusy++
 try{
  const keep=g.add?members.length?members.slice():[picked||auxiliary||ui().firstSelectedEditor].filter(editable):[]
  if(focusEditor?.isInEditMode())focusEditor.commitOrRemove()
  hide();stopShapes();clearGuide();erase=false
  await sessionLayer(g.index,stillCurrent)
  if(!stillCurrent())return
  const items=[...new Set(ui().getEditors(g.index))].filter(editable)
  const result=new Set(keep.filter(ed=>ed.pageIndex===g.index))
  items.reverse();if(point&&g.preferHighlight)items.sort((a,b)=>Number(b.editorType==="highlight")-Number(a.editorType==="highlight"))
  for(const ed of items){
   const r=ed.div.getBoundingClientRect()
   if(!r.width&&!r.height)continue
   if(point?(g.x<r.left-3||g.x>r.right+3||g.y<r.top-3||g.y>r.bottom+3):
     (g.l>r.left+4||g.r<r.right-4||g.t>r.top+4||g.b<r.bottom-4))continue
   if(g.add&&result.has(ed))result.delete(ed);else result.add(ed)
   if(point)break
  }
  markMany([...result])
 }catch(err){if(stillCurrent())tell(err.message)}finally{
  batchBusy--;if(pendingAreaIntent===intent){pendingAreaIntent=0;state()}
 }
}
function groupStart(e){
 // Right-selection is independent of drawing mode: do not demote existing
 // annotations and rerender the PDF just to promote them again on release.
 if(e.button===2&&e.pointerType==='mouse'&&app.pdfDocument&&!cutting&&!block&&!batchBusy&&(viewer.contains(e.target)||groupBox.contains(e.target))&&!document.querySelector('dialog[open]')&&!e.target.closest?.('.freeTextEditor .internal[contenteditable=true],.federTextWidth,.federTextEdge')){
  const page=groupBox.contains(e.target)&&members.length?app.pdfViewer.getPageView(members[0].pageIndex).div:e.target.closest?.('.page')
  if(!page)return
  resetToolSwitch();stop(e)
  marquee={id:e.pointerId,index:+page.dataset.pageNumber-1,add:e.ctrlKey||e.shiftKey,x:e.clientX,y:e.clientY,preferHighlight:marker()||!!e.target.closest?.('.highlightAnnotation,.highlightEditor')}
  return
 }
 if(!pickingMode()||boxUI.contains(e.target)&&!e.ctrlKey&&!e.shiftKey&&e.button!==2)return
 if(e.target.closest?.('.freeTextEditor .internal[contenteditable=true],.federTextWidth,.federTextEdge'))return
 if(!ui()||cutting||(typing(e.target)&&e.button!==2)||e.pointerType==='touch'||document.querySelector('dialog[open]'))return
 const inBox=groupBox.contains(e.target)
 const page=inBox?app.pdfViewer.getPageView(members[0].pageIndex).div:e.target.closest?.('.page')
 if(!page)return
 if(batchBusy){
  stop(e)
  if(pendingAreaIntent&&e.button===0&&!e.ctrlKey&&!e.metaKey&&!e.shiftKey)mouseMode()
  return
 }
 const index=+page.dataset.pageNumber-1,add=e.ctrlKey||e.shiftKey
 if(e.button===2&&e.pointerType==='mouse'){
  marquee={id:e.pointerId,index,add,x:e.clientX,y:e.clientY}
  return
 }
 if(e.button!==0||e.pointerType!=='mouse')return
 if(add&&!e.target.dataset.grip&&!shapeKind&&!guide&&!erase){
  const ed=[...ui().getEditors(index)].filter(editable).find(ed=>{
   const r=ed.div.getBoundingClientRect()
   return e.clientX>=r.left&&e.clientX<=r.right&&e.clientY>=r.top&&e.clientY<=r.bottom
  })
  if(ed||e.target.closest('.freeTextAnnotation,.highlightAnnotation,.inkAnnotation,.stampAnnotation')){
   stop(e);ctrlTap=null;selectArea({add,index,x:e.clientX,y:e.clientY},true);return
  }
 }
 if(!members.length)return
 if(!inBox){
  clearMulti()
  if(!e.ctrlKey&&!e.metaKey){stop(e);mouseMode()}
  return
 }
 stop(e)
 const r=bounds(members),p=page.getBoundingClientRect(),corner=e.target.dataset.corner
 const ox=corner==='0'||corner==='3'?r.right:r.left,oy=corner==='0'||corner==='1'?r.bottom:r.top
 multiDrag={id:e.pointerId,index,x:e.clientX,y:e.clientY,r,p,ox,oy,corner,dx:0,dy:0,f:1,preview:previewNodes(members,groupBox)}
 if(e.isTrusted)groupBox.setPointerCapture(e.pointerId)
}
window.addEventListener('pointerdown',groupStart,true)
window.addEventListener('contextmenu',e=>{
 if(e.target.closest?.('.freeTextEditor .internal[contenteditable=true]'))return
 if(viewer.contains(e.target)||groupBox.contains(e.target)){
  e.preventDefault()
  if(marquee?.el||performance.now()<suppressMenu||members.length)stop(e)
 }
},true)
function cancelSelectionDrag(){
 marquee?.el?.remove();marquee=null
 multiDrag?.preview.clear();multiDrag=null
}
window.addEventListener('blur',cancelSelectionDrag)
window.addEventListener('lostpointercapture',e=>{
 if(marquee?.id===e.pointerId||multiDrag?.id===e.pointerId)cancelSelectionDrag()
},true)
for(const type of ['pointermove','pointerup','pointercancel'])window.addEventListener(type,e=>{
 const g=marquee?.id===e.pointerId?marquee:multiDrag?.id===e.pointerId?multiDrag:null
 if(!g)return
 if(type==='pointercancel'){cancelSelectionDrag();return}
 const x=e.clientX,y=e.clientY,dx=x-g.x,dy=y-g.y
 if(g===marquee){
  if(type==='pointerup')marquee=null
  if(!g.el&&Math.hypot(dx,dy)<5){
   if(type==='pointerup'){stop(e);suppressMenu=performance.now()+350;selectArea({add:g.add,index:g.index,x,y,preferHighlight:g.preferHighlight},true)}
   return
  }
  stop(e)
  if(!g.el){
   hide();g.el=document.createElement('div');g.el.id='marquee';document.body.append(g.el)
   if(e.isTrusted&&type==='pointermove')viewer.setPointerCapture(e.pointerId)
  }
  g.l=Math.min(x,g.x);g.r=Math.max(x,g.x);g.t=Math.min(y,g.y);g.b=Math.max(y,g.y)
  placeFrame(g.el,g.l,g.t,g.r,g.b)
  if(type==='pointerup'){
   suppressMenu=performance.now()+350;g.el.remove();selectArea(g)
  }
  return
 }
 stop(e)
 const {p,r,ox,oy}=g
 if(g.corner===undefined){
  g.dx=clamp(dx,p.left+9-r.left,p.right-9-r.right);g.dy=clamp(dy,p.top+9-r.top,p.bottom-9-r.bottom)
 }else{
  const vx=g.x-ox,vy=g.y-oy
  g.f=clamp(1+(dx*vx+dy*vy)/Math.max(1,vx*vx+vy*vy),.08,Math.min(
   (vx<0?ox-p.left-9:p.right-9-ox)/r.width,(vy<0?oy-p.top-9:p.bottom-9-oy)/r.height))
 }
 if(type==='pointermove'){g.preview.move(g.dx,g.dy,g.f,ox,oy);return}
 g.preview.clear();multiDrag=null
 if(Math.hypot(dx,dy)<2)return
 // A translation must mutate the selected editors rather than copy/delete them.
 // Copying loses original annotation references, author/comment data and identity.
 if(g.corner===undefined){translateGroup(members.slice(),g.dx,g.dy);return}
 const c=coordinates(members[0]),anchor=c.toPdf(ox-p.left-c.el.clientLeft,oy-p.top-c.el.clientTop),end=c.toPdf(ox+g.dx-p.left-c.el.clientLeft,oy+g.dy-p.top-c.el.clientTop)
 replaceMany(members.slice(),null,g.index,g.f,end[0]-anchor[0]*g.f,end[1]-anchor[1]*g.f)
},true)
function translateGroup(list,dx,dy){
 if(!list.length||(!dx&&!dy))return
 const manager=ui(),index=list[0].pageIndex
 if(!manager||!Number.isFinite(dx)||!Number.isFinite(dy)||!list.every(ed=>editable(ed)&&ed.pageIndex===index))return
 let plans
 try{plans=list.map(ed=>ed.federNudgePlan?.(dx,dy))}catch(err){tell(err.message);return}
 if(plans.some(p=>!p)){tell(tr('Diese Auswahl kann nicht verschoben werden. Textgebundene Markierungen bleiben am Text.'));return}
 const undo=()=>{for(let i=plans.length-1;i>=0;i--)plans[i].undo();postponeBox()}
 const apply=()=>{
  let attempted=0
  try{for(const plan of plans){attempted++;plan.apply()}}
  catch(err){for(let i=attempted-1;i>=0;i--)plans[i].undo();throw err}
  postponeBox()
 }
 try{manager.addCommands({cmd:apply,undo,mustExec:true});markMany(list)}catch(err){postponeBox();tell(err.message)}
}
function serializeMany(list){
 return list.map(ed=>{
  const d=ed.serialize(true)
  if(!d)throw Error('Element konnte nicht kopiert werden.')
  if(ed.editorType==='freetext')d.rect=ed.getRect(0,0)
  delete d.id;delete d.annotationElementId;delete d.popupRef;delete d.comment;delete d.structTreeParentId
  if(d.bitmapUrl)delete d.bitmapId
  return d
 })
}
function validSelectionRect(r,allowDegenerate=true){
 return (Array.isArray(r)||ArrayBuffer.isView(r))&&r.length===4&&Array.from(r).every(Number.isFinite)&&(allowDegenerate?r[0]<=r[2]&&r[1]<=r[3]:r[0]<r[2]&&r[1]<r[3])
}
function remapData(source,index,f,tx,ty){
 if(![f,tx,ty].every(Number.isFinite)||f<=0||!validSelectionRect(source?.rect))throw Error('Keine gültige Auswahl.')
 const d=structuredClone(source)
 // Real Stamp copies always carry their serialized local image data URL.
 // A missing URL must never fall through to the Stamp file chooser.
 if(d.annotationType===13&&(typeof d.bitmapUrl!=='string'||!/^data:image\//.test(d.bitmapUrl)))throw Error('Keine gültige Auswahl.')
 if(d.annotationType===3){
  // FreeText paintRuns consumes integer offsets and flag bits. A malformed
  // external clipboard run can otherwise yield NaN lengths and silently
  // create a blank field. Validate before any editor/draw state is created.
  if(typeof d.value!=='string'||!d.value.trim()||!Number.isFinite(d.fontSize)||d.fontSize<=0||
     (!Array.isArray(d.color)&&!ArrayBuffer.isView(d.color))||d.color.length!==3||
     !Array.from(d.color).every(n=>Number.isFinite(n)&&n>=0&&n<=255)||
     (d.federStyle!=null&&(!Array.isArray(d.federStyle)||!d.federStyle.every(r=>Array.isArray(r)&&r.length===2&&
      Number.isSafeInteger(r[0])&&r[0]>=0&&Number.isSafeInteger(r[1])))))throw Error('Keine gültige Auswahl.')
  // Retain valid legacy metadata exactly, including zero/duplicate endpoints,
  // trailing styled whitespace and signed/unsigned flag representations.
 }
 // A custom clipboard payload must never be able to reuse an original PDF
 // annotation ID; only style/geometry content is copied.
 delete d.id;delete d.annotationElementId;delete d.popupRef;delete d.comment;delete d.structTreeParentId
 if(d.bitmapUrl)delete d.bitmapId
 d.deleted=false
 function points(arr,allowMissing=true){
  if((!Array.isArray(arr)&&!ArrayBuffer.isView(arr))||!Number.isInteger(arr.length)||arr.length%2)throw Error('Keine gültige Auswahl.')
  const out=new Float32Array(arr.length)
  for(let i=0;i<arr.length;i++){
   const n=arr[i]
   // NaN separators in native draw paths are serialized as null by JSON.
   if(allowMissing&&(n===null||Number.isNaN(n))){out[i]=NaN;continue}
   if(!Number.isFinite(n))throw Error('Keine gültige Auswahl.')
   out[i]=n*f+(i%2?ty:tx)
   if(!Number.isFinite(out[i]))throw Error('Keine gültige Auswahl.')
  }
  return out
 }
 d.pageIndex=index;d.isCopy=true
 d.rect=Array.from(points(d.rect,false))
 if(!validSelectionRect(d.rect)||(source.rect[2]>source.rect[0]&&d.rect[2]===d.rect[0])||(source.rect[3]>source.rect[1]&&d.rect[3]===d.rect[1]))throw Error('Keine gültige Auswahl.')
 if(d.paths)for(const k of ['lines','points'])if(d.paths[k])d.paths[k]=d.paths[k].map(a=>points(a))
 if(d.quadPoints){if(d.quadPoints.length%8)throw Error('Keine gültige Auswahl.');d.quadPoints=points(d.quadPoints,false)}
 if(d.outlines?.points)d.inkLists=d.outlines.points.map(a=>points(a))
 for(const key of ['thickness','fontSize','federWidth'])if(d[key]!=null){
  if(!Number.isFinite(d[key])||d[key]<0)throw Error('Keine gültige Auswahl.')
  d[key]*=f
  if(!Number.isFinite(d[key]))throw Error('Keine gültige Auswahl.')
 }
 if(d.annotationType===3&&!(d.fontSize>0))throw Error('Keine gültige Auswahl.')
 return d
}
async function replaceMany(before,data,index,f,tx,ty){
 if(batchBusy)return
 batchBusy++
 const added=[],doc=app.pdfDocument,manager=ui()
 try{
  data??=serializeMany(before)
  // Validate every transformed item before creating detached editor/draw state.
  const mapped=data.map(d=>remapData(d,index,f,tx,ty))
  const layer=await sessionLayer(index)
  if(doc!==app.pdfDocument||manager!==ui())return
  if(!layer?.div?.isConnected||manager.getLayer(index)!==layer)throw Error('Seite gewechselt.')
  for(const d of mapped){
   // Batch Stamp deserialization must finish decoding before attaching any
   // member of the compound operation.
   if(d.annotationType===13)d.federBatch=true
   // A synthesized batch carries absolute PDF coordinates; never expose this
   // internal marker through JSON clipboard data or persistent annotations.
   d[Symbol.for("feder.batchPageOrigin")]=true
   const ed=await layer.deserialize(d)
   if(ed){ed.isClone=true;ed.federBatch=true;added.push(ed)}
   if(doc!==app.pdfDocument||manager!==ui())return
   if(!layer.div.isConnected||manager.getLayer(index)!==layer)throw Error('Seite gewechselt.')
   if(!ed)throw Error('Element nicht unterstützt.')
  }
  if(before.some(e=>e.deleted))throw Error('Seite gewechselt.')
  clearMulti();clearPick()
  manager.federReplace(before,added)
  markMany(added);changed()
 }catch(err){
  if(doc===app.pdfDocument)tell('Auswahl konnte nicht übernommen werden. '+err.message)
 }finally{
  for(const ed of added)if(!ed.isAttachedToDOM){
   try{ed.federDiscardDetached?.()}catch{}
   if(ed._drawId!=null)try{ed.parent?.drawLayer?.remove(ed._drawId)}catch{}
  }
  batchBusy--
 }
}
function selectedItems(){
 if(members.length)return members.filter(editable)
 const ed=picked||auxiliary||ui()?.firstSelectedEditor
 return editable(ed)&&ed.isSelected?[ed]:[]
}
function deleteMany(list){
 if(!list.length||batchBusy)return
 clearMulti();clearPick()
 ui().federReplace(list,[]);changed();mouseMode()
}
// Keep pasted objects near their source, but do not place every repeated paste
// on the very same rectangle. No clipboard contents are retained between actions.
function pastePlacement(data,view,viewport,occupied=[]){
 if(!data.length||!validSelectionRect(view,false))throw Error('Keine gültige Auswahl.')
 const [x,y,w,h]=view
 let l=Infinity,b=Infinity,r=-Infinity,t=-Infinity
 for(const d of data){if(!validSelectionRect(d.rect))throw Error('Keine gültige Auswahl.');l=Math.min(l,d.rect[0]);b=Math.min(b,d.rect[1]);r=Math.max(r,d.rect[2]);t=Math.max(t,d.rect[3])}
 const f=Math.min(1,r>l?(w-x)/(r-l):1,t>b?(h-y)/(t-b):1)
 if(!Number.isFinite(f)||f<=0)throw Error('Keine gültige Auswahl.')
 const minX=x-l*f,maxX=w-r*f,minY=y-b*f,maxY=h-t*f
 if(![minX,maxX,minY,maxY].every(Number.isFinite))throw Error('Keine gültige Auswahl.')
 // Each axis is 16 PDF units, but oriented in the viewer's visual direction.
 let ax=[16,0],ay=[0,-16]
 if(viewport?.convertToPdfPoint&&Number.isFinite(viewport.scale)&&viewport.scale>0){
  const q=viewport.convertToPdfPoint(0,0),px=viewport.convertToPdfPoint(16*viewport.scale,0),py=viewport.convertToPdfPoint(0,16*viewport.scale)
  const a=[px[0]-q[0],px[1]-q[1]],c=[py[0]-q[0],py[1]-q[1]]
  if([...a,...c].every(Number.isFinite)){ax=a;ay=c}
 }
 // A bounded spatial index avoids scanning every existing annotation for
 // every candidate offset on pages with many annotations.
 const buckets=new Map(),epsilon=1.25,cell=4
 for(const rect of occupied)if(validSelectionRect(rect)){
  const k=Math.floor(rect[0]/cell),list=buckets.get(k)||[];list.push(rect);buckets.set(k,list)
 }
 function collides(tx,ty){
  for(const d of data){
   const q=d.rect.map((n,i)=>n*f+(i%2?ty:tx)),k=Math.floor(q[0]/cell)
   for(let j=-1;j<=1;j++)if(buckets.get(k+j)?.some(rect=>q.every((n,i)=>Math.abs(n-rect[i])<=epsilon)))return true
  }
  return false
 }
 const seen=new Set();let fallback=null
 const test=(i,j)=>{
  const tx=clamp(ax[0]*i+ay[0]*j,minX,maxX),ty=clamp(ax[1]*i+ay[1]*j,minY,maxY)
  const key=tx.toFixed(4)+':'+ty.toFixed(4);if(seen.has(key))return null;seen.add(key)
  const out={f,tx,ty};fallback??=out
  return collides(tx,ty)?null:out
 }
 for(const n of [1,2,3,4,6,8]){const out=test(n,n);if(out)return out}
 for(const n of [1,2,3,4,6,8])for(const [i,j] of [[-1,1],[1,-1],[-1,-1],[1,0],[0,1],[-1,0],[0,-1]]){const out=test(i*n,j*n);if(out)return out}
 // A full-page selection may have no legal offset. Still paste it and leave
 // the new items selected so the user can move them when there is room.
 return fallback||{f,tx:clamp(0,minX,maxX),ty:clamp(0,minY,maxY)}
}
function occupiedPasteRects(index){
 const rects=[]
 for(const ed of ui()?.getEditors(index)||[])if(ed&&!ed.deleted&&!ed.isEmpty())try{
  const r=ed.editorType==='freetext'?ed.getRect(0,0):ed.getPDFRect();if(validSelectionRect(r))rects.push(r)
 }catch{}
 return rects
}
const clipboardType='application/x-feder-pdf'
for(const type of ['copy','cut'])window.addEventListener(type,e=>{
 if(typing(e.target)||!app.pdfDocument||cutting||!e.clipboardData||document.querySelector('dialog[open]'))return
 const list=selectedItems()
 if(!list.length)return
 stop(e)
 try{
  const data=serializeMany(list)
  const raw=JSON.stringify(data,(k,v)=>ArrayBuffer.isView(v)?Array.from(v):v)
  e.clipboardData.setData(clipboardType,raw)
  if(type==='cut'&&e.clipboardData.getData(clipboardType)===raw)deleteMany(list)
 }catch(err){tell(err.message)}
},true)
window.addEventListener('paste',e=>{
 if(!e.clipboardData||typing(e.target)||cutting||!app.pdfDocument||document.querySelector('dialog[open]'))return
 const raw=e.clipboardData.getData(clipboardType)
 if(!raw)return
 stop(e)
 try{
  const data=JSON.parse(raw)
  if(!Array.isArray(data)||!data.length||!data.every(d=>d&&[3,9,13,15,101].includes(d.annotationType)&&validSelectionRect(d.rect)&&(!d.bitmapUrl||/^data:image\//.test(d.bitmapUrl))))throw Error('Keine gültige Auswahl.')
  const index=app.pdfViewer.currentPageNumber-1,view=app.pdfViewer.getPageView(index)?.pdfPage?.view
  if(!validSelectionRect(view,false))throw Error('Keine gültige Auswahl.')
  const {f,tx,ty}=pastePlacement(data,view,app.pdfViewer.getPageView(index).viewport,occupiedPasteRects(index))
  replaceMany([],data,index,f,tx,ty)
 }catch(err){tell(err.message)}
},true)
window.addEventListener('keydown',e=>{
 if(!app.pdfDocument||typing(e.target)||document.querySelector('dialog[open]')||cutting)return
 const arrow={ArrowLeft:[-2,0],ArrowRight:[2,0],ArrowUp:[0,-2],ArrowDown:[0,2]}[e.key]
 if(arrow&&!e.altKey&&!e.ctrlKey&&!e.metaKey&&!e.shiftKey){
  const list=selectedItems()
  if(list.length){stop(e);if(batchBusy||objectDrag||multiDrag||textMove||textWidthDrag)return
   const index=list[0].pageIndex
   if(!list.every(ed=>ed.pageIndex===index))return
   const c=coordinates(list[0]),r=bounds(list),p=c.el.getBoundingClientRect()
   const dx=arrow[0]<0?Math.max(arrow[0],Math.min(0,p.left-r.left)):Math.min(arrow[0],Math.max(0,p.right-r.right))
   const dy=arrow[1]<0?Math.max(arrow[1],Math.min(0,p.top-r.top)):Math.min(arrow[1],Math.max(0,p.bottom-r.bottom))
   if(dx||dy){
    const plans=list.map(ed=>ed.federNudgePlan?.(dx,dy))
    if(plans.some(p=>!p)){tell(tr('Diese Auswahl kann nicht verschoben werden. Textgebundene Markierungen bleiben am Text.'));return}
    const apply=()=>{for(const plan of plans)plan.apply();postponeBox()}
    const undo=()=>{for(const plan of plans)plan.undo();postponeBox()}
    try{ui().addCommands({cmd:apply,undo,mustExec:true});markMany(list)}
    catch(err){undo();tell(err.message)}
   }
   return
  }
 }
 if(e.key==='Escape'&&(members.length||marquee)){stop(e);cancelSelectionDrag();mouseMode();return}
 if(e.key==='Delete'){
  stop(e)
  const list=selectedItems()
  if(list.length)deleteMany(list)
 }
 if(e.ctrlKey&&['z','y'].includes(e.key.toLowerCase())){
  if(draft&&shapeKind==='waypoints'&&e.key==='z')return
  stop(e);if(!batchBusy)historyStep(e.shiftKey||e.key.toLowerCase()==='y')
 }
},true)
async function startPenErase(e,page){
 const index=+page.dataset.pageNumber-1,doc=app.pdfDocument,session=eraserSession={id:e.pointerId,points:[e],done:false,page,doc}
 const stillCurrent=()=>eraserSession===session&&doc===app.pdfDocument
 hide();clearPick()
 if(e.isTrusted)page.setPointerCapture(e.pointerId)
 try{
  await sessionLayer(index,stillCurrent)
  if(!stillCurrent())return
  session.ready=true
  for(const p of session.points)removeAt(p)
  if(session.done){eraserSession=null;mouseMode()}
 }catch(err){if(stillCurrent()){eraserSession=null;tell(err.message)}}
}
function cancelPenErase(returnMouse){
 const s=eraserSession;if(!s)return
 eraserSession=null
 try{if(s.page.hasPointerCapture(s.id))s.page.releasePointerCapture(s.id)}catch{}
 if(returnMouse&&s.doc===app.pdfDocument)mouseMode()
}
function finishPenErase(){
 const s=eraserSession;if(!s)return
 s.done=true;if(s.ready){eraserSession=null;mouseMode()}
}
for(const type of ['pointermove','pointerup','pointercancel'])window.addEventListener(type,e=>{
 if(!eraserSession||eraserSession.id!==e.pointerId)return
 stop(e)
 const s=eraserSession
 if(type==='pointercancel'){cancelPenErase(true);return}
 if(type==='pointermove'&&e.buttons&&!s.done){if(s.ready)removeAt(e);else s.points.push(e)}
 else if(type==='pointerup')finishPenErase()
 else if(!s.done)cancelPenErase(true)
},true)
window.addEventListener('lostpointercapture',e=>{
 if(rubId===e.pointerId)rubId=null
 if(eraserSession?.id===e.pointerId&&!eraserSession.done)cancelPenErase(true)
},true)
window.addEventListener('blur',()=>{rubId=null;if(eraserSession&&!eraserSession.done)cancelPenErase(true)})

function normalizeScroll(v){
 // Migrate tabs saved in single-page mode before 4.0.
 if(v.scrollMode===3)v.scrollMode=0
 flowLayout()
}
let edgeDelta=0,edgeTime=-Infinity,turnTime=-Infinity,turnDir=0
viewer.addEventListener('wheel',e=>{
 const v=app.pdfViewer
 if(!app.pdfDocument||v.scrollMode!==3||e.ctrlKey||e.metaKey||e.shiftKey||e.altKey||e.defaultPrevented||!e.deltaY||Math.abs(e.deltaX)>Math.abs(e.deltaY)||cutting||active||v.isInPresentationMode)return
 const dir=Math.sign(e.deltaY),limit=viewer.scrollHeight-viewer.clientHeight
 const edge=dir>0?limit-viewer.scrollTop:viewer.scrollTop
 if(edge>2&&limit>18){edgeDelta=0;return}
 e.preventDefault()
 const now=e.timeStamp
 if(now-edgeTime>180||Math.sign(edgeDelta)!==dir)edgeDelta=0
 edgeTime=now
 if(dir===turnDir&&now-turnTime<240)return
 edgeDelta+=e.deltaY*(e.deltaMode===1?16:e.deltaMode===2?viewer.clientHeight:1)
 if(Math.abs(edgeDelta)<36)return
 edgeDelta=0
 if(dir>0?!v.nextPage():!v.previousPage())return
 turnTime=now;turnDir=dir
 const height=viewer.scrollHeight-viewer.clientHeight
 viewer.scrollTop=height<=18?height/2:dir>0?0:height
 v.update()
},{passive:false})
$('pageNumber').addEventListener('change',()=>{
 if(document.activeElement===$('pageNumber'))viewer.focus({preventScroll:true})
})
// Explicitly commit keyboard page entry; change alone can wait for focus loss.
$('pageNumber').addEventListener('keydown',e=>{
 if(e.key==='Enter'){e.preventDefault();viewer.focus({preventScroll:true})}
})

function flowLayout(){
 const v=app.pdfViewer
 viewer.classList.toggle('rotatedFlow',!!v.pagesRotation&&v.scrollMode===0)
}
function centerPage(div){
 if(!div||!viewer.classList.contains('rotatedFlow')||!viewer.clientHeight)return
 const page=div.getBoundingClientRect(),bounds=viewer.getBoundingClientRect()
 if(page.height<=viewer.clientHeight+18){
  const delta=page.top+page.height/2-bounds.top-viewer.clientTop-viewer.clientHeight/2
  if(Math.abs(delta)>.5)viewer.scrollTop+=delta
 }
}
window.federCenterPage=centerPage
// PDF.js normally scales the distance from the first visible page. In the
// rotated layout the whitespace around a small sheet does not scale with it.
window.federZoomAnchor=(div,origin,pan)=>{
 if(!div||!viewer.clientHeight)return null
 if(!viewer.classList.contains('rotatedFlow')){
  // Preserve the exact PDF point beneath a gesture, not the approximate scroll location.
  // Ordinary preset zoom and origins over whitespace retain PDF.js behavior.
  if(!Array.isArray(origin)||app.pdfViewer.scrollMode!==0)return null
  const el=document.elementFromPoint(origin[0],origin[1])?.closest('.page')
  if(!el||!viewer.contains(el))return null
  const page=app.pdfViewer.getPageView(+el.dataset.pageNumber-1),r=el.getBoundingClientRect()
  if(!page?.viewport)return null
  const point=page.viewport.convertToPdfPoint(origin[0]-r.left-el.clientLeft,origin[1]-r.top-el.clientTop)
  return ()=>{
   if(!el.isConnected)return false
   const b=el.getBoundingClientRect(),[x,y]=page.viewport.convertToViewportPoint(...point)
   const left=viewer.scrollLeft+b.left+el.clientLeft+x-origin[0]-(pan?.[0]||0)
   const top=viewer.scrollTop+b.top+el.clientTop+y-origin[1]-(pan?.[1]||0)
   viewer.scrollLeft=left
   viewer.scrollTop=top
   return true
  }
 }
 const prev=div.getBoundingClientRect(),box=viewer.getBoundingClientRect()
 const cx=origin?.[0]??box.left+viewer.clientLeft+viewer.clientWidth/2
 const cy=origin?.[1]??box.top+viewer.clientTop+viewer.clientHeight/2
 const fx=clamp((cx-prev.left)/prev.width,0,1),fy=clamp((cy-prev.top)/prev.height,0,1)
 // A rotated sheet's rounded DOM dimensions need not scale exactly like its PDF viewport.
 // Keep the PDF point for an explicit origin inside the sheet; retain the normalized
 // fallback for whitespace/presets and the existing per-axis center/clamp policy.
 let page,point,adjacent
 if(Array.isArray(origin)){
  page=app.pdfViewer.getPageView(+div.dataset.pageNumber-1)
  if(page?.viewport){
   const x=cx-prev.left-div.clientLeft,y=cy-prev.top-div.clientTop
   if(x>=0&&y>=0&&x<=Math.min(div.clientWidth,page.viewport.width)&&y<=Math.min(div.clientHeight,page.viewport.height))point=page.viewport.convertToPdfPoint(x,y)
  }
  // In continuous rotated flow, the pointer can be on another visible sheet
  // while the viewer's current page remains the larger visible sheet.
  if(!point){
   const hit=document.elementFromPoint(cx,cy)?.closest('.page')
   if(hit&&hit!==div&&viewer.contains(hit)){
    const p=app.pdfViewer.getPageView(+hit.dataset.pageNumber-1),r=hit.getBoundingClientRect()
    if(p?.viewport){
     const x=cx-r.left-hit.clientLeft,y=cy-r.top-hit.clientTop
     if(x>=0&&y>=0&&x<=Math.min(hit.clientWidth,p.viewport.width)&&y<=Math.min(hit.clientHeight,p.viewport.height))adjacent={div:hit,page:p,point:p.viewport.convertToPdfPoint(x,y)}
    }
   }
  }
 }
 return ()=>{
  if(!div.isConnected)return false
  let target=div,targetPage=page,targetPoint=point,r=div.getBoundingClientRect()
  const height=viewer.clientHeight,width=viewer.clientWidth
  // Only choose an adjacent sheet if it will still be oversized. Retain the
  // existing current-sheet centering policy when zooming out to small sheets.
  if(adjacent?.div.isConnected){
   const next=adjacent.div.getBoundingClientRect()
   if(next.height>height+18){target=adjacent.div;targetPage=adjacent.page;targetPoint=adjacent.point;r=next}
  }
  const [x,y]=targetPoint?targetPage.viewport.convertToViewportPoint(...targetPoint):[fx*r.width,fy*r.height]
  const dx=r.left+x+(targetPoint?target.clientLeft:0)-cx-(pan?.[0]||0)
  const dy=r.top+y+(targetPoint?target.clientTop:0)-cy-(pan?.[1]||0)
  const top=r.top-box.top-viewer.clientTop
  const left=viewer.scrollLeft+(r.width<=width?r.left+r.width/2-box.left-viewer.clientLeft-width/2:dx)
  // An exact point on an oversized sheet can legitimately leave another page
  // partially visible. Let the browser clamp to document bounds, not sheet bounds.
  const nextTop=viewer.scrollTop+(r.height<=height+18?top+(r.height-height)/2:targetPoint?dy:clamp(dy,top,top+r.height-height))
  viewer.scrollLeft=left
  viewer.scrollTop=nextTop
  if(r.height<=height+18&&app.pdfViewer.currentPageNumber!==+target.dataset.pageNumber)app.pdfViewer.currentPageNumber=+target.dataset.pageNumber
  return true
 }
}
function sizeFlow(){
 if(!viewer.clientHeight)return
 viewer.style.setProperty('--flow-height',viewer.clientHeight+'px')
 const v=app.pdfViewer
 if(v?.pagesRotation)centerPage(v.getPageView(v.currentPageNumber-1)?.div)
}
new ResizeObserver(sizeFlow).observe(viewer)
sizeFlow()
for(const event of ['scrollmodechanged','pagesinit','rotationchanging'])app.eventBus.on(event,flowLayout)

function centerSingle(){
 viewer.classList.toggle('centerSingle',app.pdfViewer.scrollMode===3)
}
for(const type of ['scrollmodechanged','pagesinit','scalechanging','rotationchanging','pagesloaded'])app.eventBus.on(type,centerSingle)
let manualSave=false,manualSaveDoc=null,manualSaveGeneration=null,saveTimer
function savedFeedback(){
 if(!manualSave)return
 if(!sameSaveDocument(manualSaveDoc,manualSaveGeneration)){manualSave=false;manualSaveDoc=manualSaveGeneration=null;return}
 manualSave=false;manualSaveDoc=manualSaveGeneration=null
 const b=$('write')
 clearTimeout(saveTimer);b.classList.remove('savedNow');void b.offsetWidth
 b.classList.add('savedNow');b.querySelector('span').textContent='Gespeichert'
 saveTimer=setTimeout(()=>{b.classList.remove('savedNow');b.querySelector('span').textContent='Speichern'},1400)
}

for(const kind of ['pointerdown','pointermove','pointerup','pointercancel']){
 window.addEventListener(kind,e=>{
  // A release can target the toolbar or another surface after pointer capture is lost.
  if(e.pointerId===rubId&&(kind==='pointerup'||kind==='pointercancel')){rubId=null;stop(e);return}
  if(e.pointerId===rubId&&kind==='pointermove'&&!e.buttons)rubId=null
  if(!e.target.closest?.('#viewerContainer'))return
  if(e.ctrlKey&&e.pointerType==='mouse')return
  if(kind==='pointerdown'&&((erase&&e.button===0)||(e.pointerType==='pen'&&(e.button===5||e.button===2||(e.buttons&32))))){
   if(!ink()&&!marker()){
    const page=e.target.closest('.page')
    if(!page)return
    stop(e);startPenErase(e,page);return
   }
   rubId=e.pointerId;finishEdit()
   if(e.isTrusted)e.target.closest?.('.page')?.setPointerCapture(e.pointerId)
  }
  if(e.pointerId===rubId){
   e.preventDefault();e.stopImmediatePropagation()
   if(kind==='pointerup'||kind==='pointercancel')rubId=null
   else removeAt(e)
  }
 },{capture:true,passive:false})
}
$('viewerContainer').addEventListener('input',e=>{if(e.target.closest?.('.annotationLayer'))cutUndo=cutRedo=null;changed()},true)
window.addEventListener('keydown',e=>{
 const fileShortcut=(e.ctrlKey||e.metaKey)&&['o','s'].includes(e.key.toLowerCase())
 if(e.isComposing||composingText){
  if(fileShortcut)e.stopImmediatePropagation()
  return
 }
 if(document.querySelector('dialog[open]')){
  if(fileShortcut){e.preventDefault();e.stopImmediatePropagation()}
  return
 }
 if(e.key==='Escape'){hide();if(cutting)cancelCut();erase=false;state()}
 if(e.target.closest?.('#settings,#welcome input'))return
 if(e.key==='Enter'&&cutting){e.preventDefault();advance();return}
 if(!e.ctrlKey)return
 const action={o:'open',s:'write'}[e.key.toLowerCase()]
 if(action){e.preventDefault();e.stopImmediatePropagation();if(e.shiftKey&&action==='write')save(false,true);else $(action).click()}
},true)
let frame,box,origin,drag,cutPage,preview,cutData,cutbar,block=false,cutUndo,cutRedo,cutEpoch=0,cutWork=null
const clamp=(v,min,max)=>Math.max(min,Math.min(max,v))
function releaseCutWork(work){
 if(cutWork!==work)return
 cutWork=null;block=false;work.outer.inert=work.outerInert;work.bar.inert=work.barInert
}
function cancelCut(scheduleAfter=true){
 if(block)return
 cutEpoch++
 cutting=false;drag=box=origin=cutData=null
 if(preview){preview.width=preview.height=0}
 frame?.remove();$('sourceBox')?.remove();cutbar?.remove()
 frame=cutPage=cutbar=preview=null
 document.body.classList.remove('cutting');state();if(scheduleAfter)schedule()
}
function abortCutForFileOpen(){
 if(!cutting&&!block&&!drag&&!cutbar)return
 if(cutWork)releaseCutWork(cutWork)
 cancelCut(false)
}
$('cut').onclick=()=>{
 if(cutting){cancelCut();return}
 if(busy)return tell('Speicherung läuft noch')
 if(!app.pdfDocument||!fileOriginalReady())return
 if(app.pdfThumbnailViewer?.hasStructuralChanges())return tell('Nach Seitenänderungen zuerst speichern und neu öffnen.')
 cutEpoch++
 finishEdit();erase=false;hide()
 if(app.pdfDocument)app.pdfViewer.annotationEditorMode={mode:0}
 cutting=true;document.body.classList.add('cutting');state()
 cutbar=document.createElement('div');cutbar.id='cutbar'
 cutbar.innerHTML='<span id="hint">Rahmen aufziehen und anpassen</span>'+button('accept','move','Ausschneiden')+button('cancel','x','','Abbrechen (Esc)')
 document.body.append(cutbar);$('cancel').onclick=cancelCut;$('accept').onclick=advance
 $('accept').disabled=true
}
function dims(){
 const r=cutPage.getBoundingClientRect()
 return {x:r.left+cutPage.clientLeft,y:r.top+cutPage.clientTop,w:cutPage.clientWidth,h:cutPage.clientHeight}
}
function place(el,b){
 Object.assign(el.style,{left:b.x*100+'%',top:b.y*100+'%',width:b.w*100+'%',height:b.h*100+'%'})
}
function paint(){
 place(frame,box)
 $('accept').disabled=box.w*cutPage.clientWidth<7||box.h*cutPage.clientHeight<7
}
function point(e){
 const d=dims()
 return [clamp((e.clientX-d.x)/d.w,0,1),clamp((e.clientY-d.y)/d.h,0,1)]
}
window.addEventListener('pointerdown',e=>{
 if(e.ctrlKey||!cutting||block||e.button!==0||drag)return
 const page=e.target.closest?.('.page')
 if(!page)return
 e.stopImmediatePropagation();e.preventDefault()
 const inside=e.target.closest?.('#cropframe')
 if(origin&&!inside)return
 cutPage=page
 const [x,y]=point(e)
 if(!inside){
  frame?.remove();frame=document.createElement('div');frame.id='cropframe'
  for(const pos of ['nw','n','ne','e','se','s','sw','w']){
   const h=document.createElement('b');h.dataset.pos=pos;h.style.left=(pos.includes('w')?0:pos.includes('e')?100:50)+'%';h.style.top=(pos.includes('n')?0:pos.includes('s')?100:50)+'%';h.style.cursor=pos+'-resize';frame.append(h)
  }
  page.append(frame);box={x,y,w:0,h:0};paint()
 }
 drag={x,y,id:e.pointerId,dir:inside?e.target.dataset.pos||'move':'se',start:{...box},fresh:!inside}
 if(e.isTrusted)page.setPointerCapture(e.pointerId)
},true)
function cancelCropDrag(){
 if(!drag)return
 const g=drag;drag=null
 if(g.fresh){frame?.remove();frame=box=null;if($('accept'))$('accept').disabled=true}
 else{box={...g.start};paint()}
}
window.addEventListener('lostpointercapture',e=>{if(drag?.id===e.pointerId)cancelCropDrag()},true)
window.addEventListener('blur',cancelCropDrag)
for(const k of ['pointermove','pointerup','pointercancel'])window.addEventListener(k,e=>{
 if(!drag||drag.id!==e.pointerId)return
 e.stopImmediatePropagation();e.preventDefault()
 if(k==='pointercancel'||k==='pointermove'&&!(e.buttons&1)){cancelCropDrag();return}
 const [x,y]=point(e),{start:s,dir}=drag
 if(dir==='move'){box.x=clamp(s.x+x-drag.x,0,1-s.w);box.y=clamp(s.y+y-drag.y,0,1-s.h)}
 else{
  const l=dir.includes('w')?x:s.x,r=dir.includes('e')?x:s.x+s.w,t=dir.includes('n')?y:s.y,b=dir.includes('s')?y:s.y+s.h
  box={x:Math.min(l,r),y:Math.min(t,b),w:Math.abs(l-r),h:Math.abs(t-b)}
 }
 paint()
 if(k!=='pointermove')drag=null
},true)
function pdfBox(b,v){
 const a=v.convertToPdfPoint(b.x*v.width,b.y*v.height),z=v.convertToPdfPoint((b.x+b.w)*v.width,(b.y+b.h)*v.height)
 return {x:Math.min(a[0],z[0]),y:Math.min(a[1],z[1]),width:Math.abs(a[0]-z[0]),height:Math.abs(a[1]-z[1])}
}
async function shiftPdf(bytes,num,from,to){
 const {PDFDocument,PDFName,rgb,PDFArray,PDFNumber}=PDFLib,N=PDFName.of
 const pdf=await PDFDocument.load(bytes,{updateMetadata:false}),page=pdf.getPage(num-1),node=page.node
 const dx=to.x-from.x,dy=to.y-from.y
 const annots=node.Annots()
 function translate(arr){
  if(!(arr instanceof PDFArray))return
  for(let i=0;i<arr.size();i++){
   const a=arr.lookup(i)
   if(a instanceof PDFArray)translate(a)
   if(a instanceof PDFNumber)arr.set(i,PDFNumber.of(a.asNumber()+(i%2?dy:dx)))
  }
 }
 for(let i=0;i<(annots?.size()||0);i++){
  const a=annots.lookup(i),r=a.lookup(N('Rect'))
  if(!r||r.size()!==4)continue
  const [x,y,X,Y]=r.asArray().map(n=>n.asNumber())
  if(x>=from.x-1&&X<=from.x+from.width+1&&y>=from.y-1&&Y<=from.y+from.height+1){
   for(const key of ['Rect','QuadPoints','InkList','Vertices','L','CL'])translate(a.lookup(N(key)))
  }
 }
 let fragment
 if(node.Contents()){
  const {x,y,width,height}=from
  node.normalize()
  const original=node.Contents()
  node.set(N('Contents'),original.clone())
  fragment=await pdf.embedPage(page,{left:x,bottom:y,right:x+width,top:y+height},[1,0,0,1,-x,-y])
  await fragment.embed()
  const resources=node.Resources().clone()
  resources.set(N('XObject'),resources.lookup(N('XObject')).clone())
  node.set(N('Resources'),resources)
 }
 for(const b of [from,to])page.drawRectangle({...b,color:rgb(1,1,1),borderWidth:0})
 if(fragment)page.drawPage(fragment,to)
 return pdf.save({useObjectStreams:false,updateFieldAppearances:false})
}
async function reloadBytes(bytes,num,generation){
 if(generation!==fileOpenGeneration||!app.pdfDocument)return false
 const scale=app.pdfViewer.currentScaleValue,rot=app.pdfViewer.pagesRotation,top=$('viewerContainer').scrollTop
 // PDF.js may transfer its input buffer. Preserve the caller's cut/undo bytes.
 await app.open({data:bytes.slice(),filename:docName})
 if(generation!==fileOpenGeneration)return false
 const reopened=app.pdfDocument
 if(!reopened)throw Error(tr('Datei noch nicht bereit.'))
 await app.pdfViewer.firstPagePromise
 if(generation!==fileOpenGeneration||app.pdfDocument!==reopened)return false
 releaseActiveFileUrl()
 app.pdfViewer.pagesRotation=rot;app.pdfViewer.currentScaleValue=scale;app.page=num
 $('viewerContainer').scrollTop=top
 changed();return true
}
async function advance(){
 if(!frame||!box||block||$('accept').disabled||!app.pdfDocument)return
 const work={epoch:cutEpoch,generation:fileOpenGeneration,doc:app.pdfDocument,frame,page:cutPage,bar:cutbar,outer:$('outerContainer'),barInert:cutbar.inert,outerInert:$('outerContainer').inert}
 cutWork=work;block=true;work.bar.inert=true;work.outer.inert=true
 const ownsFile=()=>cutWork===work&&cutEpoch===work.epoch&&fileOpenGeneration===work.generation
 const ownsSource=()=>ownsFile()&&app.pdfDocument===work.doc&&frame===work.frame&&cutPage===work.page
 let localPreview=null
 try{
  const num=+work.page.dataset.pageNumber,v=app.pdfViewer.getPageView(num-1).viewport
  if(!origin){
   $('hint').textContent='Vorschau wird erstellt …'
   const sourceBytes=await original()
   if(!ownsSource())return
   const pdfjs=await import('../build/pdf.mjs')
   if(!ownsSource())return
   const load=pdfjs.getDocument({data:sourceBytes.slice()})
   try{
    const pdf=await load.promise
    if(!ownsSource())return
    const page=await pdf.getPage(num)
    if(!ownsSource())return
    const pv=page.getViewport({rotation:v.rotation,scale:Math.min(v.scale*1.5,3600*v.scale/Math.max(v.width,v.height))})
    localPreview=document.createElement('canvas')
    localPreview.width=Math.ceil(pv.width*box.w);localPreview.height=Math.ceil(pv.height*box.h)
    await page.render({canvasContext:localPreview.getContext('2d'),viewport:pv,transform:[1,0,0,1,-pv.width*box.x,-pv.height*box.y]}).promise
   }finally{await load.destroy()}
   if(!ownsSource())return
   cutData=sourceBytes;preview=localPreview;localPreview=null
   origin={...box}
   const source=document.createElement('div');source.id='sourceBox';place(source,origin);cutPage.append(source)
   frame.replaceChildren(preview);frame.classList.add('lifted')
   $('hint').textContent='Inhalt an die Zielstelle ziehen'
   $('accept').innerHTML=icons.check+'Übernehmen'
  }else{
   $('hint').textContent='Verschiebe Inhalt …'
   const before=cutData
   const moved=await shiftPdf(before,num,pdfBox(origin,v),pdfBox(box,v))
   if(!ownsSource())return
   cutUndo={before,after:moved,num,owner:work.generation,document:work.doc};cutRedo=null
   const reloaded=await reloadBytes(moved,num,work.generation)
   if(!ownsFile())return
   if(!reloaded){releaseCutWork(work);cancelCut(false);tell(tr('Datei noch nicht bereit.'));return}
   cutUndo.document=app.pdfDocument
   releaseCutWork(work);cancelCut();tell('Bereich verschoben')
  }
 }catch(err){if(ownsFile()){releaseCutWork(work);cancelCut();tell('Schneider: '+err.message)}}
 finally{if(localPreview){localPreview.width=localPreview.height=0}releaseCutWork(work)}
}
async function historyStep(redo){
 if(cutting||batchBusy||!app.pdfDocument)return
 const grouped=members.length>0;clearMulti();clearPick()
 let item=redo?cutRedo:cutUndo
 if(item&&item.owner!==fileOpenGeneration){cutUndo=cutRedo=null;return}
 if(item&&item.document!==app.pdfDocument){cutUndo=cutRedo=null;item=null}
 if(!item||ui()?.federCan(redo)){ui()?.[redo?'redo':'undo']();if(grouped)mouseMode();return}
 if(busy)return
 const generation=fileOpenGeneration,epoch=++cutEpoch
 cutting=true
 try{
  if(!await reloadBytes(redo?item.after:item.before,item.num,generation)||generation!==fileOpenGeneration||epoch!==cutEpoch)return
  item.document=app.pdfDocument;cutUndo=redo?item:null;cutRedo=redo?null:item
 }catch(e){if(generation===fileOpenGeneration&&epoch===cutEpoch)tell(e.message)}
 finally{if(epoch===cutEpoch){cutting=false;state()}}
}
$('undo').onclick=()=>historyStep(false);$('redo').onclick=()=>historyStep(true)
window.addEventListener('keydown',e=>{
 if(!e.ctrlKey||document.querySelector('dialog[open]')||e.target.closest?.('input,textarea,[contenteditable=true]'))return
 if(['z','y'].includes(e.key.toLowerCase())&&(cutUndo||cutRedo)){
  e.stopImmediatePropagation();e.preventDefault();historyStep(e.key.toLowerCase()==='y'||e.shiftKey)
 }
},true)



home.innerHTML=`<div id="landing"><svg viewBox="0 0 48 48" aria-hidden="true"><rect x="1" y="1" width="46" height="46" rx="10" fill="var(--f-selected)" stroke="var(--f-line)"/><path fill="currentColor" d="M10 38 15 21 38 10 29 33 10 38Z"/><path stroke="var(--f-selected)" stroke-width="2" d="m10 38 15-15"/><circle cx="25" cy="23" r="2.5" fill="var(--f-selected)"/></svg><h1>Feder PDF</h1><p>Zieh eine PDF hierher oder wähle sie aus.</p><button id="landingOpen">PDF öffnen <kbd>Strg + O</kbd></button></div>`
const modal=id=>{const d=document.createElement('dialog');d.id=id;d.className='fmodal';document.body.append(d);return d}
window.addEventListener('keydown',e=>{
 if(e.key!=='Escape'||e.isComposing)return
 const dlg=[...document.querySelectorAll('dialog[open]')].at(-1)
 if(!dlg?.matches('.fmodal,#printDesk')||dlg.id==='federModal')return
 e.preventDefault();e.stopImmediatePropagation();dlg.close()
},true)
const settings=modal('settings')
$('landingOpen').onclick=()=>$('open').click()
home.ondragover=e=>e.preventDefault()
function menu(anchor,items){
 hide();panel.innerHTML='';panel.hidden=false
 for(const [text,fn] of items){const b=document.createElement('button');b.textContent=text;b.onclick=()=>{hide();fn()};panel.append(b)}
 const r=anchor.getBoundingClientRect();panel.style.left=Math.min(innerWidth-panel.offsetWidth-10,r.left)+'px'
 panel.style.top=Math.max(4,Math.min(innerHeight-panel.offsetHeight-8,r.bottom))+'px'
}
window.addEventListener('storage',e=>{
 if(e.key==='federAuto'||e.key==='saveDelay'){autosave=localStorage.federAuto!=='off';autoDue=0;schedule();status(dirty?'Geändert':autosave?'Auto aktiv':'Auto aus')}
 if(e.key==='federScale')scale()
 if(e.key==='textColor'&&!focusEditor){txtColor=preferredColor();syncFormat()}
})

const sections=[['view','Ansicht','settings-2'],['tool','Werkzeuge','pen-line'],['save','Speichern','save'],['keys','Tastenkürzel','type']]
const opts=values=>values.map(([v,t])=>'<option value="'+v+'">'+t+'</option>').join('')
const field=(id,label,values)=>'<label>'+label+'<select id="'+id+'">'+opts(values)+'</select></label>'
const scheme=matchMedia('(prefers-color-scheme: dark)')
function appearance(){
 const d=document.documentElement.dataset,t=localStorage.federTheme||'dark'
 d.skin=t==='system'?(scheme.matches?'dark':'light'):t==='light'?'light':'dark'
 d.tools=localStorage.federToolLabels||'auto'
 d.paperDesk=localStorage.federCanvas||'neutral'
 d.saveDetail=localStorage.federSaveDetail||'short'
 if(globalThis.chrome?.webview)send('theme:'+d.skin)
}
appearance();scheme.addEventListener('change',appearance)
window.addEventListener('storage',e=>{
 if(e.key===null||['federTheme','federToolLabels','federCanvas','federSaveDetail'].includes(e.key))appearance()
 if(e.key==='federSaveDetail')status(busy?'Speichern …':dirty?'Geändert':autosave?'Auto aktiv':'Auto aus')
 if(e.key==='textSize'&&!focusEditor){txtSize=+(localStorage.textSize||14);$('fontPt').value=txtSize;if(isText())textParam(11,txtSize)}
})
$('prefs').onclick=()=>{
 settings.setAttribute('aria-labelledby','prefsTitle')
 settings.innerHTML='<div class="head studioHead"><div><h2 id="prefsTitle">Einstellungen</h2><p>Ansicht, Werkzeuge und Speicherung</p></div>'+button('exitPrefs','x','','Schliessen')+'</div>'+
 '<div class="preferencesBody"><nav aria-label="Einstellungsbereiche">'+sections.map(([id,name,icon])=>'<button data-section="'+id+'" aria-controls="pref-'+id+'">'+icons[icon]+name+'</button>').join('')+'</nav><div class="preferencePanels">'+
 '<section id="pref-view"><h3>Ansicht</h3>'+
 field('locale','Sprache der Oberfläche',[['de','Deutsch'],['en','English'],['fr','Français'],['it','Italiano'],['es','Español']])+'<p>Die Sprache wird nach dem Neustart angewendet.</p>'+
 field('scheme','Farbschema',[['dark','Dunkel'],['light','Hell'],['system','Wie Windows']])+
 field('size','Grösse der Oberfläche',[90,100,110,125,140,160].map(n=>[n,n+' %']))+
 field('workSurface','Hintergrund hinter der PDF',[['neutral','Neutral'],['light','Hellgrau'],['dark','Dunkelgrau']])+
 field('toolLabels','Werkzeugleiste',[['auto','Automatisch'],['icons','Nur Symbole']])+
 field('zoomPref','Zoom beim Öffnen',[['','Letzte Ansicht'],['auto','Automatisch'],['page-width','Seitenbreite'],['page-fit','Ganze Seite'],['1','100 %']])+'</section>'+
 '<section id="pref-tool" hidden><h3>Werkzeuge</h3><p>Vorgaben für neue Textfelder. Bestehende Anmerkungen bleiben unverändert.</p>'+
 '<label>Textgrösse (pt)<input id="defaultTextSize" type="number" min="4" max="144" required></label>'+field('defaultTextColor','Textfarbe',colors.map((c,i)=>[c,names[i]]))+'</section>'+
 '<section id="pref-save" hidden><h3>Speichern</h3><label class="check autoSetting"><input type="checkbox" id="auto"><span><strong>Autospeichern</strong><small>Änderungen automatisch im Original-PDF speichern.</small></span></label>'+
 field('after','Pause bis zum Autospeichern',[3,5,10,15,30,60,120,300].map(n=>[n,n<60?n+' Sekunden':n/60+(n===60?' Minute':' Minuten')]))+
 field('savedInfo','Anzeige nach dem Speichern',[['short','Status mit Uhrzeit'],['date','Status mit Datum und Uhrzeit'],['status','Nur Status']])+
 '<h3>Versionsverlauf</h3><p id="usage">Speicher wird geprüft …</p><div class="two"><label>Sicherungen je PDF<input id="keep" type="number" min="1" max="30" required disabled></label>'+
 '<label>Speicher pro PDF (MiB)<input id="mib" type="number" min="16" max="4096" required disabled></label></div><p>Beim nächsten Speichern werden ältere Stände über dem Limit entfernt. Mindestens eine Sicherung bleibt.</p></section>'+
 '<section id="pref-keys" hidden><h3>Tastenkürzel</h3><p>Klicke ein Feld an und drücke eine Taste. Mit Entf entfernst du die Belegung.</p><div id="keyGrid"></div><p id="keyWarning" role="alert"></p>'+
 '<p><kbd>Strg</kbd> + Doppelklick fügt ein Textfeld ein. <kbd>Strg + S</kbd> speichert, <kbd>Strg + Z</kbd> macht rückgängig.</p>'+
 '<div class="keyActions"><button id="resetKeys">Standardkürzel einsetzen</button><button id="showLog">Diagnose (F8)</button></div></section></div></div>'+
 '<footer><span>Feder PDF '+FEDER_VERSION+'</span><div><button id="checkUpdates" type="button">Nach Updates suchen</button>'+button('copy','copy','Kopie speichern')+'<button class="solid" id="okPrefs">Übernehmen</button></div></footer>'
 const nav=[...settings.querySelectorAll('[data-section]')],content=settings.querySelector('.preferencePanels')
 function show(id){
  for(const n of nav){
   const on=n.dataset.section===id
   if(on)n.setAttribute('aria-current','true');else n.removeAttribute('aria-current')
   $(n.getAttribute('aria-controls')).hidden=!on
  }
  content.scrollTop=0
 }
 for(const n of nav)n.onclick=()=>show(n.dataset.section)
 show('view')
 const applyKeys=bindKeys(),auto=$('auto')
 $('locale').value=globalThis.FEDER_LANGUAGE_CHOICE||globalThis.FEDER_LANGUAGE||'de'
 for(const [id,value] of Object.entries({scheme:localStorage.federTheme||'dark',size:localStorage.federScale||100,workSurface:localStorage.federCanvas||'neutral',
   toolLabels:localStorage.federToolLabels||'auto',zoomPref:localStorage.startZoom||'',savedInfo:localStorage.federSaveDetail||'short',
   after:localStorage.saveDelay||3,defaultTextColor:preferredColor()}))$(id).value=value
 $('defaultTextSize').value=+(localStorage.textSize||14)
 auto.checked=autosave
 const syncAuto=()=>{
  $('after').disabled=!auto.checked
  const navSave=settings.querySelector('[data-section="save"]')
  navSave.dataset.auto=auto.checked?'an':'aus'
  navSave.setAttribute('aria-label',tr('Speichern – Autospeichern '+navSave.dataset.auto));navSave.dataset.autoLabel=auto.checked?({en:'ON',fr:'ACTIF',it:'SÌ',es:'SÍ'}[globalThis.FEDER_LANGUAGE]||'AN'):({en:'OFF',fr:'INACTIF',it:'NO',es:'NO'}[globalThis.FEDER_LANGUAGE]||'AUS')
 }
 auto.onchange=syncAuto;syncAuto()
 $('exitPrefs').onclick=()=>settings.close()
 $('checkUpdates').onclick=()=>{settings.close();send('checkUpdates')}
 $('copy').hidden=!app.pdfDocument;$('copy').onclick=()=>{settings.close();save(false,true)}
 $('okPrefs').onclick=()=>{
  for(const [id,section] of [['defaultTextSize','tool'],['keep','save'],['mib','save']]){
   const f=$(id);if(!f.disabled&&!f.validity.valid){show(section);f.reportValidity();return}
  }
  applyKeys()
  const previousScale=localStorage.federScale||'100'
  localStorage.federScale=$('size').value;autosave=auto.checked;localStorage.federAuto=autosave?'on':'off'
  localStorage.saveDelay=$('after').value;localStorage.startZoom=$('zoomPref').value
  localStorage.federTheme=$('scheme').value;localStorage.federToolLabels=$('toolLabels').value
  localStorage.federCanvas=$('workSurface').value;localStorage.federSaveDetail=$('savedInfo').value
  if(!$('keep').disabled)send('limits:'+$('keep').value+','+$('mib').value)
  const newColor=$('defaultTextColor').value
  localStorage.textColor=newColor;localStorage.textSize=txtSize=+$('defaultTextSize').value
  if(!focusEditor){txtColor=newColor;$('fontPt').value=txtSize;if(isText()){textParam(11,txtSize);textParam(12,txtColor);syncFormat()}}
  const chosenLanguage=$('locale').value
  settings.close();appearance();if(previousScale!==localStorage.federScale)scale()
  if(chosenLanguage!==(globalThis.FEDER_LANGUAGE_CHOICE||globalThis.FEDER_LANGUAGE||'de')){
   // Older platform hosts may not yet return authoritative preferences.
   if(!globalThis.FEDER_LANGUAGE_AUTHORITATIVE)globalThis.FEDER_LANGUAGE_CHOICE=chosenLanguage
   send('language:'+chosenLanguage)
  }
  autoDue=0;schedule();status(dirty?'Geändert':autosave?'Auto aktiv':'Auto aus')
 }
 settings.showModal();send('usage')
}


function updateUsage(m){
 if(!settings.open)return
 $('usage').textContent='Alle Sicherungen auf diesem PC belegen '+(m.bytes/1048576).toLocaleString(federLocale,{maximumFractionDigits:1})+' MiB.'
 $('keep').value=m.limits[0];$('mib').value=m.limits[1];$('keep').disabled=$('mib').disabled=false
}
let resumeSpot=null,locationTimer
function spot(){
 if(!app.pdfDocument||resumeSpot)return resumeSpot
 const v=app.pdfViewer,l=v._location
 if(!l)return null
 return {page:l.pageNumber,left:l.left,top:l.top,rotation:v.pagesRotation,single:v.scrollMode===3,zoom:v.currentScaleValue}
}
window.federBusy=()=>!!restorePending||busy||block||batchBusy||!!objectDrag||!!multiDrag||!!straight||!!active||!!textMove||!!textWidthDrag||composingText||!!ui()?.federHasPendingImage
window.federTabState=()=>({dirty:window.federDirty(),spot:spot()})
app.eventBus.on('updateviewarea',()=>{
 clearTimeout(locationTimer)
 locationTimer=setTimeout(()=>{const v=spot();if(v&&!resumeSpot)send('spot:'+JSON.stringify(v))},230)
})
app.eventBus.on('documentinit',()=>{
 const s=resumeSpot
 if(!s){normalizeScroll(app.pdfViewer);if(localStorage.startZoom)setTimeout(()=>app.pdfViewer.currentScaleValue=localStorage.startZoom,50);return}
 setTimeout(()=>{
  const v=app.pdfViewer
  if(s.rotation!=null)v.pagesRotation=s.rotation
  normalizeScroll(v)
  if(s.zoom)v.currentScaleValue=s.zoom
  v.scrollPageIntoView({pageNumber:Math.max(1,Math.min(s.page,app.pagesCount)),destArray:[null,{name:"XYZ"},s.left,s.top,null],allowNegativeOffset:true,ignoreDestinationZoom:true})
  if(s.single)centerPage(v.getPageView(v.currentPageNumber-1)?.div)
  resumeSpot=null
 },130)
})
const format=document.createElement('div')
format.id='format';format.hidden=true;bar.after(format)
format.innerHTML=button('bold','bold','','Fett (Strg+B)')+button('italic','italic','','Kursiv (Strg+I)')+button('underline','underline','','Unterstreichen (Strg+U)')+button('strikeThrough','strikethrough','','Durchstreichen')+'<button id="superscript" title="Hochgestellt" aria-label="Hochgestellt" aria-pressed="false">x²</button><button id="subscript" title="Tiefgestellt" aria-label="Tiefgestellt" aria-pressed="false">x₂</button>'+'<input type="number" aria-label="Schriftgröße in Punkt" title="Schriftgröße in Punkt" id="fontPt" step="1" min="4" max="144" value="14"><small>pt</small>'
var focusEditor;let txtSize=+(localStorage.textSize||14),txtColor=preferredColor()
const isText=()=>app.pdfViewer?.annotationEditorMode===3
function textParam(type,value){
 app.eventBus.dispatch('switchannotationeditorparams',{source:format,type,value})
}
function syncFormat(){
 const on=isText()
 format.hidden=!on;document.body.classList.toggle('formatting',on);state()
 if(!on){txtColor=preferredColor();focusEditor=null;for(const b of format.querySelectorAll('button.on')){b.classList.remove('on');if(b.hasAttribute('aria-pressed'))b.setAttribute('aria-pressed','false')}}
 for(const dot of format.querySelectorAll('.textdot'))dot.classList.toggle('on',dot.dataset.c===txtColor)
}
for(const [i,c] of colors.entries()){
 const d=document.createElement('button');d.className='textdot';d.title=names[i];d.style.backgroundColor=c;d.dataset.c=c
 d.setAttribute('aria-label',names[i])
 d.onclick=()=>{
  txtColor=localStorage.textColor=c
  const selected=ui()?.firstSelectedEditor
  const ed=focusEditor?.div?.isConnected&&focusEditor.isInEditMode()?focusEditor:
     selected?.editorType==='freetext'&&selected.div?.isConnected?selected:null
  if(ed?.isInEditMode()&&ed.isEmpty()){
   ed.color=c;ed.onUpdatedColor();ed.editorDiv.focus({preventScroll:true})
  }else if(ed){
   const sel=getSelection(),inside=ed.isInEditMode()&&sel?.rangeCount&&!sel.isCollapsed&&
     ed.editorDiv.contains(sel.anchorNode)&&ed.editorDiv.contains(sel.focusNode)
   if(inside){document.execCommand('foreColor',false,c);changed()}
   else if(ed.federRecolorAll(c))changed()
   window.federFocus(ed);txtColor=c
  }else textParam(12,c)
  syncFormat()
 }
 format.append(d)
}
$('fontPt').value=txtSize
$('fontPt').onchange=()=>{
 txtSize=Math.min(144,Math.max(4,Math.round(+$('fontPt').value||14)));localStorage.textSize=txtSize
 $('fontPt').value=txtSize
 if(focusEditor?.div?.isConnected)focusEditor.updateParams(11,txtSize)
 else textParam(11,txtSize)
}
$('fontPt').onkeydown=e=>{e.stopPropagation();if(e.key==='Enter')$('fontPt').blur()}
format.onmousedown=e=>{if(e.target.closest?.('button'))e.preventDefault()}
format.onpointerdown=e=>{if(e.target.closest?.('button')){e.stopPropagation();e.preventDefault()}}
for(const cmd of ['bold','italic','underline','strikeThrough','superscript','subscript'])$(cmd).onclick=()=>{
 const ed=document.activeElement?.closest('.freeTextEditor')?.federEditor||focusEditor
 if(!ed?.div?.isConnected)return tell('Klicke zuerst in ein Textfeld')
 if(!ed.isInEditMode())ed.enterInEditMode()
 ed.editorDiv.focus({preventScroll:true})
 document.execCommand(cmd);changed();syncScriptStates()
}
function syncScriptStates(){
 for(const cmd of ['superscript','subscript']){
  const on=document.queryCommandState(cmd)
  $(cmd).classList.toggle('on',on);$(cmd).setAttribute('aria-pressed',String(on))
 }
}
document.addEventListener('selectionchange',()=>{
 if(!focusEditor?.isInEditMode()||!focusEditor.editorDiv.contains(getSelection()?.anchorNode))return
 const rgb=document.queryCommandValue('foreColor')?.match(/\d+/g)
 if(rgb?.length===3){
  const selectedColor='#'+rgb.map(n=>Number(n).toString(16).padStart(2,'0')).join('')
  for(const dot of format.querySelectorAll('.textdot'))dot.classList.toggle('on',dot.dataset.c===selectedColor)
 }
 for(const cmd of ['bold','italic','underline','strikeThrough'])$(cmd).classList.toggle('on',document.queryCommandState(cmd))
 syncScriptStates()
})
window.federFocus=ed=>{
 addTextFrame(ed)
 focusEditor=ed
 $('fontPt').value=ed.propertiesToUpdate.find(v=>v[0]===11)?.[1]||txtSize
 txtColor=ed.color;syncFormat()
}
window.readRuns=el=>{
 const walker=document.createTreeWalker(el,NodeFilter.SHOW_TEXT),spans=[],styles=new WeakMap()
 // Style reads are stable during this synchronous traversal. Read each
 // element once; font weight/style are inherited computed values, so an
 // explicit normal span inside bold/italic must not inherit the outer bit.
 const styleFor=node=>{let css=styles.get(node);if(!css){css=getComputedStyle(node);styles.set(node,css)}return css}
 const baseColor=styleFor(el).color
 let n=0
 while(walker.nextNode()){
  let t=walker.currentNode,flags=0
  n+=t.data.replace(/[\r\n]/g,'').length
  const effective=styleFor(t.parentElement)
  if(effective.fontStyle==='italic')flags|=8
  if(+effective.fontWeight>=600)flags|=1
  // Decoration propagates through inline descendants rather than inheriting
  // as a computed property. Numeric script alignment also needs its wrapper.
  for(let p=t.parentElement;p&&p!==el;p=p.parentElement){
   const css=styleFor(p)
   if(css.textDecorationLine.includes('underline'))flags|=2
   if(css.textDecorationLine.includes('line-through'))flags|=4
   if(!(flags&0x60000000)){
    if(p.tagName==='SUP'||css.verticalAlign==='super')flags|=0x20000000
    else if(p.tagName==='SUB'||css.verticalAlign==='sub')flags|=0x40000000
   }
  }
  const color=effective.color
  if(color!==baseColor){
   const [r,g,b]=color.match(/\d+/g).map(Number)
   flags|=16|(r<<21)|(g<<13)|(b<<5)
  }
  if(spans.at(-1)?.[1]===flags)spans.at(-1)[0]=n
  else spans.push([n,flags])
 }
 return spans.some(a=>a[1])?spans:[]
}
window.paintRuns=(el,text,runs)=>{
 el.replaceChildren();let k=0,i=0
 for(const line of text.split('\n')){
  const div=document.createElement('div');el.append(div)
  if(!line)div.append(document.createElement('br'))
  for(let pos=0;pos<line.length;){
   while(i<runs.length&&k>=runs[i][0])i++
   const bits=runs[i]?.[1]||0,n=Math.min(line.length-pos,i<runs.length?runs[i][0]-k:line.length)
   let parent=div
   for(const [flag,tag] of [[1,'b'],[2,'u'],[4,'strike'],[8,'i']])if(bits&flag){const child=document.createElement(tag);parent.append(child);parent=child}
   if(bits&16){
    const f=document.createElement('font');f.color='#'+((bits>>>5)&0xffffff).toString(16).padStart(6,'0');parent.append(f);parent=f
   }
   if(bits&0x60000000){
    const child=document.createElement(bits&0x20000000?'sup':'sub');parent.append(child);parent=child
   }
   parent.append(document.createTextNode(line.slice(pos,pos+n)));pos+=n;k+=n
  }
 }
}
const editingBox=t=>t?.closest?.('.freeTextEditor .internal[contenteditable=true]')
// Preserve a live text editor and its caret across external window switches.
// Never steal focus after an in-document click or a document/tool change.
let suspendedText=null
function rememberExternalTextFocus(box){
 const ed=box?.closest('.freeTextEditor')?.federEditor
 if(!ed?.isInEditMode()||!box.isConnected)return
 const sel=getSelection(),range=sel?.rangeCount&&box.contains(sel.anchorNode)&&box.contains(sel.focusNode)?{
  anchor:sel.anchorNode,a:sel.anchorOffset,focus:sel.focusNode,f:sel.focusOffset}:null
 suspendedText={ed,box,doc:app.pdfDocument,range:range||(suspendedText?.ed===ed?suspendedText.range:null)}
}
window.addEventListener('focusout',e=>{
 if(!e.relatedTarget)rememberExternalTextFocus(editingBox(e.target))
},true)
window.addEventListener('blur',e=>{
 if(e.target!==window)return
 rememberExternalTextFocus(editingBox(document.activeElement))
},true)
window.addEventListener('pointerdown',()=>{suspendedText=null},true)
window.addEventListener('focus',e=>{
 if(e.target!==window)return
 const saved=suspendedText;suspendedText=null
 if(!saved||saved.doc!==app.pdfDocument||!saved.box.isConnected||!saved.ed.isInEditMode()||!isText())return
 const {box,range}=saved
 if(document.activeElement!==box&&document.activeElement!==document.body&&document.activeElement!==document.documentElement)return
 box.focus({preventScroll:true})
 if(range&&box.contains(range.anchor)&&box.contains(range.focus))try{getSelection().setBaseAndExtent(range.anchor,range.a,range.focus,range.f)}catch{}
},true)

// Rich clipboard: only Feder's normalized text markup is imported. Never insert
// arbitrary clipboard HTML, attributes, styles, scripts or embedded media.
const richClipboardType='application/x-feder-rich-text'
function richWrap(node,out,blocks=true){
 const tag=node.tagName,style=node.style
 if(blocks&&(tag==='DIV'||tag==='P')){const el=document.createElement('div');out.append(el);out=el}
 // Preserve supported explicit resets as well as positive formatting.
 // Feder renders b/strong bold; a child span may explicitly reset that
 // inherited weight (or italic) when only part of a selection is unstyled.
 const normalWeight=tag!=='B'&&tag!=='STRONG'&&(style.fontWeight?
  style.fontWeight==='normal'||(/^\d+$/.test(style.fontWeight)&&+style.fontWeight<600):
  node.classList?.contains('federNormalWeight'))
 const normalItalic=style.fontStyle?style.fontStyle==='normal':node.classList?.contains('federNormalItalic')
 const flags=[
  [!normalWeight&&(tag==='B'||tag==='STRONG'||style.fontWeight==='bold'||parseInt(style.fontWeight)>=600),'b'],
  [!normalItalic&&(tag==='I'||tag==='EM'||style.fontStyle==='italic'),'i'],
  [tag==='U'||style.textDecorationLine.includes('underline')||style.textDecoration.includes('underline'),'u'],
  [tag==='S'||tag==='STRIKE'||tag==='DEL'||style.textDecorationLine.includes('line-through')||style.textDecoration.includes('line-through'),'strike'],
  [tag==='SUP'||style.verticalAlign==='super','sup'],
  [tag==='SUB'||style.verticalAlign==='sub','sub']
 ]
 for(const [on,t] of flags)if(on){const el=document.createElement(t);out.append(el);out=el}
 if(normalWeight||normalItalic){
  // The viewer's style-src CSP blocks inline style attributes parsed from
  // clipboard HTML. Only these two normalized class tokens are retained.
  const el=document.createElement('span')
  el.className=[normalWeight?'federNormalWeight':'',normalItalic?'federNormalItalic':''].filter(Boolean).join(' ')
  out.append(el);out=el
 }
 return richColor(style.color||(tag==='FONT'?node.getAttribute('color'):''),out)
}
function richColor(color,out){
 if(!color)return out
 const rgb=color.match(/^rgb\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)$/i)
 if(rgb&&rgb.slice(1).every(v=>+v<=255))color='#'+rgb.slice(1).map(v=>(+v).toString(16).padStart(2,'0')).join('')
 if(/^#[0-9a-f]{3}$/i.test(color))color='#'+color.slice(1).split('').map(s=>s+s).join('')
 if(!/^#[0-9a-f]{6}$/i.test(color))return out
 const el=document.createElement('font');el.color=color;out.append(el);return el
}
function richClone(node,out,depth=0){
 if(depth>80)throw new Error('Rich clipboard nesting')
 if(node.nodeType===Node.TEXT_NODE){out.append(document.createTextNode(node.data));return}
 if(node.nodeType!==Node.ELEMENT_NODE||!node.style)return
 const tag=node.tagName
 if(['SCRIPT','STYLE','TEMPLATE','IFRAME','OBJECT','EMBED','SVG','MATH','IMAGE','IMG','VIDEO','AUDIO','LINK','META'].includes(tag))return
 if(tag==='BR'){out.append(document.createElement('br'));return}
 const dest=richWrap(node,out)
 for(const child of node.childNodes)richClone(child,dest,depth+1)
}
function copyRichText(e){
 const box=editingBox(e.target),sel=getSelection()
 if(!box||!e.clipboardData||!sel?.rangeCount||sel.isCollapsed||!box.contains(sel.anchorNode)||!box.contains(sel.focusNode))return
 const range=sel.getRangeAt(0),plain=sel.toString()
 if(!plain||plain.length>500000)return
 try{
  const marker=document.createElement('div');marker.dataset.federRichClipboard='1'
  const ancestors=[]
  for(let p=range.commonAncestorContainer.nodeType===Node.ELEMENT_NODE?range.commonAncestorContainer:range.commonAncestorContainer.parentElement;p&&p!==box;p=p.parentElement)ancestors.push(p)
  let dest=richColor(getComputedStyle(box).color,marker)
  for(const p of ancestors.reverse())dest=richWrap(p,dest,false)
  for(const child of range.cloneContents().childNodes)richClone(child,dest)
  const html=marker.outerHTML
  // Standard HTML survives the Windows clipboard between different WebViews.
  e.clipboardData.setData('text/plain',plain)
  e.clipboardData.setData('text/html',html)
  try{e.clipboardData.setData(richClipboardType,html)}catch{}
  e.preventDefault();e.stopImmediatePropagation()
  if(e.type==='cut')document.execCommand('delete')
 }catch{/* Native plain-text copy remains available. */}
}
window.addEventListener('copy',copyRichText,true)
window.addEventListener('cut',copyRichText,true)
window.addEventListener('paste',e=>{
 const box=editingBox(e.target)
 if(!box||!e.clipboardData||!app.pdfDocument)return
 const html=e.clipboardData.getData(richClipboardType)||e.clipboardData.getData('text/html')
 if(!html||html.length>2000000)return
 try{
  // Parsing into a detached template is inert, and only rebuilt nodes are used.
  const template=document.createElement('template');template.innerHTML=html
  const marker=template.content.querySelector('[data-feder-rich-clipboard="1"]')
  if(!marker)return
  const safe=document.createElement('div')
  for(const child of marker.childNodes)richClone(child,safe)
  if(!safe.textContent&& !safe.querySelector('br'))return
  e.preventDefault();e.stopImmediatePropagation()
  if(!document.execCommand('insertHTML',false,safe.innerHTML))document.execCommand('insertText',false,e.clipboardData.getData('text/plain'))
  changed();syncScriptStates()
 }catch{/* Existing plain-text-only paste handles unsupported input. */}
},true)
function finishScriptAtSpace(e){
 const box=editingBox(e.target),sel=getSelection()
 if(!box||e.isComposing||composingText||!sel?.isCollapsed||!box.contains(sel.anchorNode))return
 if(e.type==='keydown'){
  if(e.key!==' '||e.ctrlKey||e.metaKey||e.altKey)return
 }else if(e.inputType!=='insertText'||e.data!==' ')return
 let turnedOff=false
 for(const cmd of ['superscript','subscript'])if(document.queryCommandState(cmd)){
  document.execCommand(cmd);turnedOff=true
 }
 if(turnedOff)syncScriptStates()
}
window.addEventListener('keydown',e=>{
 if(e.key!=='ArrowUp'&&e.key!=='ArrowDown'||e.altKey||e.ctrlKey||e.metaKey||e.shiftKey||e.isComposing||composingText)return
 const box=editingBox(e.target),sel=getSelection()
 if(!box||!focusEditor?.isInEditMode()||focusEditor.editorDiv!==box||!box.contains(sel?.anchorNode)||!box.contains(sel?.focusNode))return
 e.preventDefault();e.stopImmediatePropagation();if(e.repeat)return
 const cmd=e.key==='ArrowUp'?'superscript':'subscript',other=cmd==='superscript'?'subscript':'superscript'
 if(document.queryCommandState(other))document.execCommand(other)
 document.execCommand(cmd);syncScriptStates();changed()
},true)
window.addEventListener('keydown',finishScriptAtSpace,true)
window.addEventListener('beforeinput',finishScriptAtSpace,true)

window.addEventListener('input',e=>{
 const editor=editingBox(e.target)
 if(!editor)return
 focusEditor=editor.closest('.freeTextEditor').federEditor
 if(app.pdfDocument)changed()
},true)
window.addEventListener('compositionstart',e=>{if(editingBox(e.target))composingText=true},true)
window.addEventListener('compositionend',()=>{composingText=false;schedule()},true)
window.addEventListener('focusout',e=>{if(composingText&&editingBox(e.target)){composingText=false;schedule()}},true)
const stop=e=>{e.stopImmediatePropagation();e.preventDefault()}
// WebView2 can lose a release outside the view. Hover must never continue a text drag.
const textHover=e=>e.type==='pointermove'&&e.pointerType==='mouse'&&!(e.buttons&1)
window.addEventListener('mousemove',e=>{
 const editor=document.activeElement
 if(e.buttons===0&&editor?.matches('.freeTextEditor .internal[contenteditable=true]')&&editor.contains(e.target)){
  // Leave caret placement and selection to clicks, held-button drags, and the keyboard.
  e.preventDefault()
 }
},true)
const pages=$('numPages').parentElement
pages.id='pageCenter'
$('toolbarViewer').append(pages)
$('toolbarViewerRight').prepend($('toolbarViewerMiddle'))
let textGesture=null
function selectForMove(ed){
 if(!ed?.div?.isConnected)return
 if(focusEditor!==ed&&focusEditor?.isInEditMode())finishEdit()
 ui().setSelected(ed);ed.focus();window.federFocus(ed)
}
function moveText(g,x,y){
 if(g.doc!==app.pdfDocument||g.manager!==ui()||!g.ed||!g.ed.div?.isConnected)return
 if(!g.moved){
  if(Math.hypot(x-g.x,y-g.y)<4)return
  ui().setUpDragSession();g.moved=true;document.body.classList.add('movingText')
 }
 ui().dragSelectedEditors(...g.ed.screenToPageTranslation(x-g.x,y-g.y))
 g.x=x;g.y=y
}
function endTextGesture(g){
 if(g!==textGesture)return
 textGesture=null;document.body.classList.remove('movingText')
 if(g.doc!==app.pdfDocument||g.manager!==ui())return
 if(g.moved){g.manager.endDragSession();return}
 if(g.again&&!g.cancel&&g.ed?.div?.isConnected){
  const ed=g.ed;ed.enterInEditMode()
  const r=document.caretRangeFromPoint(g.x,g.y)
  if(r&&ed.editorDiv.contains(r.startContainer)){getSelection().removeAllRanges();getSelection().addRange(r)}
  else getSelection().collapse(ed.editorDiv,ed.editorDiv.childNodes.length)
 }
}
function cancelTextGesture(g=textGesture){
 if(!g||g!==textGesture)return
 g.cancel=true;g.done=true;endTextGesture(g)
}
window.addEventListener('pointerdown',e=>{
 if(e.ctrlKey||e.button!==0||cutting||shapeKind||e.target.closest?.('.editToolbar,#tools,#format,.federTextWidth')||!ui())return
 let ed=e.target.closest?.('.freeTextEditor')?.federEditor
 const annotation=e.target.closest?.('.freeTextAnnotation')
 if(!isText()&&app.pdfViewer.annotationEditorMode!==0)return
 if(!ed&&!annotation){
  if(e.target.closest?.('#viewerContainer'))cancelTextGesture()
  if(isText()&&focusEditor&&e.target.closest?.('#viewerContainer')){
   stop(e);hide();
   if(!focusEditor.federDeleteClearedText?.())finishEdit()
   ui()?.unselectAll();focusEditor=null
   app.pdfViewer.annotationEditorMode={mode:0}
  }
  return
 }
 if(ed?.isInEditMode())return
 stop(e);hide()
 cancelTextGesture()
 const g=textGesture={id:e.pointerId,doc:app.pdfDocument,manager:ui(),ed,x:e.clientX,y:e.clientY,again:!!ed&&ed.isSelected&&focusEditor===ed}
 if(e.isTrusted)$('viewerContainer').setPointerCapture(e.pointerId)
 const index=ed?.pageIndex??(+annotation.closest('.page').dataset.pageNumber-1)
 const editId=ed?.uid||annotation.dataset.annotationId
 const layer=()=>ui()?.getLayer(index)
 if(ed&&isText()&&layer()?.federTextReady()){selectForMove(ed);return}
 g.ed=null
 if(app.pdfViewer.annotationEditorMode!==3)app.pdfViewer.annotationEditorMode={mode:3,editId}
 const start=performance.now()
 function getText(){
  if(textGesture!==g)return
  if(g.doc!==app.pdfDocument||g.manager!==ui()){cancelTextGesture(g);return}
  // A previously saved annotation may be promoted asynchronously; match its
  // own UID, not whichever editor happened to be selected during rendering.
  const current=layer(),chosen=current?.getEditorByUID(editId)
  if(!chosen?.div?.isConnected||!current.federTextReady()||!isText()){
   if(performance.now()-start<5000)requestAnimationFrame(getText);else {endTextGesture(g);tell("Diese Textanmerkung konnte nicht geladen werden.")}
   return
  }
  g.ed=chosen;selectForMove(chosen)
  if(g.last)moveText(g,...g.last)
  if(g.done)endTextGesture(g)
 }
 requestAnimationFrame(getText)
},true)
for(const type of ['pointermove','pointerup','pointercancel'])window.addEventListener(type,e=>{
 const g=textGesture
 if(!g||g.id!==e.pointerId||g.done)return
 if(textHover(e)){cancelTextGesture(g);return}
 stop(e)
 if(type==='pointercancel'){cancelTextGesture(g);return}
 g.done=type!=='pointermove'
 g.last=[e.clientX,e.clientY];moveText(g,...g.last)
 if(g.done&&g.ed)endTextGesture(g)
},true)
window.addEventListener('lostpointercapture',e=>{
 if(e.target===viewer&&textGesture?.id===e.pointerId&&!textGesture.done)cancelTextGesture()
},true)
window.addEventListener('blur',()=>cancelTextGesture())
$('textTool').onclick=()=>{
 if(cutting)cancelCut()
 if(isText())mouseMode()
 else app.pdfViewer.annotationEditorMode={mode:3}
}
$('rotate').onclick=e=>{
 if(block)return
 mouseMode()
 const v=app.pdfViewer,n=v.currentPageNumber
 const rotation=(v.pagesRotation+(e.shiftKey?270:90))%360
 v.scrollMode=0;v.pagesRotation=rotation
 v.currentScaleValue='page-fit';v.currentPageNumber=n
 v.scrollPageIntoView({pageNumber:n});v.update()
}
$('sign').onclick=()=>{if(cutting)cancelCut();$('editorSignatureButton').click()}
app.eventBus.on('annotationeditormodechanged',()=>{
 syncFormat()
 if(isText()&&ui()?.firstSelectedEditor?.editorType==='freetext')window.federFocus(ui().firstSelectedEditor)
 else if(isText()&&!focusEditor){txtColor=preferredColor();textParam(11,txtSize);textParam(12,txtColor);syncFormat()}
 if(!ink())clearGuide()
})
window.addEventListener('paste',e=>{
 if(!app.pdfDocument||document.body.classList.contains('start')||document.querySelector('dialog[open]')||cutting)return
 const f=Array.from(e.clipboardData?.files||[]).find(f=>f.type.startsWith('image/'))
 if(!f)return
 const layer=ui()?.currentLayer
 if(!layer)return
 stop(e);finishEdit();clearGuide()
 layer.pasteEditor({mode:13},{bitmapFile:f}).catch(err=>tell(err.message))
},true)
let guide=null,angle=0,moveGuide=null,straight=null

window.addEventListener('keydown',e=>{if(e.key==='Escape')clearGuide()},true)
function cancelRulerGesture(){
 moveGuide=null;straight?.line.remove();straight=null
}
window.addEventListener('blur',cancelRulerGesture)
window.addEventListener('lostpointercapture',e=>{
 if(moveGuide?.id===e.pointerId||straight?.id===e.pointerId)cancelRulerGesture()
},true)
function clearGuide(){
 guide?.remove();guide=null;cancelRulerGesture();state()
}
function fitGuide(){
 if(!guide)return
 const a=angle*Math.PI/180,c=Math.abs(Math.cos(a)),d=Math.abs(Math.sin(a))
 const top=Math.max(0,viewer.getBoundingClientRect().top),height=Math.max(1,innerHeight-top),h=guide.offsetHeight
 const before=guide.getBoundingClientRect()
 const usableWidth=Math.min(640,innerWidth*.65,c>1e-6?(innerWidth-d*h-2)/c:Infinity,d>1e-6?(height-c*h-2)/d:Infinity)
 guide.style.width=Math.max(80,usableWidth)+'px'
 const r=guide.getBoundingClientRect()
 const left=clamp((before.left+before.right-r.width)/2,0,Math.max(0,innerWidth-r.width))
 const y=clamp((before.top+before.bottom-r.height)/2,top,Math.max(top,innerHeight-r.height))
 guide.style.left=guide.offsetLeft+left-r.left+'px';guide.style.top=guide.offsetTop+y-r.top+'px'
}
window.addEventListener('resize',()=>{if(guide){cancelRulerGesture();fitGuide()}})
function turn(a){
 angle=a;guide.style.transform='rotate('+a+'deg)';fitGuide()
 guide.querySelector('output').textContent=''
}
$('rule').onclick=()=>{
 if(guide){mouseMode();return}
 select('pen',false)
 guide=document.createElement('div');guide.id='guide'
 guide.style.left='20vw';guide.style.top='42vh'
 guide.innerHTML='<button id="straight" title="Waagerecht">0°</button><output></output><button id="turn" title="Drehen (Umschalt für 15°-Schritte)">'+icons['rotate-cw']+'</button>'
 document.body.append(guide);turn(0);state();$('rule').setAttribute('aria-pressed',true)
 $('straight').onclick=()=>turn(0)
 let lastRight=null
 guide.oncontextmenu=stop
 guide.onpointerdown=e=>{
  if(e.button===2){
   stop(e)
   if(!e.ctrlKey){lastRight=null;return}
   if(lastRight!==null&&e.timeStamp-lastRight<550){lastRight=null;turn((angle+90)%360)}
   else lastRight=e.timeStamp
   return
  }
  if(e.button!==0)return
  if(e.target.closest?.('#straight'))return
  const r=guide.getBoundingClientRect()
  moveGuide={id:e.pointerId,rotate:!!e.target.closest?.('#turn'),x:r.left+r.width/2,y:r.top+r.height/2,ox:e.clientX-guide.offsetLeft,oy:e.clientY-guide.offsetTop}
  if(e.isTrusted)guide.setPointerCapture(e.pointerId)
  stop(e)
 }
}
function project(x,y,s){
 const a=angle*Math.PI/180,c=Math.cos(a),d=Math.sin(a)
 let t=(x-s.x)*c+(y-s.y)*d
 const r=s.layer.getBoundingClientRect()
 for(const [u,lo,hi] of [[c,r.left-s.x+1,r.right-s.x-1],[d,r.top-s.y+1,r.bottom-s.y-1]])if(Math.abs(u)>1e-6)t=clamp(t,Math.min(lo/u,hi/u),Math.max(lo/u,hi/u))
 return [s.x+c*t,s.y+d*t]
}
window.addEventListener('pointerdown',e=>{
 if(e.button!==0||!viewer.contains(e.target))return
 if(!guide||!ink()||erase||cutting)return
 const layer=e.target.closest?.('.page')?.querySelector('.annotationEditorLayer');if(!layer)return
 stop(e)
 const line=document.createElement('div')
 line.id='strokePreview';Object.assign(line.style,{position:'fixed',zIndex:160,pointerEvents:'none',left:e.clientX+'px',top:e.clientY+'px',height:params.pen[1]*app.pdfViewer.currentScale*4/3+'px',background:colors[params.pen[0]],transformOrigin:'0 50%',borderRadius:'99px'})
 document.body.append(line);straight={layer,x:e.clientX,y:e.clientY,line,id:e.pointerId}
 if(e.isTrusted)layer.setPointerCapture(e.pointerId)
},true)
for(const event of ['pointermove','pointerup','pointercancel'])window.addEventListener(event,e=>{

 const done=event!=='pointermove'
 if(!done&&!e.buttons&&(moveGuide?.id===e.pointerId||straight?.id===e.pointerId)){cancelRulerGesture();return}
 if(moveGuide?.id===e.pointerId&&guide){
  stop(e);const g=moveGuide
  if(event==='pointercancel'||textHover(e)){moveGuide=null;return}
  if(g.rotate){const a=Math.atan2(e.clientY-g.y,e.clientX-g.x)*180/Math.PI;turn(e.shiftKey?Math.round(a/15)*15:Math.round(a))}
  else{guide.style.left=e.clientX-g.ox+'px';guide.style.top=e.clientY-g.oy+'px';fitGuide()}
  if(done)moveGuide=null;return
 }
 if(!straight||straight.id!==e.pointerId)return
 stop(e);const s=straight,[x,y]=project(e.clientX,e.clientY,s),len=Math.hypot(x-s.x,y-s.y)
 s.line.style.width=len+'px';s.line.style.transform='translateY(-50%) rotate('+Math.atan2(y-s.y,x-s.x)+'rad)'
 if(!done)return
 s.line.remove();straight=null
 if(event==='pointercancel'||len<2)return
 void rulerStroke(s,x,y)
},true)
$('rub').addEventListener('click',clearGuide)
$('cut').addEventListener('click',clearGuide)

function removeText(ed){
 if(!ed||ed.deleted||ed.editorType!=='freetext')return
 if(ed.isInEditMode())ed.commit()
 if(!ed.deleted){ui().federErase(ed);changed()}
 focusEditor=null;clearMulti();clearPick();app.pdfViewer.annotationEditorMode={mode:0};state()
}
window.addEventListener('keydown',e=>{
 if(e.key!=='Delete'||focusEditor?.isInEditMode()||!isText()||e.target.closest?.('input,textarea,dialog'))return
 const ed=e.target.closest?.('.freeTextEditor')?.federEditor||focusEditor
 if(!ed?.isSelected||ed.isInEditMode()||!getSelection().isCollapsed)return
 stop(e);removeText(ed)
},true)
let spellTicket=0,spellTarget=null
function requestSpelling(e,editor){
 const range=document.caretRangeFromPoint(e.clientX,e.clientY)
 const text=range?.startContainer
 if(text?.nodeType!==Node.TEXT_NODE||!editor.contains(text))return false
 const click=range.startOffset
 const word=[...text.data.matchAll(/[\p{L}\p{M}]+(?:['’][\p{L}\p{M}]+)*/gu)].find(m=>click>=m.index&&click<=m.index+m[0].length)
 if(!word||word[0].length<2)return false
 stop(e)
 const ticket=++spellTicket
 const target=spellTarget={ticket,editor,text,start:word.index,word:word[0],x:e.clientX,y:e.clientY}
 send('spell:'+ticket+':'+target.word)
 return true
}
function showSpelling(m){
 const s=spellTarget
 if(!s||s.ticket!==m.ticket||!s.editor.contains(s.text)||s.editor.contentEditable!=='true')return
 const list=m.suggestions?.length?m.suggestions.map(word=>[word,()=>{
  if(!s.editor.contains(s.text)||s.text.data.slice(s.start,s.start+s.word.length)!==s.word)return
  s.editor.focus({preventScroll:true})
  const range=document.createRange()
  range.setStart(s.text,s.start);range.setEnd(s.text,s.start+s.word.length)
  const selection=getSelection();selection.removeAllRanges();selection.addRange(range)
  document.execCommand('insertText',false,word)
 }]):[['Keine Korrekturvorschläge',()=>{}]]
 menu({getBoundingClientRect:()=>({left:s.x,bottom:s.y})},list)
 for(const b of panel.children){if(m.suggestions?.length)b.dataset.federUserContent="1";b.onmousedown=e=>e.preventDefault()}
 spellTarget=null
}
window.addEventListener('contextmenu',e=>{
 const ed=e.target.closest?.('.freeTextEditor')?.federEditor
 if(!ed)return
 const editor=e.target.closest('.internal[contenteditable=true]')
 if(editor){if(!requestSpelling(e,editor))e.stopImmediatePropagation();return}
 if(!pickingMode()&&!isText())return
 stop(e);menu({getBoundingClientRect:()=>({left:e.clientX,bottom:e.clientY})},[['Textfeld löschen (Entf)',()=>removeText(ed)]])
 panel.firstChild.onmousedown=ev=>ev.preventDefault()
},true)
const validShapeColor=n=>Number.isInteger(n)&&n>=0&&n<colors.length?n:12
const validShapeWidth=n=>Number.isFinite(n)&&n>0?clamp(n,1,20):2
let shapeKind='',draft=null,shapeColor=validShapeColor(Number(localStorage.shapeColor??12)),shapeWidth=validShapeWidth(Number(localStorage.shapeWidth||2))
const shapeBar=document.createElement('div')
shapeBar.id='shapeBar';shapeBar.hidden=true;bar.after(shapeBar)
const presets=[['circle','Kreis oder Ellipse'],['square','Rechteck'],['triangle','Dreieck'],['minus','Linie'],['waypoints','Eigener Linienzug']]
shapeBar.innerHTML=presets.map(([id,t])=>button('draw_'+id,id,'',t)).join('')+'<label for="shapeWeight">Linienstärke</label><input class="numWidth" type="number" id="shapeWeight" min="1" max="20" title="Linienstärke eingeben">'+colors.map((c,i)=>'<button class="shapeDot" title="'+names[i]+'" style="background:'+c+'"></button>').join('')+button('finishPath','check','','Linienzug abschließen (Enter)')+button('endShape','x','','Formen verlassen (Esc)')
const shapeDots=[...shapeBar.querySelectorAll('.shapeDot')]
shapeDots.forEach((b,i)=>b.style.backgroundColor=colors[i])
let shapeGeneration=0
function resetDraft(){shapeGeneration++;draft?.svg.remove();draft=null}
function stopShapes(){
 if(!shapeKind)return
 resetDraft();shapeKind='';shapeBar.hidden=true;document.body.classList.remove('drawingShapes');$('shapes').setAttribute('aria-pressed',false)
}
function styleShapes(){
 for(const [id] of presets)$('draw_'+id).classList.toggle('on',id===shapeKind)
 shapeDots.forEach((b,i)=>b.classList.toggle('on',i===shapeColor))
 $('shapeWeight').value=shapeWidth
 $('finishPath').hidden=shapeKind!=='waypoints'
 if(draft)previewShape()
}
function chooseShape(id){
 resetDraft();shapeKind=localStorage.lastShape=id;styleShapes()
 if(id==='waypoints')tell('Punkte anklicken. Enter beendet, der Startpunkt schliesst die Form.')
}
$('shapes').onclick=()=>{
 if(shapeKind){leaveShapes();return}
 if(cutting)cancelCut()
 finishEdit();hide();clearGuide();erase=false;state()
 app.pdfViewer.annotationEditorMode={mode:15}
 shapeBar.hidden=false;document.body.classList.add('drawingShapes');$('shapes').setAttribute('aria-pressed',true)
 chooseShape(presets.some(([id])=>id===localStorage.lastShape)?localStorage.lastShape:'circle');state()
}
for(const [id] of presets)$('draw_'+id).onclick=()=>chooseShape(id)
shapeDots.forEach((b,i)=>b.onclick=()=>{shapeColor=i;localStorage.shapeColor=i;styleShapes();if(picked)changeStyle(21,colors[i])})

function leaveShapes(){stopShapes();if(ink())app.pdfViewer.annotationEditorMode={mode:0}}
$('endShape').onclick=mouseMode
$('finishPath').onclick=()=>commitShape()
bar.addEventListener('click',e=>{
 if(shapeKind&&e.target.closest("button:is(#pen,#mark,#rule,#cut,#rub,#palette,#textTool,#sign,#rotate)")){
  stopShapes()
  if(e.target.closest('#rotate')&&ink())app.pdfViewer.annotationEditorMode={mode:0}
  if(e.target.closest('#pen')){e.stopPropagation();select('pen')}
 }
},true)
function shapePoints(d){
 if(shapeKind==='waypoints')return d.points
 const [x,y]=d.points[0], [u,v]=d.last
 if(shapeKind==='minus')return [[x,y],[u,v]]
 if(shapeKind==='square')return [[x,y],[x,v],[u,v],[u,y],[x,y]]
 if(shapeKind==='triangle')return [[(x+u)/2,Math.min(y,v)],[x,Math.max(y,v)],[u,Math.max(y,v)],[(x+u)/2,Math.min(y,v)]]
 return Array.from({length:81},(_,i)=>[(x+u+(u-x)*Math.cos(i*Math.PI/40))/2,(y+v+(v-y)*Math.sin(i*Math.PI/40))/2])
}
function shapePoint(d,e){
 const r=d.page.getBoundingClientRect(),a=d.points[0]
 let x=e.clientX-r.left-d.page.clientLeft,y=e.clientY-r.top-d.page.clientTop
 if(a&&e.shiftKey&&['circle','square'].includes(shapeKind)){
  const size=Math.min(Math.abs(x-a[0]),Math.abs(y-a[1]))
  x=a[0]+Math.sign(x-a[0])*size;y=a[1]+Math.sign(y-a[1])*size
 }
 return [clamp(x,0,d.page.clientWidth),clamp(y,0,d.page.clientHeight)]
}
function previewShape(){
 const d=draft,pts=shapePoints(d),poly=shapeKind==='waypoints'
 const path=d.svg.firstChild
 path.setAttribute('stroke',colors[shapeColor])
 path.setAttribute('stroke-width',shapeWidth*d.view.scale)
 path.setAttribute('points',(poly?[...pts,d.last]:pts).map(p=>p.join(',')).join(' '))
 if(poly){
  const dot=d.svg.lastChild;dot.setAttribute('cx',pts[0][0]);dot.setAttribute('cy',pts[0][1]);dot.setAttribute('fill',colors[shapeColor])
 }
}
async function commitShape(close=false){
 const d=draft
 if(!d)return
 const pts=shapePoints(d).slice()
 if(close&&pts.length>2)pts.push(pts[0])
 resetDraft()
 if(pts.length<2)return
 const generation=shapeGeneration,doc=app.pdfDocument,manager=ui()
 batchBusy++
 let ed=null
 try{
  const mapped=pts.map(([x,y])=>d.view.convertToPdfPoint(x*d.view.width/d.page.clientWidth,y*d.view.height/d.page.clientHeight))
  const segments=[]
  for(let i=1;i<mapped.length;i++){
   const [a,b]=mapped[i-1],[c,f]=mapped[i]
   if(Math.hypot(c-a,f-b)>.001)segments.push(new Float32Array([a,b,c,f]))
  }
  if(!segments.length)return
  shapeColor=validShapeColor(shapeColor);shapeWidth=validShapeWidth(shapeWidth)
  const thickness=shapeWidth
  const xs=mapped.map(p=>p[0]),ys=mapped.map(p=>p[1]),h=thickness/2
  const rect=[Math.min(...xs)-h,Math.min(...ys)-h,Math.max(...xs)+h,Math.max(...ys)+h]
  const color=colors[shapeColor].slice(1).match(/../g).map(x=>parseInt(x,16))
  const layer=await sessionLayer(d.index)
  if(doc!==app.pdfDocument||manager!==ui())return
  if(!layer?.div?.isConnected||manager.getLayer(d.index)!==layer)throw Error('Die Seite wurde gewechselt.')
  ed=await layer.deserialize({annotationType:15,color,thickness,opacity:1,paths:{points:segments},pageIndex:d.index,rect,rotation:0,deleted:false})
  if(doc!==app.pdfDocument||manager!==ui())return
  if(!layer.div.isConnected||manager.getLayer(d.index)!==layer)throw Error('Die Seite wurde gewechselt.')
  if(!ed)throw Error('Form konnte nicht erstellt werden.')
  layer.add(ed);changed()
  // Completion may follow a mode or page change. Keep the completed shape,
  // but do not cancel the user's newer tool or selection.
  if(generation===shapeGeneration&&shapeKind&&app.pdfViewer.annotationEditorMode===15&&app.pdfViewer.currentPageNumber===d.index+1){
   ui().unselectAll();stopShapes();pickInk(ed)
  }
 }catch(err){if(doc===app.pdfDocument){console.error(err);tell('Form konnte nicht übernommen werden. '+err.message)}}
 finally{
  if(ed&&!ed.isAttachedToDOM&&ed._drawId!=null)try{ed.parent?.drawLayer?.remove(ed._drawId)}catch{}
  batchBusy--
 }
}
window.addEventListener('pointerdown',e=>{
 if(!shapeKind||e.button!==0||e.ctrlKey||e.pointerType==='touch')return
 const page=e.target.closest?.('.page')
 if(!page||!viewer.contains(page))return
 stop(e)
 if(batchBusy)return
 if(draft?.page!==page)resetDraft()
 if(!draft){
  const index=+page.dataset.pageNumber-1,view=app.pdfViewer.getPageView(index).viewport
  const svg=document.createElementNS('http://www.w3.org/2000/svg','svg')
  svg.classList.add('shapePreview');svg.innerHTML='<polyline fill="none" stroke-linecap="round" stroke-linejoin="round"/>'+(shapeKind==='waypoints'?'<circle r="5" stroke="white" stroke-width="1.5"/>':'')
  page.append(svg);draft={page,index,view,svg,points:[],id:e.pointerId}
 }
 const d=draft,p=shapePoint(d,e)
 d.last=p
 if(shapeKind==='waypoints'&&d.points.length){
  const near=a=>Math.hypot(a[0]-p[0],a[1]-p[1])<7
  if(d.points.length>2&&near(d.points[0]))return void commitShape(true)
  if(near(d.points.at(-1)))return void commitShape()
 }
 d.points.push(p);previewShape()
 if(e.isTrusted)viewer.setPointerCapture(e.pointerId)
},true)
for(const type of ['pointermove','pointerup','pointercancel'])window.addEventListener(type,e=>{
 const d=draft
 if(!d||e.pointerType==='touch'||(shapeKind!=='waypoints'&&d.id!==e.pointerId))return
 if(type==='pointercancel'){if(shapeKind==='waypoints'&&d.points.length){d.last=d.points.at(-1);previewShape()}else resetDraft();return}
 // A held modifier or lost button must not leave a free-floating drag preview.
 if(shapeKind!=='waypoints'&&((type==='pointerup'&&e.ctrlKey)||(type==='pointermove'&&!(e.buttons&1)))){resetDraft();return}
 if(e.ctrlKey)return
 if(shapeKind==='waypoints'&&(!viewer.contains(e.target)||type==='pointerup'))return
 stop(e);d.last=shapePoint(d,e);previewShape()
 if(type==='pointerup'){
  const [x,y]=d.points[0]
  if(Math.hypot(x-d.last[0],y-d.last[1])<4)d.last=[x+(x+96>d.page.clientWidth?-96:96),y+(shapeKind==='minus'?0:y+96>d.page.clientHeight?-96:96)]
  commitShape()
 }
},true)
window.addEventListener('keydown',e=>{
 if(!shapeKind)return
 if(e.key==='Escape'){stop(e);if(draft)resetDraft();else leaveShapes()}
 if(draft&&shapeKind==='waypoints'){
  if(e.key==='Enter'){stop(e);commitShape()}
  else if(e.key==='z'&&e.ctrlKey){stop(e);draft.points.pop();if(draft.points.length)previewShape();else resetDraft()}
 }
},true)
for(const type of ['scalechanging','rotationchanging'])app.eventBus.on(type,resetDraft)
app.eventBus.on('annotationeditormodechanged',e=>{if(shapeKind&&e.mode!==15)stopShapes()})

let picked=null,objectDrag=null,waiting=null,ctrlTap=null,auxiliary=null
const boxUI=document.createElement('div')
boxUI.id='objectBox'
function bindNumber(num,current,applyValue){
 num.onkeydown=e=>{e.stopPropagation();if(e.key==='Enter')num.blur()}
 num.onchange=()=>{
  const val=Number.isFinite(num.valueAsNumber)?Math.round(num.valueAsNumber):current()
  num.value=clamp(val,+num.min,+num.max)
  applyValue(+num.value)
 }
}
bindNumber($('shapeWeight'),()=>shapeWidth,w=>{shapeWidth=w;localStorage.shapeWidth=w;styleShapes();if(picked)changeStyle(22,w)})
function clearPick(){
 waiting=null;auxiliary=null;document.body.classList.remove('auxSelected')
 if(objectDrag)endObject(true)
 picked=null;boxUI.remove()
 document.body.classList.remove('objectSelected')
 document.body.classList.toggle('inking',ink())
 if(!shapeKind){shapeBar.hidden=true;document.body.classList.remove('drawingShapes')}
}
function mouseMode(){
 if(block)return
 invalidateModeIntent()
 clearMulti()
 if(cutting)cancelCut()
 clearPick();stopShapes();clearGuide();hide();erase=false
 finishEdit();ui()?.unselectAll();focusEditor=null
 // A keyboard/programmatic tool choice must settle editor focus just like a
 // pointer click. Do not retain an inactive annotation as the focus owner.
 if(document.activeElement?.closest('.annotationEditorLayer'))viewer.focus({preventScroll:true})
 modeIntent++ // Invalidate focus callbacks queued by the settlement itself.
 if(app.pdfDocument)app.pdfViewer.annotationEditorMode={mode:0}
 state()
}
$('mouse').onclick=mouseMode
bar.addEventListener('click',e=>{
 const b=e.target.closest('button')
 if(!b||(!picked&&!auxiliary&&!waiting)||!['pen','mark','rub','palette','rule','textTool','shapes','sign','cut'].includes(b.id))return
 clearPick();ui()?.unselectAll()
 if(b.id==='pen'||b.id==='mark'){e.stopImmediatePropagation();select(b.id)}
},true)
function inkData(ed){
 const d=ed.serializeDraw(false)
 return {points:d.points.map(a=>Float32Array.from(a)),lines:d.lines.map(a=>Float32Array.from(a))}
}
function coordinates(ed){
 const page=app.pdfViewer.getPageView(ed.pageIndex),v=page.viewport,el=page.div
 const sx=el.clientWidth/v.width,sy=el.clientHeight/v.height
 return {el,toScreen(x,y){const p=v.convertToViewportPoint(x,y);return [p[0]*sx,p[1]*sy]},
 toPdf(x,y){return v.convertToPdfPoint(x/sx,y/sy)}}
}
function inkBounds(paths,coords){
 let left=Infinity,top=Infinity,right=-Infinity,bottom=-Infinity
 for(const path of paths.points)for(let i=0;i<path.length;i+=2){
  const [x,y]=coords.toScreen(path[i],path[i+1])
  left=Math.min(left,x);top=Math.min(top,y);right=Math.max(right,x);bottom=Math.max(bottom,y)
 }
 const p=paths.points[0]
 return {left,top,right,bottom,ends:paths.points.length===1&&p.length===4?[coords.toScreen(p[0],p[1]),coords.toScreen(p[2],p[3])]:null}
}
function placeBox(b){
 const {left,top,right,bottom,ends}=b
 Object.assign(boxUI.style,{left:left-7+'px',top:top-7+'px',width:right-left+14+'px',height:bottom-top+14+'px'})
 const handles=ends?['A','B']:['nw','ne','se','sw']
 if(boxUI.children.length!==handles.length){
  boxUI.replaceChildren()
  for(const key of handles){
   const h=document.createElement('i');h.dataset.grip=key
   h.style.setProperty('--grip',ends?'crosshair':key+'-resize');boxUI.append(h)
  }
 }
 handles.forEach((key,i)=>{
  const p=ends?ends[i]:[key.includes('w')?left-7:key.includes('e')?right+7:(left+right)/2,key.includes('n')?top-7:key.includes('s')?bottom+7:(top+bottom)/2]
  Object.assign(boxUI.children[i].style,{left:p[0]-left+6+'px',top:p[1]-top+6+'px'})
 })
}
function syncPicked(){
 if(!picked||objectDrag)return
 if(!picked.div?.isConnected||picked.deleted){mouseMode();return}
 const c=coordinates(picked)
 if(boxUI.parentElement!==c.el)c.el.append(boxUI)
 placeBox(inkBounds(inkData(picked),c))
 const props=new Map(picked.propertiesToUpdate)
 shapeWidth=validShapeWidth(Number(props.get(22)));shapeColor=validShapeColor(colors.indexOf(String(props.get(21)).toLowerCase()))
 styleShapes()
}
function pickInk(ed){
 if(!ed?.div?.isConnected)return
 hide();ui().setSelected(ed);picked=ed
 document.body.classList.add('drawingShapes','objectSelected');document.body.classList.remove('inking')
 shapeBar.hidden=false;state()
 syncPicked()
}
function changeStyle(type,value){
 if(!picked)return
 picked.updateParams(type,value);changed();syncPicked()
}
function startObject(e){
 if(!picked||objectDrag)return
 const paths=inkData(picked),c=coordinates(picked)
 objectDrag={ed:picked,doc:app.pdfDocument,manager:ui(),scale:app.pdfViewer.currentScale,rotation:app.pdfViewer.pagesRotation,paths,c,rect:inkBounds(paths,c),x:e.clientX,y:e.clientY,grip:e.target.dataset.grip||'',id:e.pointerId}
 objectDrag.preview=previewNodes([picked],boxUI)
 if(e.isTrusted&&!viewer.hasPointerCapture(e.pointerId))viewer.setPointerCapture(e.pointerId)
}
function currentObjectDrag(g){
 return g.doc===app.pdfDocument&&g.manager===ui()&&g.scale===app.pdfViewer.currentScale&&g.rotation===app.pdfViewer.pagesRotation&&!!g.ed.div?.isConnected&&!g.ed.deleted
}
function transformObject(x,y){
 const g=objectDrag,{paths,c,rect:b,grip:k}=g
 if(!currentObjectDrag(g))return
 let dx=x-g.x,dy=y-g.y
 if(!g.moved&&Math.hypot(dx,dy)<2)return
 g.last=[x,y]
 if(!k&&!g.final){
  g.moved=true
  g.preview.move(clamp(dx,-b.left,c.el.clientWidth-b.right),clamp(dy,-b.top,c.el.clientHeight-b.bottom),1,0,0)
  return
 }
 g.moved=true
 const W=c.el.clientWidth,H=c.el.clientHeight
 let {left:l,top:t,right:r,bottom:z}=b
 if(!k){
  dx=clamp(dx,-l,W-r);dy=clamp(dy,-t,H-z);l+=dx;r+=dx;t+=dy;z+=dy
 }else if(!b.ends&&r-l>0.01&&z-t>0.01){
  const cx=(l+r)/2,cy=(t+z)/2,hw=(r-l)/2,hh=(z-t)/2
  const vx=k.includes('w')?-hw:k.includes('e')?hw:0
  const vy=k.includes('n')?-hh:k.includes('s')?hh:0
  const factor=clamp(1+(dx*vx+dy*vy)/(vx*vx+vy*vy),Math.min(1,2/Math.min(hw,hh)),Math.min(cx/hw,(W-cx)/hw,cy/hh,(H-cy)/hh))
  l=cx-hw*factor;r=cx+hw*factor;t=cy-hh*factor;z=cy+hh*factor
 }else{
  if(k.includes('w'))l=clamp(l+dx,0,r-4)
  if(k.includes('e'))r=clamp(r+dx,l+4,W)
  if(k.includes('n'))t=clamp(t+dy,0,z-4)
  if(k.includes('s'))z=clamp(z+dy,t+4,H)
 }
 if(k&&!b.ends&&!g.final){
  const q=(r-l)/Math.max(.001,b.right-b.left)
  const pr=c.el.getBoundingClientRect()
  g.preview.move(0,0,q,pr.left+c.el.clientLeft+(b.left+b.right)/2,pr.top+c.el.clientTop+(b.top+b.bottom)/2)
  return
 }
 const endpoint=b.ends&&k
 if(endpoint){
  const idx=k==='A'?0:1,p=b.ends[idx],other=b.ends[1-idx]
  dx=clamp(p[0]+dx,0,W)-p[0];dy=clamp(p[1]+dy,0,H)-p[1]
  if(Math.hypot(p[0]+dx-other[0],p[1]+dy-other[1])<3)return
 }
 function project(a){
  const result=a.slice()
  for(let i=0;i<a.length;i+=2){
   if(!Number.isFinite(a[i]))continue
   let [u,v]=c.toScreen(a[i],a[i+1])
   if(endpoint){
    const p=b.ends[k==='A'?0:1]
    if(Math.hypot(u-p[0],v-p[1])<.1){u+=dx;v+=dy}
   }else{
    u=l+(u-b.left)*(r-l)/Math.max(.0001,b.right-b.left)
    v=t+(v-b.top)*(z-t)/Math.max(.0001,b.bottom-b.top)
   }
   result.set(c.toPdf(u,v),i)
  }
  return result
 }
 const next={points:paths.points.map(project),lines:paths.lines.map(project)}
 g.next=next;g.ed.federPaths(next);placeBox(inkBounds(next,c))
}
function endObject(cancel){
 const g=objectDrag;objectDrag=null;g?.preview?.clear()
 if(!g?.next||g.doc!==app.pdfDocument||g.manager!==ui()||!g.ed.div?.isConnected||g.ed.deleted)return
 const {ed,next,paths}=g
 if(cancel){ed.federPaths(paths);syncPicked();return}
 const apply=p=>{ed.federPaths(p);syncPicked()}
 ed.addCommands({cmd:()=>apply(next),undo:()=>apply(paths),mustExec:false})
 changed();syncPicked()
}
function settleObjectDrag(){
 const g=objectDrag
 if(!g)return
 if(!currentObjectDrag(g)){endObject(true);return}
 // A preview-only move/scale has not updated the editor yet. Settle the
 // last observed valid sample once; explicit pointercancel remains rollback.
 try{if(g.last){g.final=true;transformObject(...g.last)}}
 catch(err){endObject(true);tell(err.message);return}
 endObject(false)
}
function interruptObjectPointer(id=null){
 const gesture=waiting?.gesture
 if(gesture&&!gesture.done&&(id===null||gesture.origin.pointerId===id)){gesture.done=true;gesture.cancel=true}
 if(objectDrag&&(id===null||objectDrag.id===id))settleObjectDrag()
}
for(const kind of ['pointermove','pointerup','pointercancel'])window.addEventListener(kind,e=>{
 const g=waiting?.gesture
 if(g?.origin.pointerId===e.pointerId&&!g.done){
  stop(e);g.last=e;g.done=kind!=='pointermove'||textHover(e);g.cancel=kind==='pointercancel'||textHover(e)
  return
 }
 if(objectDrag?.id!==e.pointerId)return
 stop(e)
 if(!currentObjectDrag(objectDrag)){endObject(true);return}
 if(textHover(e)){settleObjectDrag();return}
 objectDrag.final=kind==='pointerup'
 if(kind!=='pointercancel')transformObject(e.clientX,e.clientY)
 if(kind!=='pointermove')endObject(kind==='pointercancel')
},true)
window.addEventListener('lostpointercapture',e=>{
 if(e.target===viewer)interruptObjectPointer(e.pointerId)
},true)
window.addEventListener('blur',()=>interruptObjectPointer())
function findObject(e){
 const page=e.target.closest?.('.page')
 if(!page)return
 const index=+page.dataset.pageNumber-1
 const contains=el=>{
  const r=el.getBoundingClientRect()
  return r.width&&r.height&&e.clientX>=r.left-3&&e.clientX<=r.right+3&&e.clientY>=r.top-3&&e.clientY<=r.bottom+3
 }
 const editors=[...ui().getEditors(index)]
 const modes={ink:15,highlight:9,stamp:13,signature:101}
 for(const ed of editors.reverse()){
  if(ed.deleted||!ed.div?.isConnected||!modes[ed.editorType]||!contains(ed.div))continue
  return {ed,index,id:ed.uid,mode:modes[ed.editorType]}
 }
 const nodes=page.querySelectorAll('.inkAnnotation,.highlightAnnotation,.stampAnnotation')
 for(const el of Array.from(nodes).reverse()){
  if(!contains(el)||el.hidden)continue
  const mode=Number(el.dataset.federMode)||(el.matches('.inkAnnotation')?15:el.matches('.highlightAnnotation')?9:13)
  return {index,id:el.dataset.annotationId,mode}
 }
}
function objectMenu(e,ed){
 menu({getBoundingClientRect:()=>({left:e.clientX,bottom:e.clientY})},[['Löschen (Entf)',()=>deleteObject(ed)]])
 panel.firstChild.onmousedown=ev=>ev.preventDefault()
}
function deleteObject(ed){
 if(!ed?.div?.isConnected)return
 if(ed.editorType==='freetext'){removeText(ed);return}
 clearPick();ui().setSelected(ed);ui().delete();mouseMode()
}
function activateObject(obj,e,context){
 const gesture=!context&&obj.mode===15&&e.button===0&&e.pointerType==='mouse'?{origin:e,last:null,done:false,cancel:false}:null
 if(gesture&&e.isTrusted)viewer.setPointerCapture(e.pointerId)
 const job=waiting={obj,gesture,doc:app.pdfDocument,manager:ui()}
 if(app.pdfViewer.annotationEditorMode!==obj.mode)app.pdfViewer.annotationEditorMode={mode:obj.mode,editId:obj.id}
 let attempts=0
 function resolve(){
  if(waiting!==job)return
  if(job.doc!==app.pdfDocument||job.manager!==ui()){waiting=null;return}
  const layer=ui()?.getLayer(obj.index)
  const ed=layer?.getEditorByUID(obj.id)
  if(!ed||!ed.div?.isConnected||app.pdfViewer.annotationEditorMode!==obj.mode||layer.div.classList.contains('nonEditing')){
   if(++attempts<70)requestAnimationFrame(resolve);else mouseMode()
   return
  }
  waiting=null
  if(ed.editorType==='ink'){
   pickInk(ed)
   if(gesture&&!gesture.cancel){
    const p=gesture.last
    if(!gesture.done||p&&Math.hypot(p.clientX-e.clientX,p.clientY-e.clientY)>=2){
     // The original pointer may already be released while PDF.js loads a saved object.
     startObject({clientX:e.clientX,clientY:e.clientY,pointerId:e.pointerId,target:e.target,isTrusted:e.isTrusted&&!gesture.done})
     if(p&&objectDrag){
      objectDrag.final=gesture.done;transformObject(p.clientX,p.clientY)
      if(gesture.done)endObject(false)
     }
    }
   }
  }
  else if(ed.editorType==='freetext')selectForMove(ed)
  else{
   auxiliary=ed;document.body.classList.add('auxSelected')
   ui().setSelected(ed);ed.focus();state()
  }
  if(context)objectMenu(e,ed)
 }
 resolve()
}
window.addEventListener('pointerdown',e=>{
 if(e.button!==0||e.ctrlKey||e.shiftKey||!viewer.contains(e.target)||!ui()||!pickingMode())return
 if(picked&&boxUI.contains(e.target)){stop(e);startObject(e);return}
 if(auxiliary&&auxiliary.div?.contains(e.target))return
 if(pendingAreaIntent){stop(e);mouseMode();return}
 if(!picked&&!auxiliary&&!waiting&&app.pdfViewer.annotationEditorMode!==0)return
 if(e.target.closest('.freeTextEditor,.freeTextAnnotation')){
  if(picked||auxiliary||waiting){clearPick();app.pdfViewer.annotationEditorMode={mode:3,editId:e.target.closest('.freeTextEditor')?.federEditor?.uid||e.target.closest('.freeTextAnnotation')?.dataset.annotationId}}
  return
 }
 const obj=findObject(e)
 if(!obj&&!picked&&!auxiliary&&!waiting)return
 stop(e);clearPick()
 if(obj)activateObject(obj,e,false);else mouseMode()
},true)
window.addEventListener('contextmenu',e=>{
 if(!pickingMode()||!ui()||!viewer.contains(e.target)||e.target.closest('.freeTextEditor'))return
 const annotation=e.target.closest('.freeTextAnnotation')
 if(annotation){
  stop(e);clearPick();stopShapes()
  activateObject({index:+annotation.closest('.page').dataset.pageNumber-1,id:annotation.dataset.annotationId,mode:3},e,true);return
 }
 if(picked&&boxUI.contains(e.target)){stop(e);objectMenu(e,picked);return}
 const obj=findObject(e)
 if(!obj)return
 stop(e);clearPick();stopShapes();activateObject(obj,e,true)
},true)
window.addEventListener('keydown',e=>{
 if(e.target.closest?.('input,textarea,dialog,[contenteditable=true]')||!app.pdfDocument)return
 if(e.key==='Escape'&&!cutting&&!shapeKind){stop(e);mouseMode();return}
 if(e.key==='Delete'&&pickingMode()){
  const ed=picked||auxiliary||ui()?.firstSelectedEditor
  if(ed&&ed.editorType!=='freetext'){stop(e);deleteObject(ed)}
 }
},true)
app.eventBus.on('annotationeditormodechanged',()=>{if(picked&&!ink()||auxiliary&&app.pdfViewer.annotationEditorMode===0)clearPick();state()
 if(picked||auxiliary)state()})
let pickedSyncFrame=0
function schedulePickedSync(){
 if(!picked||pickedSyncFrame)return
 pickedSyncFrame=requestAnimationFrame(()=>{pickedSyncFrame=0;if(picked)syncPicked()})
}
for(const type of ['scalechanging','rotationchanging','annotationeditorstateschanged'])app.eventBus.on(type,schedulePickedSync)
{
 const nativePrint=window.print.bind(window)
 const dlg=document.createElement('dialog')
 dlg.id='printDesk'
 dlg.setAttribute('aria-labelledby','pdTitle')
 dlg.innerHTML='<div class="head studioHead"><div><h2 id="pdTitle">Drucken</h2><p id="pdName"></p></div><button id="pdClose" aria-label="Schliessen">'+icons.x+'</button></div>'+
 '<div class="printBody"><section><fieldset><legend>Seitenauswahl</legend>'+
 '<label><input type="radio" name="pd" value="all" checked>Alle Seiten</label>'+
 '<label><input type="radio" name="pd" value="current">Aktuelle Seite</label>'+
 '<label><input type="radio" name="pd" value="range">Eigener Bereich</label>'+
 '<input id="pdRange" placeholder="z. B. 1-3, 5, 8" aria-label="Seitenbereich" autocomplete="off"></fieldset>'+
 '<p id="pdCount" role="status"></p><footer><p>Im nächsten Schritt wählst du den Drucker, die Anzahl Kopien und die Farbe.</p>'+
 '<button class="solid" id="pdGo">Drucker wählen '+icons["arrow-up-right"]+'</button></footer></section>'+
 '<article><div id="pdPaper"></div><nav aria-label="Druckvorschau"><button id="pdBack" aria-label="Vorherige Seite">'+icons["chevron-right"]+'</button><span id="pdPage"></span><button id="pdNext" aria-label="Nächste Seite">'+icons["chevron-right"]+'</button></nav></article></div>'
 document.body.append(dlg)
 const range=$('pdRange'),[all,current,custom]=dlg.querySelectorAll('input[type=radio]')
 let doc,total,chosen,index,task,serial=0
 let snapshot=null,snapshotDoc=null,snapshotStorage=null,snapshotRev=-1,shownRev=-1
 function dropSnapshot(){snapshot=snapshotDoc=snapshotStorage=null;snapshotRev=shownRev=-1}
 function clearPaper(paper){
  // These are displayed, already completed canvases. Pending render canvases
  // are released by their own finally block after cancellation/settlement.
  for(const canvas of paper.querySelectorAll('canvas'))canvas.width=canvas.height=0
  paper.replaceChildren()
 }
 function cancelPreview(){
  const pending=task;task=null
  pending?.cancel()
 }
 function parseRange(){
  const set=new Set()
  for(const piece of range.value.split(',')){
   const match=piece.trim().match(/^(\d+)(?:\s*[-–]\s*(\d+))?$/)
   if(!match)return []
   const lo=+match[1],hi=+(match[2]||lo)
   if(lo<1||hi>total||hi<lo)return []
   for(let i=lo;i<=hi;i++)set.add(i)
  }
  return [...set].sort((a,b)=>a-b)
 }
 async function show(){
  const id=++serial,n=chosen[index],paper=$('pdPaper'),source=doc
  const current=()=>serial===id&&dlg.open&&doc===source&&source===app.pdfDocument
  cancelPreview();shownRev=-1
  $('pdBack').disabled=index===0
  $('pdNext').disabled=index>=chosen.length-1
  $('pdPage').textContent=n?'Seite '+n+' von '+total:''
  $('pdGo').disabled=true
  clearPaper(paper)
  if(!n||!current())return
  let canvas=null,renderTask=null,displayed=false
  try{
   // mouseMode settles any active draft; wait for its queued editor transition
   // as well, rather than snapshotting partially promoted annotations.
   await app.pdfViewer.federModeQueue
   if(!current())return
   if(ui()&&ui().getMode()!==0)throw Error('Annotation mode is not ready')
   const page=app.pdfViewer.getPageView(n-1)?.pdfPage||await source.getPage(n)
   if(!current())return
   const storage=source.annotationStorage,revision=rev
   // PDF.js PrintAnnotationStorage serializes and clones the whole document.
   // Reuse only the same immutable snapshot at the exact same revision.
   if(!snapshot||snapshotDoc!==source||snapshotStorage!==storage||snapshotRev!==revision){
    snapshot=storage.print;snapshotDoc=source;snapshotStorage=storage;snapshotRev=revision
   }
   const rotation=(page.rotate+app.pdfViewer.pagesRotation)%360
   const v=page.getViewport({scale:1,rotation})
   const viewport=page.getViewport({scale:1300/Math.max(v.width,v.height),rotation})
   canvas=document.createElement('canvas')
   canvas.width=Math.ceil(viewport.width);canvas.height=Math.ceil(viewport.height)
   renderTask=task=page.render({canvas,canvasContext:canvas.getContext('2d'),viewport,intent:'print',annotationMode:3,printAnnotationStorage:snapshot})
   await renderTask.promise
   if(task===renderTask)task=null
   if(!current())return
   if(revision!==rev||storage!==source.annotationStorage){dropSnapshot();void show();return}
   paper.append(canvas);displayed=true;shownRev=revision;$('pdGo').disabled=false
  }catch(e){if(current())paper.textContent='Vorschau nicht verfügbar'}
  finally{
   if(task===renderTask)task=null
   if(canvas&&!displayed)canvas.width=canvas.height=0
  }
 }
 function choose(){
  chosen=all.checked?Array.from({length:total},(_,i)=>i+1):current.checked?[Math.max(1,Math.min(total,app.page))]:parseRange()
  index=Math.max(0,chosen.indexOf(app.page))
  $('pdCount').textContent=chosen.length?chosen.length+(chosen.length===1?' Seite ausgewählt':' Seiten ausgewählt'):'Seiten von 1 bis '+total+' eingeben.'
  range.setAttribute('aria-invalid',!chosen.length)
  range.hidden=!custom.checked
  show()
 }
 dlg.onchange=e=>{if(e.target.type==='radio'){choose();if(custom.checked)range.focus()}}
 range.oninput=()=>{custom.checked=true;choose()}
 range.onfocus=()=>{if(!custom.checked){custom.checked=true;choose()}}
 $('pdClose').onclick=()=>dlg.close()
 $('pdBack').onclick=()=>{index--;show()}
 $('pdNext').onclick=()=>{index++;show()}
 dlg.onclose=()=>{if(dlg.open)return;serial++;cancelPreview();clearPaper($('pdPaper'));dropSnapshot();doc=null}
 $('pdGo').onclick=()=>{
  if($('pdGo').disabled||!chosen.length||doc!==app.pdfDocument)return
  // The actual print service takes its own fresh storage snapshot. Do not
  // send a changed document while the user is looking at an older preview.
  if(shownRev!==rev||snapshotStorage!==doc.annotationStorage){void show();return}
  window.federPrintPages=all.checked?null:chosen.slice()
  window.federPrintRotation=app.pdfViewer.pagesRotation
  dlg.close()
  try{nativePrint()}finally{window.federPrintPages=null;window.federPrintRotation=null}
 }
 window.print=()=>{
  if(!app.pdfDocument||!app.pdfViewer.printingAllowed||app.printService||document.querySelector('dialog[open]'))return
  if(ui()?.federHasPendingImage)return tell(tr('Das Bild wird noch geladen. Bitte warte kurz.'))
  if(cutting||block||window.federBusy()||textGesture||composingText)return tell('Schließe zuerst die Bearbeitung ab.')
  if(ui())mouseMode();else finishEdit()
  dropSnapshot()
  doc=app.pdfDocument;total=doc.pagesMapper?.pagesNumber??doc.numPages
  $('pdName').textContent=docName||app._docFilename||'PDF'
  current.disabled=custom.disabled=range.disabled=!!doc.isPureXfa
  all.checked=true;range.value=''
  dlg.showModal();choose()
 }
}

let textMove=null
function addTextFrame(ed){
 if(!ed?.div||ed.div.querySelector('.federTextWidth'))return
 for(const side of ['top','right','bottom','left']){
  const edge=document.createElement('span')
  edge.className='federTextEdge';edge.dataset.side=side;edge.title='Text am Rahmen verschieben'
  edge.setAttribute('aria-hidden','true');ed.div.append(edge)
 }
 const width=document.createElement('span');width.className='federTextWidth';width.title='Textfeldbreite ändern'
 ed.div.append(width)
}
let textWidthDrag=null
function releaseTextCapture(g){
 try{if(g.grip?.hasPointerCapture(g.id))g.grip.releasePointerCapture(g.id)}catch{}
}
// All interruption paths run the same idempotent settlement. Explicit pointercancel
// rolls back; lost capture or window/tab switch preserves the last valid preview.
function finishTextWidth(cancel=false,refocus=false){
 const d=textWidthDrag;textWidthDrag=null
 if(!d)return
 releaseTextCapture(d)
 const {ed}=d
 if(d.doc!==app.pdfDocument||ed.deleted||!ed.div)return
 const next=ed.federWidth??0
 if(cancel||!Number.isFinite(next)){
  if(next!==d.old)ed.federSetWidth(d.old)
  return
 }
 if(next!==d.old)ed.addCommands({cmd:()=>ed.federSetWidth(next),undo:()=>ed.federSetWidth(d.old),mustExec:false})
 if(refocus&&ed.isInEditMode()&&ed.editorDiv?.isConnected&&document.activeElement!==ed.editorDiv)ed.editorDiv.focus({preventScroll:true})
}
function finishTextMove(cancel=false,refocus=false){
 const g=textMove;textMove=null
 if(!g)return
 releaseTextCapture(g)
 const {ed}=g
 if(g.doc!==app.pdfDocument||ed.deleted||!ed.div)return
 if(cancel||!Number.isFinite(ed.x)||!Number.isFinite(ed.y)){restoreText(ed,g.old);return}
 if(ed.x!==g.old[0]||ed.y!==g.old[1]){
  ed.fixAndSetPosition();ed.translationDone()
  const next=[ed.x,ed.y]
  if(next[0]!==g.old[0]||next[1]!==g.old[1])ed.addCommands({cmd:()=>restoreText(ed,next),undo:()=>restoreText(ed,g.old),mustExec:false})
 }
 if(refocus&&ed.isInEditMode()&&ed.editorDiv?.isConnected&&document.activeElement!==ed.editorDiv)ed.editorDiv.focus({preventScroll:true})
}
function settleTextDrags(){finishTextWidth();finishTextMove()}
window.addEventListener('blur',settleTextDrags)
window.addEventListener('lostpointercapture',e=>{
 if(textWidthDrag?.id===e.pointerId&&(textWidthDrag.grip===e.target||!textWidthDrag.grip.isConnected||!textWidthDrag.grip.hasPointerCapture(e.pointerId)))finishTextWidth()
 if(textMove?.id===e.pointerId&&(textMove.grip===e.target||!textMove.grip.isConnected||!textMove.grip.hasPointerCapture(e.pointerId)))finishTextMove()
},true)
window.addEventListener('pointerdown',e=>{
 const grip=e.target.closest?.('.federTextWidth')
 if(!grip||e.button!==0)return
 const ed=grip.closest('.freeTextEditor')?.federEditor
 if(!ed||!ed.isInEditMode()&&!ed.isSelected)return
 settleTextDrags()
 const layer=ed.div.closest('.annotationEditorLayer');if(!layer)return
 const r=ed.div.getBoundingClientRect(),p=layer.getBoundingClientRect()
 const scale=ed.parentScale||1
 const deg=((ed.rotation-ed.parentRotation)%360+360)%360
 const vertical=deg===90||deg===270
 const direction=deg===90||deg===180?-1:1
 const usable=vertical?(direction>0?p.bottom-r.top:r.bottom-p.top):(direction>0?p.right-r.left:r.right-p.left)
 const initial=(vertical?ed.editorDiv.offsetWidth:r.width)/scale
 stop(e)
 textWidthDrag={ed,grip,doc:app.pdfDocument,id:e.pointerId,x:e.clientX,y:e.clientY,old:ed.federWidth||0,initial,scale,vertical,direction,max:Math.max(24,usable/scale-4)}
 if(e.isTrusted)grip.setPointerCapture(e.pointerId)
},true)
window.addEventListener('pointerdown',e=>{
 const grip=e.target.closest?.('.federTextEdge')
 if(!grip||e.button!==0)return
 const ed=grip.closest('.freeTextEditor')?.federEditor
 if(!ed?.isInEditMode())return
 settleTextDrags();stop(e);textMove={ed,grip,doc:app.pdfDocument,x:e.clientX,y:e.clientY,id:e.pointerId,old:[ed.x,ed.y]}
 if(e.isTrusted)grip.setPointerCapture(e.pointerId)
},true)
function restoreText(ed,point){
 ;[ed.x,ed.y]=point;ed.fixAndSetPosition();ed.translationDone()
}
// Width and position drags are mutually exclusive (each start calls
// settleTextDrags). Share one hot-path listener per pointer event.
for(const type of ['pointermove','pointerup','pointercancel'])window.addEventListener(type,e=>{
 const d=textWidthDrag?.id===e.pointerId?textWidthDrag:null
 const g=!d&&textMove?.id===e.pointerId?textMove:null
 if(!d&&!g)return
 const hover=textHover(e)||e.type==='pointermove'&&e.pointerType==='pen'&&!(e.buttons&1)
 if(!hover)stop(e)
 if(d){
  const {ed}=d
  const distance=(d.vertical?e.clientY-d.y:e.clientX-d.x)*d.direction
  if(d.doc!==app.pdfDocument||ed.deleted||!ed.div){finishTextWidth();return}
  if(type==='pointercancel'){finishTextWidth(true);return}
  if(!hover&&(Math.abs(distance)>=2||ed.federWidth!==d.old))ed.federSetWidth(Math.round(clamp(d.initial+distance/d.scale,24,d.max)*10)/10)
  if(type==='pointermove'&&!hover)return
  finishTextWidth(false,!hover)
  return
 }
 const {ed}=g
 if(g.doc!==app.pdfDocument||ed.deleted||!ed.div){finishTextMove();return}
 if(type==='pointercancel'){finishTextMove(true);return}
 if(!hover){
  ed.drag(...ed.screenToPageTranslation(e.clientX-g.x,e.clientY-g.y));g.x=e.clientX;g.y=e.clientY
 }
 if(type==='pointermove'&&!hover)return
 finishTextMove(false,!hover)
},true)
async function rulerStroke(s,x,y){
 const el=s.layer.closest('.page')
 if(!el)return
 const index=+el.dataset.pageNumber-1,doc=app.pdfDocument,manager=ui(),layer=manager?.getLayer(index)
 if(!doc||!layer?.div?.isConnected)return
 const r=el.getBoundingClientRect(),c=coordinates({pageIndex:index})
 const pt=(x,y)=>c.toPdf(x-r.left-el.clientLeft,y-r.top-el.clientTop)
 const [a,b]=pt(s.x,s.y),[d,f]=pt(x,y)
 const [n,thickness]=params.pen,h=thickness/2
 const color=colors[n].slice(1).match(/../g).map(x=>parseInt(x,16))
 const rect=[Math.min(a,d)-h,Math.min(b,f)-h,Math.max(a,d)+h,Math.max(b,f)+h]
 batchBusy++
 let ed=null
 try{
  ed=await layer.deserialize({annotationType:15,color,thickness,opacity:1,paths:{points:[new Float32Array([a,b,d,f])]},pageIndex:index,rect,rotation:0,deleted:false})
  if(doc!==app.pdfDocument||manager!==ui())return
  if(!layer.div.isConnected||manager.getLayer(index)!==layer)throw Error('Die Seite wurde gewechselt.')
  if(!ed)throw Error('Linie konnte nicht erstellt werden.')
  layer.add(ed);changed()
 }catch(err){if(doc===app.pdfDocument)tell('Linie konnte nicht gezeichnet werden. '+err.message)}
 finally{
  if(ed&&!ed.isAttachedToDOM&&ed._drawId!=null)try{ed.parent?.drawLayer?.remove(ed._drawId)}catch{}
  batchBusy--
 }
}
function previewNodes(editors,box){
 const parts=new Set(box?[box]:[])
 for(const ed of editors){
  if(ed.div)parts.add(ed.div)
  const svg=ed._drawId!=null&&$('path_'+ed._drawId)?.ownerSVGElement
  if(svg)parts.add(svg)
 }
 const nodes=[...parts].map(el=>({el,r:el.getBoundingClientRect(),origin:el.style.transformOrigin,scale:el.style.scale,translate:el.style.translate}))
 return {
  move(dx,dy,f,x,y){
   for(const {el,r} of nodes){
    if(f!==1||el.style.scale){el.style.transformOrigin='0 0';el.style.scale=String(f)}
    el.style.translate=(dx+(r.left-x)*(f-1))+'px '+(dy+(r.top-y)*(f-1))+'px'
   }
  },
  clear(){for(const n of nodes)Object.assign(n.el.style,{transformOrigin:n.origin,scale:n.scale,translate:n.translate})}
 }
}

const traces=[]
function trace(label,page){
 const row=new Date().toLocaleTimeString(federLocale)+'  '+label+(page?': Seite '+page.dataset.pageNumber+')':'')
 traces.push(row)
 if(traces.length>100)traces.shift()
}
const diagnostics=modal('diagnostics')
function showDiagnostics(){
 diagnostics.innerHTML='<div class="head"><h2>Diagnose</h2>'+button('closeLog','x','','Schließen')+'</div><p>Feder '+FEDER_VERSION+'. Letzte Aktionen in diesem Tab. Ohne Dateinamen und Textinhalte.</p><pre></pre><footer><button id="wipeLog">Leeren</button><button class="solid" id="copyLog">Kopieren</button></footer>'
 const log=diagnostics.querySelector('pre')
 log.textContent=traces.join('\n')||'Noch keine Ereignisse'
 $('closeLog').onclick=()=>diagnostics.close()
 $('wipeLog').onclick=()=>{traces.length=0;log.textContent='Noch keine Ereignisse'}
 $('copyLog').onclick=async()=>{try{await navigator.clipboard.writeText(log.textContent);$('copyLog').textContent='Kopiert'}catch{getSelection().selectAllChildren(log);$('copyLog').textContent='Mit Strg+C kopieren'}}
 diagnostics.showModal();log.scrollTop=log.scrollHeight
}
window.addEventListener('error',e=>trace('Skriptfehler: Zeile '+e.lineno))
window.addEventListener('unhandledrejection',()=>trace('Aktion fehlgeschlagen'))
const actions={textTool:['Textmodus','T'],pen:['Stift','S'],mark:['Marker','M'],rub:['Radierer','E'],rule:['Lineal','L'],rotate:['Drehen','R'],shapes:['Formen','F'],mouse:['Mausmodus','V'],cut:['Schneider','X']}
const defaultKeys=()=>Object.fromEntries(Object.entries(actions).map(([id,a])=>[id,a[1]]))
function loadKeys(){
 const keys=defaultKeys()
 try{
  const data=JSON.parse(localStorage.federKeys||'{}')
  for(const id in keys)if(typeof data[id]==='string'&&/^[A-Z0-9]?$/.test(data[id]))keys[id]=data[id]
 }catch{}
 return keys
}
let bindings=loadKeys()
function keyHints(){
 for(const [id,key] of Object.entries(bindings)){
  const b=$(id);b.dataset.tip??=b.title||actions[id][0]
  b.title=b.dataset.tip+(key?' ('+key+')':'')
  if(key)b.setAttribute('aria-keyshortcuts',key);else b.removeAttribute('aria-keyshortcuts')
 }
}
keyHints()
window.addEventListener('storage',e=>{if(e.key==='federKeys'){bindings=loadKeys();keyHints()}})
function bindKeys(){
 const grid=$('keyGrid')
 grid.innerHTML=Object.keys(actions).map(id=>'<label>'+actions[id][0]+'<input type="text" readonly data-action="'+id+'" placeholder="–" aria-label="'+actions[id][0]+'"></label>').join('')
 const fields=[...grid.querySelectorAll('input')]
 function fill(keys){for(const el of fields)el.value=keys[el.dataset.action];$('keyWarning').textContent=''}
 fill(bindings)
 $('resetKeys').onclick=()=>fill(defaultKeys())
 $('showLog').onclick=showDiagnostics
 for(const el of fields)el.onkeydown=e=>{
  if(['Tab','Escape'].includes(e.key))return
  stop(e)
  const k=e.key.toUpperCase()
  if(k==='DELETE'||k==='BACKSPACE'){el.value='';$('keyWarning').textContent='';return}
  if(e.ctrlKey||e.altKey||e.metaKey||!(/^[A-Z0-9]$/).test(k))return
  const conflict=fields.find(other=>other!==el&&other.value===k)
  if(conflict){$('keyWarning').textContent=tr('{0} ist schon für „{1}“ belegt.').replace('{0}',k).replace('{1}',tr(actions[conflict.dataset.action][0]));return}
  el.value=k;$('keyWarning').textContent=''
 }
 return ()=>{bindings=Object.fromEntries(fields.map(el=>[el.dataset.action,el.value]));localStorage.federKeys=JSON.stringify(bindings);keyHints()}
}
function pageUnder(x,y){
 return document.elementsFromPoint(x,y).find(el=>el.classList.contains('page')&&viewer.contains(el))
}
window.addEventListener('keydown',e=>{
 if(e.defaultPrevented||e.altKey||e.ctrlKey||e.metaKey||e.isComposing||document.querySelector('dialog[open]')||typing(e.target)||e.target.isContentEditable||e.target.closest?.('#tools'))return
 if(e.key==='F8'){stop(e);if(!e.repeat)showDiagnostics();return}
 if(!app.pdfDocument||!ui()||cutting||block||active||batchBusy||multiDrag||objectDrag||textMove||straight||focusEditor?.isInEditMode())return
 const id=Object.keys(bindings).find(k=>bindings[k]===e.key.toUpperCase())
 if(!id||e.shiftKey&&id!=='rotate')return
 stop(e);if(e.repeat)return
 if(id==='textTool'){
  if(!isText())$('textTool').click()
  return
 }
 trace(actions[id][0]+': Taste')
 if(id==='rotate'&&e.shiftKey)$('rotate').onclick(e)
 else if(id!=='rub'||!erase)$(id).click()
},true)
function markSelected(){
 const sel=getSelection()
 if(!ui()||sel.isCollapsed||!sel.rangeCount||app.pdfViewer.annotationEditorMode!==0)return false
 const node=sel.anchorNode,layer=(node?.parentElement)?.closest('.textLayer')
 if(!layer||!viewer.contains(layer))return false
 if(!layer.contains(sel.focusNode)){tell('Markiere den Text auf jeweils einer Seite.');return true}
 if(!ui().getSelectionBoxes(layer)?.length)return false
 hide();tool='mark';erase=false
 ui().federDefaults(31,pastels[params.mark[0]])
 ui().highlightSelection('toolbar')
 trace('Textauswahl markiert',layer.closest('.page'))
 return true
}
$('mark').addEventListener('mousedown',e=>{if(e.button===0&&!getSelection().isCollapsed)e.preventDefault()})

initFederLocale();function readyTab(){if($('fileInput'))send('ready');else setTimeout(readyTab,20)}
readyTab()