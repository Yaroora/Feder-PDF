// Execute the actual packed modal capture/consume/restore helpers. Native
// WebView2 tests separately prove the WinForms disable-before-show blur.
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),path=require('node:path');
const root=process.argv[2]||path.join(__dirname,'../..');
const read=f=>fs.readFileSync(path.join(root,f),'utf8').replace(/\r\n/g,'\n');
const src=read('web/feder-modal-ui.js');
function slice(start,end){const a=src.indexOf(start),b=src.indexOf(end,a);assert.ok(a>=0&&b>a);return src.slice(a,b)}
const helpers=slice('  const focusable =','  function finish('),closeCode=slice('  function close(id) {','  // Window-level viewer shortcuts');
assert.ok(src.includes('previousFocus: takePreviousFocus(model.id)')&&src.includes('Object.freeze({ prepare, open, close })'));
let open=false,document;
const element=id=>({id,isConnected:true,disabled:false,hidden:false,inert:false,closest(){return this.hidden||this.inert?this:null},getClientRects(){return this.hidden?[]:[{}]},focus(){document.activeElement=this}});
const body=element('body'),html=element('html'),prefs=element('prefs'),updater=element('updater'),other=element('other');
document={body,documentElement:html,activeElement:body,querySelector:s=>s==='dialog[open]'&&open?{}:null};
const ctx={document,prefs,updater,other,body,html};
vm.createContext(ctx);
vm.runInContext('let active=null,preparedFocus=null;const validValue=v=>typeof v==="string"||typeof v==="number"||typeof v==="boolean";function finish(){};'+helpers+closeCode,ctx);
const run=s=>vm.runInContext(s,ctx);
const dialog={contains:()=>false};ctx.dialog=dialog;
let pass=0;
function check(ok,label){assert.ok(ok,label);console.log('PASS',label);pass++}
document.activeElement=prefs;
check(run("prepare('native-1')")===true,'native request captures actual prior viewer control');
document.activeElement=body;
check(run("takePreviousFocus('native-1')")===prefs,'realistic native blur to BODY keeps exact captured prefs');
run('restoreFocus({previousFocus:prefs,dialog})');
check(document.activeElement===prefs,'actual restore helper restores exact control after dialog closes');
document.activeElement=body;
check(run("takePreviousFocus('native-1')")===body,'matching capture is consumed once');
document.activeElement=updater;run("prepare('native-2')");document.activeElement=html;
check(run("takePreviousFocus('native-2')")===updater,'updater control captured across native focus loss');
document.activeElement=prefs;run("prepare('native-3')");document.activeElement=other;
check(run("takePreviousFocus('native-3')")===other,'different actual control supersedes prepared ref');
document.activeElement=prefs;run("prepare('old')");document.activeElement=body;
check(run("takePreviousFocus('new')")===body&&run("takePreviousFocus('old')")===body,'wrong request never adopts or retains earlier id');
for(const property of ['disabled','hidden','inert']){
 document.activeElement=prefs;run("prepare('invalid')");prefs[property]=true;document.activeElement=body;
 check(run("takePreviousFocus('invalid')")===body,'captured target that became '+property+' not restored');
 prefs[property]=false;
}
document.activeElement=prefs;run("prepare('detached')");prefs.isConnected=false;document.activeElement=body;
check(run("takePreviousFocus('detached')")===body,'detached reference ignored');prefs.isConnected=true;
document.activeElement=prefs;run("prepare('cancel')");run("close('other')");document.activeElement=body;
check(run("takePreviousFocus('cancel')")===prefs,'unrelated close cannot clear prepared owner');
document.activeElement=prefs;run("prepare('cancel')");run("close('cancel')");document.activeElement=body;
check(run("takePreviousFocus('cancel')")===body,'matching close clears unused preparation');
open=true;document.activeElement=prefs;
check(run("prepare('blocked')")===false,'another actual dialog prevents preparation');
open=false;document.activeElement=other;run('restoreFocus({previousFocus:prefs,dialog})');
check(document.activeElement===other,'restore does not steal focus from different current control');
const host=read('Feder/DeskModal.cs'),part=host.slice(host.indexOf('modal=request;'),host.indexOf('var opening=t.Run'));
check(part.indexOf('prepare?.(')>0&&part.indexOf('strip.Enabled=false')>part.indexOf('prepare?.(')&&part.includes('request.RendererFailure.Task.IsCompleted||modal!=request'),'native prepares exact owner before disabling strip and fails closed on renderer loss');
const strip=read('Feder/Strip.cs');
for(const name of ['OnMouseDown','OnMouseUp','OnMouseMove','OnMouseWheel']){
 const i=strip.indexOf('protected override void '+name+'(');
 check(i>=0&&strip.slice(i,i+170).includes('desk.ModalOpen'),'native '+name+' blocked during prepare IPC');
}
console.log('MODAL PRE-DISABLE FOCUS TOTAL',pass,'pass 0 fail');
