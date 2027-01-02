// Deterministic DOM/bridge state mock for the actual component source. This is
// not a native browser test; native CDP checks live focus and checkbox defaults.
const fs=require('node:fs'), vm=require('node:vm'), assert=require('node:assert/strict');
const source=fs.readFileSync(require('node:path').join(__dirname,'../../web/feder-update-ui.js'),'utf8');
let doc;const winHandlers=new Map(),sent=[];let failBridge=false;
class El {
 constructor(id='',parent=null){this.id=id;this.parent=parent;this.children=[];if(parent)parent.children.push(this);this.dataset={};this.style={};this.attributes={};this.listeners=new Map();this._hidden=false;this._disabled=false;this.checked=false;this.textContent='';this.isConnected=true;this.htmlWrites=0;}
 contains(e){for(;e;e=e.parent)if(e===this)return true;return false;}
 get hidden(){return this._hidden;}set hidden(v){this._hidden=!!v;if(v&&this.contains(doc?.activeElement))doc.activeElement=doc.body;}
 get disabled(){return this._disabled;}set disabled(v){this._disabled=!!v;if(v&&doc?.activeElement===this)doc.activeElement=doc.body;}
 closest(q){for(let p=this;p;p=p.parent)if(q.includes('[hidden]')&&p.hidden||q.includes('[inert]')&&p.inert)return p;return null;}
 getClientRects(){return this.closest('[hidden],[inert]')?[]:[{}];}
 setAttribute(k,v){this.attributes[k]=String(v);}removeAttribute(k){delete this.attributes[k];}
 addEventListener(k,f){if(!this.listeners.has(k))this.listeners.set(k,[]);this.listeners.get(k).push(f);}
 fire(k,e){for(const f of this.listeners.get(k)||[])f(e);}
 focus(){if(!this.getClientRects().length||this.disabled)return;const prev=doc.activeElement;doc.activeElement=this;for(let p=this;p;p=p.parent)p.fire('focusin',{relatedTarget:prev,target:this});}
 click(){if(!this.disabled)this.fire('click',{target:this});}
 append(n){n.parent=this;this.children.push(n);}
 querySelector(sel){if(sel.startsWith('#'))return nodes.get(sel.slice(1));if(sel==='.fupdate-indicator-icon')return icon;return null;}
 set innerHTML(v){this.htmlWrites++;if(this.id==='federUpdateCentre')createTree(this);}
}
class Button extends El {}
const nodes=new Map();let icon;
function node(id,parent,button=false){const e=button?new Button(id,parent):new El(id,parent);nodes.set(id,e);return e;}
function createTree(s){nodes.set(s.id,s);const p=node('federUpdatePanel',s);p.hidden=true;node('federUpdateTitle',p);node('federUpdateClose',p,true);node('federUpdateVersion',p);node('federUpdateDescription',p);const progress=node('federUpdateProgress',p),track=node('federUpdateTrack',progress);node('federUpdateFill',track);node('federUpdatePercent',progress);node('federUpdateBytes',progress);const row=node('federUpdateSkipRow',p);node('federUpdateSkip',row);node('federUpdateSkipLabel',row);const footer=node('federUpdateFooter',p);node('federUpdateSecondary',footer,true);node('federUpdatePrimary',footer,true);const indicator=node('federUpdateIndicator',s,true);indicator.hidden=true;icon=new El('indicatorIcon',indicator);node('federUpdateIndicatorText',indicator);}
doc={body:new El('body'),documentElement:new El('html'),createElement:()=>new El(),getElementById:id=>nodes.get(id)};doc.activeElement=doc.body;const prefs=node('prefs',doc.body,true),editor=node('editor',doc.body);
const win={addEventListener:(type,fn)=>{if(!winHandlers.has(type))winHandlers.set(type,[]);winHandlers.get(type).push(fn);}};
const ctx={document:doc,window:win,HTMLButtonElement:Button,chrome:{webview:{postMessage:m=>{if(failBridge)throw Error('synthetic bridge unavailable');sent.push(JSON.parse(m.slice('federUpdate:'.length)));},addEventListener(){}}}};
vm.createContext(ctx);vm.runInContext(source,ctx);const apply=win.federUpdateUi.apply,$=id=>nodes.get('federUpdate'+id),phase=(kind,open,extra={})=>({id:'tx',kind,open,title:kind,cancel:'Cancel',indicator:kind,...extra});
function key(type,k,repeat=false){const e={target:doc.activeElement,key:k,repeat,ctrlKey:false,altKey:false,metaKey:false,shiftKey:false,isComposing:false,preventDefault(){this.prevented=true;},stopImmediatePropagation(){this.stopped=true;}};for(const f of winHandlers.get(type)||[])f(e);return e;}
let pass=0;function check(ok,label){assert.ok(ok,label);console.log('PASS',label);pass++;}
prefs.focus();apply(phase('downloading',false,{percent:30}),true);check(doc.activeElement===prefs&&!$('Indicator').hidden,'background arrival does not steal editor/toolbar focus');
$('Indicator').focus();let n=sent.length;key('keydown','Enter');check(sent.length===n+1&&sent.at(-1).action==='show'&&doc.activeElement===$('Close'),'keyboard indicator activation hands focus to safe close');
key('keydown','Enter',true);key('keydown','Enter');check(sent.length===n+1,'repeat and same held key do not activate new control');key('keyup','Enter');
apply(phase('downloading',true,{percent:40}),true);key('keydown','Escape');check(sent.at(-1).action==='hide'&&doc.activeElement===$('Indicator'),'Escape hides but keeps transfer focus on indicator');key('keyup','Escape');
apply(phase('downloading',false,{percent:41}),true);n=icon.htmlWrites;apply(phase('downloading',false,{percent:42}));apply(phase('downloading',false,{percent:43}));check(icon.htmlWrites===n,'hidden transfer refresh retains same indicator SVG');
$('Indicator').focus();key('keydown',' ');check(sent.at(-1).action==='show'&&doc.activeElement===$('Close'),'Space opens panel once');apply(phase('ready',true),true);n=sent.length;key('keydown',' ',true);key('keydown',' ');check(sent.length===n&&doc.activeElement===$('Close'),'held Space across ready transition cannot activate another action');key('keyup',' ');
apply(phase('downloading',true,{percent:99}),true);$('Primary').focus();apply(phase('ready',true),true);check(doc.activeElement===$('Close')&&$('Primary').dataset.action==='restart','primary action changing to Restart moves to non-destructive close');
editor.focus();apply(phase('offer',true),true);check(doc.activeElement===editor,'new background offer does not focus itself');
$('Skip').focus();const space=key('keydown',' ');check(!space.prevented&&space.stopped,'checkbox retains browser default Space behavior');if(!space.prevented)$('Skip').checked=!$('Skip').checked;key('keyup',' ');check($('Skip').checked&&doc.activeElement===$('Skip'),'checkbox mock toggles and retains focus');
key('keydown','Escape');key('keyup','Escape');apply(phase('idle',false),true);check(doc.activeElement===editor&&$('Centre').hidden,'dismiss restores invoking document control');
apply(phase('downloading',false,{percent:8}),true);$('Indicator').focus();failBridge=true;key('keydown','Enter');key('keyup','Enter');check(!$('Indicator').hidden&&$('Panel').hidden&&doc.activeElement===$('Indicator'),'failed bridge show rolls back and restores indicator focus');failBridge=false;key('keydown','Enter');key('keyup','Enter');check(!$('Panel').hidden&&sent.at(-1).action==='show','same keyboard action can retry after bridge failure');
apply(phase('offer',true),true);$('Close').focus();failBridge=true;key('keydown','Escape');key('keyup','Escape');check(!$('Panel').hidden&&doc.activeElement===$('Close'),'failed bridge dismiss rolls back visible offer and focus');failBridge=false;key('keydown','Escape');key('keyup','Escape');check($('Centre').hidden&&sent.at(-1).action==='later','offer dismiss succeeds on retry without stale visibility override');
console.log('TOTAL',pass,'pass 0 fail (DOM mock)');
