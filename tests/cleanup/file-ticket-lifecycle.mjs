import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const here=path.dirname(fileURLToPath(import.meta.url));
const candidate=fs.readFileSync(process.argv[2]||path.join(here,'../../web/feder.js'),'utf8').replace(/\r\n/g,'\n');
function take(s,a,b){const i=s.indexOf(a),j=s.indexOf(b,i);assert(i>=0&&j>i,[a,b]);return s.slice(i,j)}
const helper=take(candidate,'const taggedFileLoads=','$(\'open\').onclick');
const load=take(candidate," case 'load':{"," case 'next':{");
const error=take(candidate," case 'load-error':"," case 'restore-approved':{");
function engine(tagged){
 let n=0,uid=0,openIntent=0;const resets=[],sent=[],opened=[],revoked=[],notices=[],loadStates=[],clearedErrors=[],live=new Map();
 const ctx={globalThis:null,window:{},FEDER_FILE_TOKENS:tagged,FEDER_FILE_OWNER_TOKENS:tagged,delay:null,autoDue:0,clearTimeout:()=>{},send:m=>resets.push(m),blobFile:null,job:null,lastSaved:0,resumeSpot:null,docName:'',dirty:true,autosave:true,cutUndo:null,cutRedo:null,abortCutForFileOpen:()=>{},saveErrorOwner:null,clearSaveError:(owner,restore)=>{if(ctx.saveErrorOwner===owner){clearedErrors.push([owner,restore]);ctx.saveErrorOwner=null}},
  crypto:{randomUUID:()=>`00000000-0000-4000-8000-${String(++uid).padStart(12,'0')}`},chrome:{webview:{postMessageWithAdditionalObjects:(m,a)=>sent.push([m,a[0]])}},
  tell:x=>notices.push(x),tr:x=>x,loading:x=>loadStates.push(x),status:()=>{},URL:{createObjectURL:f=>{const u='blob:test/'+(++n);live.set(u,f);return u},revokeObjectURL:u=>{revoked.push(u);live.delete(u)}},
  app:{pdfDocument:null,open:async o=>{const intent=++openIntent,file=live.get(o.url);opened.push(file);if(ctx.failOpen)throw Error('synthetic open failure');if(ctx.pauseOpen)await ctx.pauseOpen;if(intent===openIntent)ctx.app.pdfDocument={file}}}};
 ctx.globalThis=ctx;vm.createContext(ctx);vm.runInContext(helper+'\nasync function onMessage(m){switch(m.action){'+load+error+'}}',ctx);
 const evaluate=s=>vm.runInContext(s,ctx);
 return {ctx,resets,sent,opened,revoked,notices,loadStates,clearedErrors,live,evaluate,post:f=>ctx.window.federFile(f),receive:m=>ctx.onMessage(m)};
}
let n=0;function check(label,fn){fn();n++;console.log('PASS '+label)}
const a={name:'a.pdf',bytes:[1,2]},b={name:'b.pdf',bytes:[3,4]},c={name:'c.pdf',bytes:[5]};
const h=engine(true);h.post(a);h.post(b);const t1=h.sent[0][0].slice(5),t2=h.sent[1][0].slice(5);
check('two overlapping distinct file selections carry distinct file tickets',()=>{assert.notEqual(t1,t2);assert.equal(h.sent[0][1],a);assert.equal(h.sent[1][1],b)});
await h.receive({action:'file-forwarded',ticket:t2});await h.receive({action:'load',ticket:t1});
check('first native load opens A even after second file selection/forward B',()=>{assert.deepEqual(h.opened,[a]);assert.equal(h.ctx.docName,'a.pdf');assert.equal(h.evaluate('pendingFileLoads.size'),0)});
await h.receive({action:'load',ticket:t2});await h.receive({action:'load',ticket:t1});
check('unknown/duplicate load cannot reopen or open other file',()=>assert.deepEqual(h.opened,[a]));
check('current object URL remains alive on completed load',()=>assert.equal(h.live.size,1));
h.post(b);let ticket=h.sent.at(-1)[0].slice(5);await h.receive({action:'load',ticket});
check('successful replacement retires previous URL but retains current',()=>{assert.deepEqual(h.opened,[a,b]);assert.equal(h.revoked.length,1);assert.equal(h.live.size,1);assert.equal([...h.live.values()][0],b)});
h.post(c);ticket=h.sent.at(-1)[0].slice(5);h.ctx.failOpen=true;
await assert.rejects(h.receive({action:'load',ticket}));h.ctx.failOpen=false;
check('failed File disowns original path with exact ticket and visible metadata retained',()=>{assert.equal(h.evaluate('fileOriginalReady()'),false);assert.deepEqual(h.resets,['reset:'+ticket]);assert.equal(h.ctx.docName,'b.pdf');assert.equal(h.ctx.app.pdfDocument.file,b);h.evaluate('abandonFileAssociation()');assert.equal(h.resets.length,1)});
check('failed open releases its own URL without retiring previous one',()=>{assert.equal(h.live.size,1);assert.equal([...h.live.values()][0],b);assert.equal(h.revoked.length,2)});
h.evaluate('releaseActiveFileUrl()');check('successful data-based replacement can release old File URL',()=>assert.equal(h.live.size,0));
const errors=engine(true);errors.post(a);errors.post(b);let ea=errors.sent[0][0].slice(5),eb=errors.sent[1][0].slice(5);
await errors.receive({action:'load-error',ticket:'unrelated',message:'stale'});await errors.receive({action:'load-error',ticket:ea,message:'A failed'});await errors.receive({action:'load',ticket:eb});
check('tagged error releases only its exact File; stale error ignored',()=>{assert.deepEqual(errors.notices,['A failed']);assert.deepEqual(errors.opened,[b]);assert.equal(errors.evaluate('pendingFileLoads.size'),0)});
const bounded=engine(true);for(let i=0;i<17;i++)bounded.post({name:i+'.pdf'});
check('pending files bounded without evicting earlier live request',()=>{assert.equal(bounded.sent.length,16);assert.equal(bounded.evaluate('pendingFileLoads.size'),16);assert.equal(bounded.notices.length,1)});
await bounded.receive({action:'load',ticket:bounded.sent[0][0].slice(5)});
check('capacity does not replace first selected file',()=>assert.equal(bounded.opened[0].name,'0.pdf'));
const legacy=engine(false);legacy.post(a);await legacy.receive({action:'load'});
check('legacy host retains untagged file protocol and opens provided File',()=>{assert.deepEqual(legacy.sent,[['file',a]]);assert.deepEqual(legacy.opened,[a]);assert.equal(legacy.ctx.blobFile,null)});
const stale=engine(true);let release;stale.ctx.pauseOpen=new Promise(r=>release=r);stale.post(a);const pa=stale.receive({action:'load',ticket:stale.sent[0][0].slice(5)});stale.ctx.pauseOpen=null;stale.post(b);await stale.receive({action:'load',ticket:stale.sent[1][0].slice(5)});release();await pa;
check('older asynchronous open completion cannot retire new active URL',()=>{assert.equal(stale.live.size,1);assert.equal([...stale.live.values()][0],b);assert.equal(stale.ctx.docName,'b.pdf')});
const staleFailure=engine(true);let rejectOld;staleFailure.ctx.pauseOpen=new Promise((_,reject)=>rejectOld=reject);staleFailure.post(a);const failedOld=staleFailure.receive({action:'load',ticket:staleFailure.sent[0][0].slice(5)});staleFailure.ctx.pauseOpen=null;staleFailure.post(b);await staleFailure.receive({action:'load',ticket:staleFailure.sent[1][0].slice(5)});rejectOld(Error('obsolete rejected File'));await failedOld;
check('obsolete rejected File cannot reset or fail current association',()=>{assert.equal(staleFailure.ctx.app.pdfDocument.file,b);assert.equal(staleFailure.evaluate('fileOriginalReady()'),true);assert.deepEqual(staleFailure.resets,[]);assert.equal(staleFailure.live.size,1);assert.equal(staleFailure.ctx.docName,'b.pdf')});
const concurrentError=engine(true);let finishOpen;concurrentError.ctx.pauseOpen=new Promise(r=>finishOpen=r);concurrentError.post(a);const waiting=concurrentError.receive({action:'load',ticket:concurrentError.sent[0][0].slice(5)});concurrentError.post(b);await concurrentError.receive({action:'load-error',ticket:concurrentError.sent[1][0].slice(5),message:'B failed'});
check('accepted but not opened File cannot be saved to original',()=>{assert.equal(concurrentError.evaluate('fileOriginalReady()'),false);assert.equal(concurrentError.evaluate('fileOpenPending'),1)});
check('another tagged pre-load failure does not hide accepted A loader',()=>{assert.deepEqual(concurrentError.loadStates,[true]);assert.deepEqual(concurrentError.notices,['B failed'])});finishOpen();await waiting;
check('success enables exact native original association',()=>{assert.equal(concurrentError.evaluate('fileOriginalReady()'),true);assert.equal(concurrentError.evaluate('activeFileTicket'),concurrentError.sent[0][0].slice(5))});
const card=engine(true);card.post(a);await card.receive({action:'load',ticket:card.sent.at(-1)[0].slice(5)});const cardOwner=card.ctx.app.pdfDocument;card.ctx.saveErrorOwner=cardOwner;card.post(b);card.ctx.failOpen=true;await assert.rejects(card.receive({action:'load',ticket:card.sent.at(-1)[0].slice(5)}));card.ctx.failOpen=false;
check('failed new File leaves old persistent save error owned by original',()=>{assert.equal(card.ctx.saveErrorOwner,cardOwner);assert.equal(card.clearedErrors.length,0)});
card.post(c);await card.receive({action:'load',ticket:card.sent.at(-1)[0].slice(5)});
check('successful replacement clears exact old save-error owner without restoring stale focus',()=>{assert.equal(card.ctx.saveErrorOwner,null);assert.equal(card.clearedErrors.length,1);assert.deepEqual(card.clearedErrors[0],[cardOwner,false])});
const cuts=engine(true);cuts.post(a);await cuts.receive({action:'load',ticket:cuts.sent.at(-1)[0].slice(5)});const oldCut={before:a,after:b};cuts.ctx.cutUndo=oldCut;cuts.ctx.cutRedo=oldCut;cuts.post(b);cuts.ctx.failOpen=true;await assert.rejects(cuts.receive({action:'load',ticket:cuts.sent.at(-1)[0].slice(5)}));cuts.ctx.failOpen=false;
check('failed genuine File replacement retains prior crop recovery bytes, not false success',()=>{assert.equal(cuts.ctx.cutUndo,oldCut);assert.equal(cuts.ctx.cutRedo,oldCut)});
cuts.post(c);await cuts.receive({action:'load',ticket:cuts.sent.at(-1)[0].slice(5)});
check('successful genuine File replacement releases prior crop undo and redo bytes',()=>{assert.equal(cuts.ctx.cutUndo,null);assert.equal(cuts.ctx.cutRedo,null)});
console.log('FILE TICKET SOURCE TOTAL '+n+' pass 0 fail');
