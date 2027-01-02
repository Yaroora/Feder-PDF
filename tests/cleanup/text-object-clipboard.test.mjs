import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
const src=fs.readFileSync(new URL('../../web/feder.js',import.meta.url),'utf8').replace(/\r\n/g,'\n')
const baseline=process.argv[2]?fs.readFileSync(process.argv[2],'utf8').replace(/\r\n/g,'\n'):null
function take(s,a,b){const i=s.indexOf(a),j=s.indexOf(b,i);assert.ok(i>=0&&j>i);return s.slice(i,j)}
function engine(s){
 const context={structuredClone,ArrayBuffer,Float32Array,Array,Number,Math}
 vm.createContext(context)
 vm.runInContext(take(s,'function validSelectionRect(','async function replaceMany('),context)
 return context.remapData
}
const remap=engine(src),old=baseline?engine(baseline):null
const payload={annotationType:3,rect:[10,20,110,50],value:'H2O',color:[12,34,56],fontSize:14,federWidth:100,federStyle:[[1,0],[2,0x40000000],[3,0]],id:'6R',annotationElementId:'6R'}
const x=(extra={})=>({...payload,...extra})
let n=0
function test(label,fn){fn();console.log('PASS',label);n++}
test('normal rich object preserves exact subscript/color/width, identity stripped and source unchanged',()=>{
 const source=x(),before=JSON.stringify(source),got=remap(source,1,.5,16,24)
 assert.equal(got.value,'H2O');assert.deepEqual(got.federStyle,payload.federStyle);assert.deepEqual(got.color,payload.color)
 assert.equal(got.fontSize,7);assert.equal(got.federWidth,50);assert.equal(got.pageIndex,1)
 assert.deepEqual(got.rect,[21,34,71,49]);assert.equal(got.id,undefined);assert.equal(got.annotationElementId,undefined)
 assert.equal(JSON.stringify(source),before)
 if(old)assert.deepEqual(JSON.parse(JSON.stringify(got)),JSON.parse(JSON.stringify(old(source,1,.5,16,24))))
})
test('legacy absent/null/empty runs and typed RGB remain valid',()=>{
 for(const style of [undefined,null,[]]){
  const got=remap(x({federStyle:style,color:new Uint8ClampedArray([0,255,127]),fontSize:.3}),0,1,0,0)
  assert.deepEqual(got.federStyle,style);assert.deepEqual(Array.from(got.color),[0,255,127]);assert.equal(got.fontSize,.3)
 }
})
test('zero, duplicate, trailing, unusually large safe and nonmonotonic legacy endpoints retained unchanged',()=>{
 const runs=[[0,1],[0,2],[1,0],[1,1],[6,0],[4,8],[10_000_000,1],[Number.MAX_SAFE_INTEGER,0]]
 assert.deepEqual(remap(x({federStyle:runs}),0,1,0,0).federStyle,runs)
})
test('signed and unsigned flag bit patterns retained (including high-bit legacy representations)',()=>{
 const runs=[[1,-2147483648],[2,4294967295],[3,0x60000000]]
 assert.deepEqual(remap(x({federStyle:runs}),0,1,0,0).federStyle,runs)
})
test('malformed style values rejected before any editor creation',()=>{
 for(const style of ['bad',{},[{}],[null],[['bad',1]],[[-1,1]],[[.5,1]],[[Number.MAX_SAFE_INTEGER+1,1]],[[1,'1']],[[1,null]],[[1,1.5]],[[1,1,2]],[[1,Number.MAX_SAFE_INTEGER+1]]]){
  assert.throws(()=>remap(x({federStyle:style}),0,1,0,0),/Keine gültige Auswahl/)
 }
 if(old)assert.deepEqual(old(x({federStyle:[['bad',1]]}),0,1,0,0).federStyle,[['bad',1]])
})
test('non-text/empty values, malformed font or color rejected; valid unusual finite positive font and RGB preserved',()=>{
 for(const options of [{value:null},{value:123},{value:''},{value:' \n\t'},{fontSize:0},{fontSize:undefined},{fontSize:-2},{fontSize:Infinity},{color:'rgb(1,2,3)'},{color:[1,2]},{color:[-1,2,3]},{color:[1,256,3]},{color:[1,'2',3]}]){
  assert.throws(()=>remap(x(options),0,1,0,0),/Keine gültige Auswahl/)
 }
 const got=remap(x({fontSize:128.5,color:[12.5,34.25,56]}),0,.5,0,0)
 assert.equal(got.fontSize,64.25);assert.deepEqual(got.color,[12.5,34.25,56])
})
test('actual released paintRuns silently emits an empty field for accepted nonnumeric endpoint',()=>{
 const nodes=[]
 const make=tag=>({tag,children:[],append(n){this.children.push(n)}})
 const el=make('root');el.replaceChildren=()=>{el.children=[]}
 const context={window:{},document:{createElement:make,createTextNode:s=>{nodes.push(s);return s}}}
 vm.createContext(context);vm.runInContext(take(baseline||src,'window.paintRuns=(el,text,runs)=>{','const editingBox='),context)
 context.window.paintRuns(el,'H2O',[['bad',1]])
 assert.equal(nodes.join(''),'')
 assert.throws(()=>remap(x({federStyle:[['bad',1]]}),0,1,0,0),/Keine gültige Auswahl/)
})
test('non-FreeText remapping unchanged',()=>{
 const shape={annotationType:15,rect:[10,20,110,50],paths:{points:[[10,20,110,50]]},thickness:2}
 const got=remap(shape,0,.5,16,24);assert.deepEqual(Array.from(got.paths.points[0]),[21,34,71,49]);assert.equal(got.thickness,1)
 if(old)assert.deepEqual(JSON.parse(JSON.stringify(got)),JSON.parse(JSON.stringify(old(shape,0,.5,16,24))))
})
console.log('TOTAL',n,'source-level object clipboard validation checks; native actual paste separate.')
