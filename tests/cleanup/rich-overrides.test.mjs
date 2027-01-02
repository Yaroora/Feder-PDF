import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
const src=fs.readFileSync(new URL('../../web/feder.js',import.meta.url),'utf8').replace(/\r\n/g,'\n')
const released=process.argv[2]?fs.readFileSync(process.argv[2],'utf8').replace(/\r\n/g,'\n'):null
function extract(s,a,b){const i=s.indexOf(a),j=s.indexOf(b,i);assert.ok(i>=0&&j>i);return s.slice(i,j)}
const readSource=s=>extract(s,'window.readRuns=el=>{','window.paintRuns=')
const clipSource=s=>extract(s,'function richWrap(node,out,blocks=true){','function copyRichText(e){')
const BASE={fontStyle:'normal',fontWeight:'400',textDecorationLine:'none',verticalAlign:'baseline',color:'rgb(0, 0, 0)'}
const plain=x=>JSON.parse(JSON.stringify(x))
const E=(tag='DIV',style={},children=[])=>{
 const el={tagName:tag,nodeType:1,style:{fontWeight:'',fontStyle:'',textDecorationLine:'',textDecoration:'',verticalAlign:'',color:'',...style},
  childNodes:[],parentElement:null,className:'',getAttribute(k){return this[k]??null},append(...nodes){for(const n of nodes){n.parentElement=this;this.childNodes.push(n)}}}
 el.classList={contains:name=>el.className.split(/\s+/).includes(name)}
 el.append(...children);return el
}
const T=data=>({nodeType:3,data,parentElement:null})
const texts=el=>el.nodeType===3?[el]:el.childNodes.flatMap(texts)
function computed(el){
 const p=el.parentElement?computed(el.parentElement):BASE
 // Model CSS inherited weight/style vs non-inherited decoration and vertical
 // alignment. Native WebView fixture separately checks actual browser CSS.
 const weight=el.tagName==='B'||el.tagName==='STRONG'?'700':el.style.fontWeight==='normal'?'400':el.style.fontWeight==='bold'?'700':el.style.fontWeight||(el.classList.contains('federNormalWeight')?'400':p.fontWeight)
 const italic=el.style.fontStyle||(el.classList.contains('federNormalItalic')?'normal':['I','EM'].includes(el.tagName)?'italic':p.fontStyle)
 let color=el.style.color||el.color||p.color
 if(/^#[0-9a-f]{6}$/i.test(color))color='rgb('+[1,3,5].map(i=>parseInt(color.slice(i,i+2),16)).join(', ')+')'
 return {fontStyle:italic,fontWeight:weight,textDecorationLine:el.style.textDecorationLine||(el.tagName==='U'?'underline':el.tagName==='STRIKE'?'line-through':'none'),
  verticalAlign:el.style.verticalAlign||(el.tagName==='SUP'?'super':el.tagName==='SUB'?'sub':'baseline'),color}
}
function read(s,el){
 let reads=0
 const ctx={window:{},NodeFilter:{SHOW_TEXT:4},document:{createTreeWalker(root){const nodes=texts(root);let i=-1;return {currentNode:null,nextNode(){this.currentNode=nodes[++i];return Boolean(this.currentNode)}}}},
  getComputedStyle(el){reads++;return computed(el)}}
 vm.runInNewContext(readSource(s),ctx);return {runs:plain(ctx.window.readRuns(el)),reads}
}
function clip(s,el,blocks=true){
 const ctx={Node:{TEXT_NODE:3,ELEMENT_NODE:1},document:{createElement:t=>E(t.toUpperCase()),createTextNode:T}}
 vm.runInNewContext(clipSource(s),ctx)
 const out=E()
 if(blocks)ctx.richClone(el,out)
 else {const dst=ctx.richWrap(el,out,false);for(const n of el.childNodes)ctx.richClone(n,dst)}
 return out
}
const fixture=()=>E('DIV',{},[
 E('B',{},[E('I',{},[T('A'),E('SPAN',{fontWeight:'normal',fontStyle:'normal'},[T('B')]),T('C')])]),
 E('U',{},[E('SPAN',{},[T('D')])]),E('STRIKE',{},[T('E')]),
 E('SUP',{},[T('F')]),E('SUB',{},[T('G')]),E('FONT',{},[T('H')]),
 E('DIV',{},[E('B',{},[T('J'),E('SPAN',{fontWeight:'400'},[T('K')]),T('L')]),
 E('I',{},[T('M'),E('SPAN',{fontStyle:'normal'},[T('N')]),T('O')])])
])
const expected=[[1,9],[2,0],[3,9],[4,2],[5,4],[6,0x20000000],[7,0x40000000],[8,0],[9,1],[10,0],[11,1],[12,8],[13,0],[14,8]]
let pass=0;function test(name,f){f();pass++;console.log('PASS',name)}
test('effective nested explicit weight/italic resets preserve untouched outer runs',()=>{
 assert.deepEqual(read(src,fixture()).runs,expected)
 if(released){const old=read(released,fixture()).runs;assert.notDeepEqual(old,expected);assert.deepEqual(old.slice(0,1),[[3,9]]);console.log('Released incorrect first run',JSON.stringify(old[0]),'vs candidate',JSON.stringify(expected.slice(0,3)))}
})
test('underline/strike propagation, nearest nested numeric scripts, color and newline/UTF-16 indexing unchanged',()=>{
 const x=E('DIV',{},[E('U',{},[E('STRIKE',{},[E('SPAN',{},[T('X')])])]),E('SUP',{},[E('SUB',{},[T('Y')])]),E('SPAN',{color:'#cc1122'},[T('😀\nZ')])])
 const flag=16|(0xcc<<21)|(0x11<<13)|(0x22<<5)
 const want=[[1,6],[2,0x40000000],[5,flag]]
 assert.deepEqual(read(src,x).runs,want);if(released)assert.deepEqual(read(released,x).runs,want)
})
test('normal supported formatting retained for direct text and computed inherited CSS',()=>{
 const x=E('DIV',{},[T('a'),E('SPAN',{fontWeight:'600',fontStyle:'italic'},[E('SPAN',{},[T('b')]),T('c')]),T('d')])
 assert.deepEqual(read(src,x).runs,[[1,0],[3,9],[4,0]])
 if(released)assert.deepEqual(read(released,x).runs,[[1,0],[3,9],[4,0]])
})
test('marked clipboard rebuild preserves explicit resets in nested and partial selection',()=>{
 const x=fixture(),normalized=clip(src,x),twice=clip(src,normalized)
 assert.deepEqual(read(src,normalized).runs,expected)
 assert.deepEqual(read(src,twice).runs,expected)
 if(released){assert.notDeepEqual(read(src,clip(released,x)).runs,expected)}
 const span=E('SPAN',{fontWeight:'normal',fontStyle:'normal'},[T('B')]),parent=E('B',{},[E('I',{},[span])])
 // Same ancestry wrapper contract as copyRichText, then sanitize again.
 const built=clip(src,parent,false);assert.deepEqual(read(src,built).runs,[])
 assert.deepEqual(read(src,clip(src,built)).runs,[])
})
test('clipboard reset markup is whitelist-only and unsafe content remains stripped',()=>{
 const bad=E('SPAN',{fontWeight:'normal',fontStyle:'normal',backgroundImage:'url(https://invalid.example)',position:'fixed'},[T('Safe'),E('IMG',{},[T('bad')]),E('SCRIPT',{},[T('bad')]),E('IFRAME',{},[T('bad')])]);bad.onclick='unsafe';bad.className='untrustedClass'
 const root=clip(src,bad)
 assert.equal(texts(root).map(n=>n.data).join(''),'Safe')
 const reset=root.childNodes[0]
 assert.equal(reset.tagName,'SPAN');assert.equal(reset.className,'federNormalWeight federNormalItalic');assert.equal(reset.style.fontWeight,'');assert.equal(reset.style.fontStyle,'')
 assert.equal(reset.style.backgroundImage,undefined);assert.equal(reset.style.position,undefined);assert.equal(reset.onclick,undefined);assert.ok(!reset.className.includes('untrustedClass'))
 const css=fs.readFileSync(new URL('../../web/feder.css',import.meta.url),'utf8');assert.ok(css.includes('.internal .federNormalWeight{font-weight:400}')&&css.includes('.internal .federNormalItalic{font-style:normal}'))
})
test('style cache is per read only; repeated text nodes reuse computed styles without stale values',()=>{
 const span=E('SPAN',{fontWeight:'700'},Array.from({length:1000},()=>T('A'))),x=E('DIV',{},[span])
 const a=read(src,x);assert.deepEqual(a.runs,[[1000,1]]);assert.equal(a.reads,2)
 if(released){const b=read(released,x);assert.deepEqual(b.runs,a.runs);assert.equal(b.reads,3000);console.log('Computed-style API calls',b.reads,'→',a.reads,'for 1000 fragmented nodes (model, not UI timing)')}
 span.style.fontWeight='normal';assert.deepEqual(read(src,x).runs,[])
})
console.log('TOTAL',pass,'source-level rich formatting checks; native DOM/clipboard/save separate.')
