import fs from 'node:fs';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const dir=path.dirname(fileURLToPath(import.meta.url));
const source=fs.readFileSync(path.join(dir,'../../Feder/Desk.cs'),'utf8').replace(/\r\n/g,'\n');
// Mechanically translate only the two small C# branch bodies to JS for
// callback-order/state tests. This is not C# compilation or WinForms QA.
function take(a,b){const i=source.indexOf(a),j=source.indexOf(b,i);assert(i>=0&&j>i);return source.slice(i,j).trim()}
function exact(s,a,b){assert.equal(s.split(a).length-1,1,a);return s.replace(a,b)}
let queue=take('FederWindow QueueOpen(', '    internal void Open(string path');
queue=exact(queue,'FederWindow QueueOpen(string path,FederWindow? blank,bool lazy,out bool attachedBlank)','function QueueOpen(path,blank,lazy,output)');
queue=exact(queue,'attachedBlank=false;','output.attachedBlank=false;');
queue=exact(queue,'attachedBlank=true;','output.attachedBlank=true;');
queue=exact(queue,'return Add(path,useSpare:!lazy);','return Add(path,null,-1,!lazy);');
queue=queue.replace(/\b(var|int) /g,'let ');
let batch=take('internal void OpenBatch(', '    internal void AddBlank()');
batch=exact(batch,'internal void OpenBatch(IEnumerable<string> paths,TabGroup? group=null,FederWindow? source=null)','function OpenBatch(paths,group=null,source=null)');
batch=exact(batch,'FederWindow? last=null;','let last=null;');
batch=exact(batch,'var missing=new List<string>();','let missing=[];');
batch=exact(batch,'foreach(var path in paths)','for(const path of paths)');
batch=exact(batch,'missing.Add(path)','missing.push(path)');
batch=exact(batch,'QueueOpen(Path.GetFullPath(path),blank,true,out _)','QueueOpen(Path.GetFullPath(path),blank,true,{})');
batch=exact(batch,'if(missing.Count>0)','if(missing.length>0)');
batch=exact(batch,'string.Join("\\n",missing.Take(3))+(missing.Count>3?"\\n…":"")','missing.slice(0,3).join("\\n")+(missing.length>3?"\\n…":"")');
batch=exact(batch,'_=NoticeAsync(title,description);','NoticeAsync(title,description);');
batch=batch.replace(/\b(var|bool) /g,'let ');

function host(){
 const log=[],tabs=[],valid=new Set(['a.pdf','b.pdf','c.pdf','d.pdf','e.pdf','f.pdf']);
 tabs.Contains=t=>tabs.includes(t);tabs.IndexOf=t=>tabs.indexOf(t);
 const ctx={tabs,active:null,IsDisposed:false,exiting:false,checking:false,ModalOpen:false,spare:true,
  strip:{Reveal:()=>log.push(['reveal'])},RefreshTabs:()=>log.push(['refresh']),Schedule:()=>log.push(['schedule']),
  IsPdf:p=>valid.has(p),Path:{GetFullPath:p=>p},FederLocale:{T:s=>s},
  NoticeAsync:(title,description)=>log.push(['modal',title,description]),
  Find:p=>tabs.find(t=>t.FilePath===p)??null,
  Add:(p,pos=null,index=-1,useSpare=true)=>{
   const t=tab(p,useSpare&&ctx.spare,null);
   if(useSpare&&ctx.spare){ctx.spare=false;log.push(['spare-add',p])}
   if(index<0)tabs.push(t);else tabs.splice(index,0,t);
   log.push(['add',p,useSpare]);return t
  },
  Drop:t=>{tabs.splice(tabs.indexOf(t),1);if(ctx.active===t)ctx.active=null;log.push(['drop',t.FilePath])},
  Assign:(t,g)=>{t.Group=g;log.push(['assign',t.FilePath,g])},
  SelectTab:t=>{ctx.active=t;log.push(['select',t.FilePath]);if(!t.Started&&ctx.spare){ctx.spare=false;log.push(['spare-select',t.FilePath])}t.Started=true;}
 };
 function tab(p,started=true,g=null){
  const t={FilePath:p,Started:started,StartupFailed:false,RendererExited:false,IsDisposed:false,Group:g,ready:started};
  t.Attach=(path,pos)=>{t.FilePath=path;log.push(['attach',path])};
  t.TryBatchOpenNotice=msg=>{if(!t.ready)return false;log.push(['toast',t.FilePath,msg]);return true};
  return t
 }
 function put(p,started=true,g=null){const t=tab(p,started,g);tabs.push(t);return t}
 vm.createContext(ctx);vm.runInContext(queue+'\n'+batch,ctx);
 const events=k=>log.filter(e=>e[0]===k);
 return {ctx,tabs,log,put,events,open:(...args)=>ctx.OpenBatch(...args)};
}
let checks=0;
function test(label,fn){fn();checks++;console.log('PASS '+label)}
test('ordered valid batch attaches blank once, defers intermediate renderers and selects final once',()=>{
 const h=host();const blank=h.put(null);h.ctx.active=blank;h.open(['a.pdf','b.pdf','c.pdf']);
 assert.deepEqual(h.tabs.map(t=>t.FilePath),['a.pdf','b.pdf','c.pdf']);
 assert.equal(h.tabs[0],blank);assert.equal(h.tabs[1].Started,false);assert.equal(h.ctx.active.FilePath,'c.pdf');
 assert.deepEqual(h.events('attach'),[['attach','a.pdf']]);assert.deepEqual(h.events('select'),[['select','c.pdf']]);
 assert(h.events('add').every(e=>e[2]===false));assert.equal(h.events('spare-add').length,0)
});
test('existing duplicate before new document leaves blank available for new path',()=>{
 const h=host(),existing=h.put('a.pdf'),blank=h.put(null);h.ctx.active=blank;
 h.open(['a.pdf','b.pdf','a.pdf']);assert.equal(h.tabs.length,2);assert.equal(blank.FilePath,'b.pdf');
 assert.equal(h.ctx.active,existing);assert.equal(h.events('select').length,1)
});
test('invalid grouped drop never assigns the unrelated active tab and shows toast',()=>{
 const h=host(),a=h.put('a.pdf');h.ctx.active=a;h.open(['missing.pdf'],'group');
 assert.equal(a.Group,null);assert.equal(h.events('assign').length,0);assert.equal(h.events('toast').length,1);assert.equal(h.events('modal').length,0)
});
test('mixed input assigns each real target, no duplicate and one missing notice',()=>{
 const h=host(),a=h.put('a.pdf');h.ctx.active=a;h.open(['b.pdf','missing.pdf','c.pdf','b.pdf'],'g');
 assert.equal(a.Group,null);assert.equal(h.tabs.length,3);assert.equal(h.ctx.active.FilePath,'b.pdf');
 assert.deepEqual(h.events('assign').map(x=>x[1]),['b.pdf','c.pdf','b.pdf']);
 assert.equal(h.events('select').length,1);assert.equal(h.events('toast').length+h.events('modal').length,1)
});
test('live hidden source queues lazy file, refreshes once and never steals active',()=>{
 const h=host(),a=h.put('a.pdf'),b=h.put('b.pdf');h.ctx.active=b;h.open(['c.pdf'],null,a);
 assert.equal(h.ctx.active,b);assert.equal(h.tabs[2].Started,false);assert.equal(h.events('select').length,0);
 for(const e of ['reveal','refresh','schedule'])assert.equal(h.events(e).length,1)
});
for(const flag of ['checking','ModalOpen','exiting','IsDisposed'])test(flag+' blocks delayed batch before any mutation',()=>{
 const h=host(),a=h.put('a.pdf');h.ctx.active=a;h.ctx[flag]=true;h.open(['b.pdf'],null,a);
 assert.equal(h.tabs.length,1);assert.equal(h.log.length,0)
});
for(const flag of ['IsDisposed','RendererExited'])test(flag+' on source rejects stale result',()=>{
 const h=host(),a=h.put('a.pdf'),b=h.put('b.pdf');h.ctx.active=b;a[flag]=true;h.open(['c.pdf'],null,a);
 assert.equal(h.tabs.length,2);assert.equal(h.log.length,0)
});
test('detached source rejects stale result',()=>{
 const h=host(),a=h.put('a.pdf'),b=h.put('b.pdf');h.ctx.active=b;h.tabs.splice(0,1);h.open(['c.pdf'],null,a);
 assert.equal(h.tabs.length,1);assert.equal(h.log.length,0)
});
test('non-ready active notice may use fallback; hidden source never opens modal',()=>{
 const h=host(),a=h.put('a.pdf',false),b=h.put('b.pdf');h.ctx.active=a;h.open(['missing.pdf']);
 assert.equal(h.events('modal').length,1);h.log.length=0;h.ctx.active=b;h.open(['missing.pdf'],null,a);
 assert.equal(h.events('modal').length,0);assert.equal(h.events('select').length,0)
});
test('unstarted blank replacement keeps index/group and initial queue lazy',()=>{
 const h=host(),a=h.put('a.pdf'),blank=h.put(null,false,'g'),b=h.put('b.pdf');h.ctx.active=blank;
 h.open(['c.pdf','d.pdf']);assert.deepEqual(h.tabs.map(t=>t.FilePath),['a.pdf','c.pdf','b.pdf','d.pdf']);
 assert.equal(h.tabs[1].Group,'g');assert.equal(h.tabs[1].Started,false);assert.equal(h.ctx.active.FilePath,'d.pdf');
 assert.equal(h.events('select').length,1);assert.equal(h.events('spare-add').length,0)
});
test('empty list leaves current state untouched',()=>{const h=host(),a=h.put('a.pdf');h.ctx.active=a;h.open([]);assert.equal(h.log.length,0)});
test('multiple missing paths use one bounded notice',()=>{
 const h=host(),a=h.put('a.pdf');h.ctx.active=a;h.open(['m1.pdf','m2.pdf','m3.pdf','m4.pdf']);
 const toast=h.events('toast');assert.equal(toast.length,1);assert(toast[0][2].includes('m3.pdf'));assert(!toast[0][2].includes('m4.pdf'));assert(toast[0][2].includes('…'))
});
console.log('MOCK BATCH OPEN TOTAL '+checks+' pass 0 fail');
