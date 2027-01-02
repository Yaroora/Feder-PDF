import fs from 'node:fs'
import assert from 'node:assert/strict'
import vm from 'node:vm'
const text=fs.readFileSync(process.argv[2]||new URL('../../web/feder.js',import.meta.url),'utf8')
const a=text.indexOf('function clearSaveReceipt(job)'),b=text.indexOf('function resetSaveIntents()',a),c=text.indexOf(" case 'next':{"),d=text.indexOf(" case 'saved':{",c)
assert.ok(a>=0&&b>a&&c>b&&d>c)
const code=text.slice(a,b)+'\nfunction onNext(m){switch(m.action){'+text.slice(c,d)+'}}'
let pass=0
function check(label,fn){fn();console.log('PASS SAVE BYTES '+label);pass++}
const input=Uint8Array.from({length:2*524288+137},(_,i)=>(i*37+11)&255)
function fixture(rebase){
 const doc={},sent=[],timers=new Map(),failed=[];let id=0
 const ctx=vm.createContext({job:{ticket:'fixture',sourceDoc:doc,fileGeneration:1,fileTicket:'file-1',bytes:input.slice(),offset:0,rebase},app:{pdfDocument:doc},fileOpenGeneration:1,activeFileTicket:'file-1',fileOriginalReady:()=>true,send:m=>sent.push(m),performance:{now:()=>0},tr:x=>x,fail:m=>failed.push(m),btoa:x=>Buffer.from(x,'binary').toString('base64'),setTimeout:fn=>{timers.set(++id,fn);return id},clearTimeout:n=>timers.delete(n)})
 vm.runInContext(code,ctx)
 return {ctx,sent,timers,failed,next:()=>ctx.onNext({action:'next',ticket:'fixture'}),retry(){const cb=[...timers.values()].at(-1);timers.clear();cb()}}
}
const normal=fixture(false);normal.next();normal.next();normal.next()
check('three chunks carry exact full serialized bytes before end',()=>{assert.equal(normal.ctx.job.bytes.byteLength,input.length);assert.equal(normal.sent.length,3);assert.ok(Buffer.concat(normal.sent.map(s=>Buffer.from(s.split(':data:')[1],'base64'))).equals(Buffer.from(input)),'chunk bytes differ')})
normal.next()
check('normal job releases only serialized bytes after all data and sends terminal end',()=>{assert.ok(normal.ctx.job.bytes===null,"normal serialized buffer remains retained");assert.equal(normal.ctx.job.endSent,true);assert.equal(normal.sent.at(-1),'save:fixture:end');assert.equal(normal.timers.size,1)})
normal.next();normal.retry()
check('duplicate next ignored and watchdog retransmits end only, never cleared data',()=>{assert.ok(normal.ctx.job.bytes===null,"normal serialized buffer remains retained");assert.deepEqual(normal.sent.slice(3),['save:fixture:end','save:fixture:end']);assert.equal(normal.failed.length,0)})
normal.ctx.app.pdfDocument={};normal.retry()
check('watchdog stale document fails without ever reopening released bytes',()=>{assert.equal(normal.ctx.job.terminal,true);assert.equal(normal.sent.length,5);assert.equal(normal.failed.length,1)})
const structural=fixture(true);structural.next();structural.next();structural.next();structural.next();structural.retry()
check('same-file structural rebase retains exact serialized bytes through end and retry',()=>{assert.ok(Buffer.from(structural.ctx.job.bytes).equals(Buffer.from(input)),"structural retained bytes differ");assert.deepEqual(structural.sent.slice(3),['save:fixture:end','save:fixture:end']);assert.equal(structural.ctx.job.endSent,true)})
console.log('SAVE BYTES TOTAL '+pass+' pass 0 fail')
