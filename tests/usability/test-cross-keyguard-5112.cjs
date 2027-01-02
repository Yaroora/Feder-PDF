// Actual extracted capture listener order from modal, updater, toolbar modules.
// Synthetic event dispatch models stopImmediatePropagation; native CDP tests
// additionally prove the real browser order and focus restoration.
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),path=require('node:path');
const root=process.argv[2]||path.join(__dirname,'../..');const read=f=>fs.readFileSync(path.join(root,'web',f),'utf8').replace(/\r\n/g,'\n');
const modal=read('feder-modal-ui.js'),update=read('feder-update-ui.js'),main=read('feder.js');
const part=(s,start,end)=>{const a=s.indexOf(start);assert.ok(a>=0,start);const b=s.indexOf(end,a);assert.ok(b>a,end);return s.slice(a,b);};
const modalHandlers=part(modal,"  // Window-level viewer shortcuts",'  window.federModal');
const updateHandlers=part(update,"// A focused updater control","skip.addEventListener('change'");
const toolbarHandlers=part(main,'let fedActivationKey=null',"window.addEventListener('keydown',e=>{\n if(typing");
const handlers=new Map();let outsideClicks=0,updateClicks=0,modalClicks=0,leaked=0;let modalOpen=false;
class Button{constructor(kind){this.kind=kind;this.disabled=false;}closest(s){return s==='#fed button'&&this.kind==='outside'?this:null;}click(){if(this.kind==='update')updateClicks++;else if(this.kind==='modal'){modalClicks++;modalOpen=false;}else outsideClicks++;}}
const outside=new Button('outside'),updater=new Button('update'),modalButton=new Button('modal'),checkbox={kind:'checkbox',closest:()=>null};
class Event{constructor(type,init){this.type=type;Object.assign(this,init);this.defaultPrevented=false;this.stopped=false;}preventDefault(){this.defaultPrevented=true;}stopImmediatePropagation(){this.stopped=true;}}
class CustomEvent extends Event{}
const document={activeElement:outside,querySelector:s=>modalOpen&&s==='dialog[open]'?{}:null};
const window={addEventListener(type,fn){if(!handlers.has(type))handlers.set(type,[]);handlers.get(type).push(fn);},dispatchEvent(e){for(const fn of handlers.get(e.type)||[]){if(e.stopped)break;fn(e);}return !e.defaultPrevented;}};
const ctx={window,document,HTMLButtonElement:Button,CustomEvent,mockModal:{get open(){return modalOpen;},contains:e=>e===modalButton,querySelector:()=>modalButton},mockUpdater:{contains:e=>e===updater},mockPanel:{hidden:false},mockClose:{dataset:{action:'hide'}},outside,updater,modalButton};
vm.createContext(ctx);vm.runInContext(`(()=>{let active=null,activationKey=null;window.setMockModal=v=>{active=v?{dialog:mockModal,input:null}:null};${modalHandlers}})()`,ctx);
vm.runInContext(`(()=>{let activationKey=null;const shell=mockUpdater,panel=mockPanel,close=mockClose;function act(){};${updateHandlers}})()`,ctx);
vm.runInContext(`(()=>{${toolbarHandlers}})()`,ctx);
window.addEventListener('keydown',()=>leaked++);
function key(type,k,target,repeat=false){document.activeElement=target;const e=new Event(type,{key:k,target,repeat,ctrlKey:false,metaKey:false,altKey:false,shiftKey:false,isComposing:false});window.dispatchEvent(e);return e;}
function openModal(){modalOpen=true;window.setMockModal(true);document.activeElement=modalButton;}
function closeModal(){modalOpen=false;window.setMockModal(false);document.activeElement=outside;}
let failures=0,pass=0;function check(ok,label){console.log(ok?'PASS':'FAIL',label);if(ok)pass++;else failures++;}
key('keydown','Enter',updater);check(updateClicks===1,'actual updater handler activates before modal');openModal();key('keyup','Enter',modalButton);closeModal();key('keydown','Enter',outside);check(outsideClicks===1,'modal keyup releases earlier updater activation so fresh toolbar Enter works');key('keyup','Enter',outside);
const prior=outsideClicks;key('keydown',' ',outside);check(outsideClicks===prior+1,'actual toolbar handler activates before modal');openModal();key('keyup',' ',modalButton);closeModal();key('keydown',' ',checkbox);const checkboxUp=key('keyup',' ',checkbox);check(!checkboxUp.defaultPrevented,'modal keyup releases earlier toolbar activation so fresh checkbox Space default is preserved');key('keydown',' ',outside);check(outsideClicks===prior+2,'fresh toolbar Space still activates after modal');key('keyup',' ',outside);
openModal();key('keydown','Enter',modalButton);closeModal();let priorOutside=outsideClicks;key('keydown','Enter',outside,true);key('keydown','Enter',outside);check(outsideClicks===priorOutside,'held modal Enter cannot activate restored toolbar');key('keyup','Enter',outside);key('keydown','Enter',outside);check(outsideClicks===priorOutside+1,'fresh press after modal release works');key('keyup','Enter',outside);
console.log('TOTAL',pass,'pass',failures,'fail (extracted key listener model)');process.exitCode=failures?1:0;
