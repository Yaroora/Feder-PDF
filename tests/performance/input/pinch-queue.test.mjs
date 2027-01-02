import assert from 'node:assert/strict'
import { createPinchZoomQueue } from '../../../web/feder-wheel-queue.mjs'
import { OriginalScale } from './baseline-update-scale.mjs'
let count=0
function test(name,fn){fn();count++;console.log('PASS PINCH',name)}
function fixture(scale=1){let id=0;const state={doc:{},scale,rotation:0,mode:0,page:null,left:0,top:0,allowed:true},jobs=new Map(),calls=[];
 const q=createPinchZoomQueue({snapshot:()=>({...state}),apply:(factor,origin)=>{const original=new OriginalScale(state.scale);original.updateScale({scaleFactor:factor,origin});state.scale=original._currentScale;calls.push({factor,origin})},requestFrame:f=>{jobs.set(++id,f);return id},cancelFrame:i=>jobs.delete(i)})
 return {state,q,calls,jobs,run:()=>{for(const [id,fn] of [...jobs]){jobs.delete(id);fn()}}}
}
test('100 same-frame events, original clamp and last origin',()=>{const m=fixture();for(let i=0;i<100;i++)m.q.push(.01,[i,i+1]);assert.equal(m.jobs.size,1);m.run();assert.equal(m.calls.length,1);assert.equal(m.calls[0].factor,Math.exp(.55));assert.deepEqual(m.calls[0].origin,[99,100])})
test('zero-sum, zero, NaN and infinity do not apply',()=>{const m=fixture();m.q.push(.2,[0,0]);m.q.push(-.2,[0,0]);m.q.push(0,[0,0]);m.q.push(NaN,[0,0]);m.q.push(Infinity,[0,0]);m.run();assert.equal(m.calls.length,0)})
test('document, scale, rotation, mode, page, scroll/layout invalidate accepted pinch',()=>{for(const key of ['doc','scale','rotation','mode','page','left','top']){const m=fixture();m.q.push(.2,[0,0]);m.state[key]=key==='doc'?{}:1+(m.state[key]||0);m.run();assert.equal(m.calls.length,0,key)}})
test('new ingress after stale geometry starts new pinch only',()=>{const m=fixture();m.q.push(.3,[0,0]);m.state.top=5;m.q.push(-.2,[2,3]);m.run();assert.equal(m.calls.length,1);assert.equal(m.calls[0].factor,Math.exp(-.2));assert.deepEqual(m.calls[0].origin,[2,3])})
test('denied before ingress or before animation frame never applies',()=>{for(const before of [true,false]){const m=fixture();if(before)m.state.allowed=false;m.q.push(.2,[0,0]);m.state.allowed=false;m.run();assert.equal(m.calls.length,0)}})
test('cancel removes callback and next gesture works',()=>{const m=fixture();m.q.push(.2,[0,0]);m.q.cancel();assert.equal(m.jobs.size,0);m.run();m.q.push(-.2,[5,6]);m.run();assert.equal(m.calls.length,1)})
test('flush happens once, explicit next input sees settled scale',()=>{const m=fixture();m.q.push(.2,[0,0]);m.q.flush();assert.equal(m.state.scale,1.22);m.run();assert.equal(m.calls.length,1)})
test('same-frame sign reversals preserve original sum rather than per-event clamping',()=>{const m=fixture();m.q.push(.95,[0,0]);m.q.push(-.8,[0,0]);m.run();assert.equal(m.calls[0].factor,Math.exp(.95-.8))})
test('2000 deterministic randomized pinch sequences match original clamp and scale arithmetic',()=>{let seed=0x789a;for(let j=0;j<2000;j++){seed=(seed*1664525+1013904223)>>>0;const base=.1+(seed%249)/10,m=fixture(base);let sum=0;for(let i=0;i<20;i++){seed=(seed*1664525+1013904223)>>>0;const d=((seed%199)-99)/100;sum+=d;m.q.push(d,[i,j])}const original=new OriginalScale(base);if(sum)original.updateScale({scaleFactor:Math.exp(Math.max(-.55,Math.min(.55,sum)))});m.run();assert.equal(m.state.scale,original._currentScale,j)}})
console.log('PINCH TOTAL '+count+' pass 0 fail')
