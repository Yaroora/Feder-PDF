import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
const s=fs.readFileSync(new URL('../../web/feder.js',import.meta.url),'utf8').replace(/\r\n/g,'\n')
const i=s.indexOf('function clearReleasedPagePointer(e){'),j=s.indexOf('function installPageGestures(){',i)
assert.ok(i>=0&&j>i)
const helper=s.slice(i,j)
function check(e,expected){
 const ctx={active:7};vm.createContext(ctx);vm.runInContext(helper,ctx)
 ctx.clearReleasedPagePointer({isTrusted:true,pointerId:7,pointerType:'mouse',buttons:0,pressure:0,...e});assert.equal(ctx.active,expected)
}
for(const pointerType of ['mouse','pen']){
 check({pointerType},0)
 check({pointerType,buttons:1},7)
 check({pointerType,buttons:2},7)
 check({pointerType,buttons:32},7)
 check({pointerType,pressure:.35},7)
 check({pointerType,isTrusted:false},7)
 check({pointerType,pointerId:8},7)
}
check({pointerType:'touch'},7);check({pointerType:''},7)
console.log('PASS matching genuine mouse/pen hover clears stale pointer; held transfer/pressure, other IDs, touch and synthetic events do not')
assert.ok(s.includes("if(e.pointerType!=='touch'){\n   if(move)clearReleasedPagePointer(e)"))
assert.ok(s.includes("window.addEventListener('lostpointercapture',e=>{\n  clearReleasedPagePointer(e)\n  // A normal transfer"))
assert.equal((s.match(/\bclearReleasedPagePointer\(e\)/g)||[]).length,3)
console.log('PASS reuse existing non-touch pointermove and capture listeners; no new global event registration')
assert.ok(s.includes('!!active||!!textMove||!!textWidthDrag'))
assert.ok(s.includes('!active&&!cutting&&!objectDrag'))
console.log('PASS actual busy and wheel gating depend on the cleared active state')
console.log('TOTAL 3 source-level active-pointer ownership checks.')
