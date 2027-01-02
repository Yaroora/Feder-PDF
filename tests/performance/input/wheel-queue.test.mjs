import assert from 'node:assert/strict';
import {OriginalScale} from './baseline-update-scale.mjs';
import {createWheelZoomQueue} from '../../../web/feder-wheel-queue.mjs';
let count=0;
function test(name,fn){fn();count++;console.log('PASS',name)}
function make(scale=1){let state={doc:{},scale,rotation:0,mode:0,left:0,top:0,allowed:true},jobs=new Map(),id=0,calls=[];
 const q=createWheelZoomQueue({snapshot:()=>({...state}),apply:(f,o)=>{calls.push({f,o});state.scale=Math.round(state.scale*f*100)/100},requestFrame:f=>{jobs.set(++id,f);return id},cancelFrame:i=>jobs.delete(i)});
 return {q,state,calls,jobs,run:()=>{for(const [i,f] of [...jobs]){jobs.delete(i);f()}}};}
function expected(scale,ticks){const original=new OriginalScale(scale);for(const steps of ticks)original.updateScale({steps});return original._currentScale}
test('100 equal-origin ticks produce one scale application',()=>{const m=make();for(let i=0;i<100;i++)m.q.push(1,[50,60]);assert.equal(m.calls.length,0);m.run();assert.equal(m.calls.length,1);assert.equal(m.state.scale,25)});
test('alternating steps preserve sequential rounding, not net sum',()=>{const m=make();const s=[1,-1,1,1,-2,3,-1];for(const t of s)m.q.push(t,[0,0]);m.run();assert.equal(m.state.scale,expected(1,s))});
test('clamp occurs after each event including reversal',()=>{for(const start of [.1,25]){const m=make(start),s=[5,-1,-8,3];for(const t of s)m.q.push(t,[0,0]);m.run();assert.equal(m.state.scale,expected(start,s))}});
test('changed origin flushes earlier steps, then batches new origin',()=>{const m=make();m.q.push(1,[1,2]);m.q.push(1,[3,4]);assert.equal(m.calls.length,1);m.run();assert.equal(m.calls.length,2);assert.deepEqual(m.calls.map(x=>x.o),[[1,2],[3,4]])});
test('different document never receives queued zoom',()=>{const m=make();m.q.push(1,[0,0]);m.state.doc={};m.run();assert.equal(m.calls.length,0)});
test('external scale choice supersedes queued wheel',()=>{const m=make();m.q.push(1,[0,0]);m.state.scale=2;m.run();assert.equal(m.calls.length,0)});
test('external scroll or rotation cancels stale anchor',()=>{for(const key of ['left','top','rotation','mode']){const m=make();m.q.push(1,[0,0]);m.state[key]++;m.run();assert.equal(m.calls.length,0)}});
test('overlay/hidden/rejected state prevents queued zoom',()=>{const m=make();m.q.push(1,[0,0]);m.state.allowed=false;m.run();assert.equal(m.calls.length,0)});
test('blur cancel removes scheduled callback',()=>{const m=make();m.q.push(1,[0,0]);m.q.cancel();m.run();assert.equal(m.calls.length,0);assert.equal(m.jobs.size,0)});
test('zero steps neither queue nor apply',()=>{const m=make();m.q.push(0,[0,0]);assert.equal(m.jobs.size,0)});
test('explicit flush applies before the next input action',()=>{const m=make();m.q.push(2,[0,0]);m.q.flush();assert.equal(m.calls.length,1);m.run();assert.equal(m.calls.length,1)});
test('5000 deterministic randomized sequences equal PDF.js stepping',()=>{let seed=123456;for(let j=0;j<5000;j++){seed=(seed*1664525+1013904223)>>>0;const base=.1+(seed%249)/10,m=make(base),s=[];for(let i=0;i<20;i++){seed=(seed*1664525+1013904223)>>>0;const t=(seed%9)-4;s.push(t);m.q.push(t,[1,2])}m.run();assert.equal(m.state.scale,expected(base,s))}});
test('same-origin wheel burst reads scroll geometry once per ingress, plus final RAF',()=>{
 let reads=0,job=null;const state={doc:{},scale:1,rotation:0,mode:0,page:null,left:0,top:0,allowed:true};
 const q=createWheelZoomQueue({snapshot:()=>{reads++;return {...state}},apply:()=>{},requestFrame:f=>{job=f;return 1},cancelFrame:()=>{}});
 for(let i=0;i<100;i++)q.push(1,[0,0]);assert.equal(reads,100);job();assert.equal(reads,101);
});
test('single-page replacement at unchanged position invalidates wheel anchor',()=>{
 let state={doc:{},scale:1,rotation:0,mode:3,page:1,left:0,top:0,allowed:true},jobs=[],calls=0;
 const q=createWheelZoomQueue({snapshot:()=>({...state}),apply:()=>calls++,requestFrame:f=>{jobs.push(f);return 1},cancelFrame:()=>{}});
 q.push(1,[0,0]);state.page=2;jobs[0]();assert.equal(calls,0)
});
console.log(`${count} tests passed`);
