const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict')
const src=fs.readFileSync(__dirname+'/zoom-geometry-probe.js','utf8')
let tick=0;const c=vm.createContext({performance:{now:()=>++tick}})
vm.runInContext(`
 class Element{getBoundingClientRect(){return {left:10,width:100}}}
 for(const key of ['clientTop','clientLeft','clientWidth','clientHeight','scrollLeft','scrollTop','scrollWidth','scrollHeight'])Object.defineProperty(Element.prototype,key,{configurable:true,get(){return this['_'+key]??7},set(v){this['_'+key]=v}})
 class HTMLElement extends Element{};
 for(const key of ['offsetTop','offsetLeft','offsetWidth','offsetHeight'])Object.defineProperty(HTMLElement.prototype,key,{configurable:true,get(){return 9}})
 const page=new HTMLElement(),document={elementFromPoint(x,y){return {x,y}}};
 const viewer={refresh(x){return 'refresh'+x},_getVisiblePages(){return [page.offsetTop,page.clientHeight]}},app={pdfViewer:viewer};
 globalThis.window=globalThis;globalThis.PDFViewerApplication=app;globalThis.Element=Element;globalThis.HTMLElement=HTMLElement;globalThis.document=document;
 window.federZoomAnchor=(div,origin,pan)=>{const hit=document.elementFromPoint(...origin),r=div.getBoundingClientRect();if(pan===null)return null;return function(a){const width=div.clientWidth;div.scrollTop=a;return [hit.x,r.left,width,div.scrollTop]}};
 window.zpBegin=()=>true;window.zpFinish=(x,stop)=>({x,stop});window.page=page;window.originalRect=Element.prototype.getBoundingClientRect;window.originalRefresh=viewer.refresh;window.originalWidth=Object.getOwnPropertyDescriptor(Element.prototype,'clientWidth').get;
`,c)
assert.equal(vm.runInContext(src,c),true)
const run=s=>vm.runInContext(s,c)
assert.equal(run('federZoomAnchor(page,[1,2],null)'),null)
assert.equal(run('zpGeometryProbe.snapshot().scopes["anchor.before"]'),undefined)
assert.equal(run('zpBegin()'),true)
assert.equal(run('JSON.stringify(federZoomAnchor(page,[1,2],[])(31))'),'[1,10,7,31]')
assert.equal(run('PDFViewerApplication.pdfViewer.refresh("test")'),'refreshtest')
assert.equal(run('JSON.stringify(PDFViewerApplication.pdfViewer._getVisiblePages())'),'[9,7]')
const result=JSON.parse(run('JSON.stringify(zpFinish("anchor",false))'))
assert.equal(result.x,'anchor');assert.equal(result.stop,false);assert.equal(result.geometryTrace.scopes['anchor.before'].n,1);assert.equal(result.geometryTrace.scopes['anchor.after'].n,1);assert.equal(result.geometryTrace.scopes['anchor.elementFromPoint'].n,1);assert.equal(result.geometryTrace.scopes['anchor.getBoundingClientRect'].maxDepth,1);assert.equal(result.geometryTrace.scopes['anchor.set.scrollTop'].n,1);assert.equal(result.geometryTrace.scopes['visible.get.offsetTop'].n,1);assert.equal(result.geometryTrace.scopes['viewer.refresh'].n,1)
run('federZoomAnchor(page,[3,4],null)')
assert.equal(JSON.parse(run('JSON.stringify(zpFinish("last"))')).geometryTrace.scopes['anchor.before'].n,2)
run('federZoomAnchor(page,[5,6],null)')
assert.equal(run('zpGeometryProbe.snapshot().scopes["anchor.before"].n'),2)
run('zpBegin()');assert.equal(run('zpGeometryProbe.snapshot().scopes["anchor.before"]'),undefined)
run('zpGeometryProbe.restore()')
assert.equal(run('Element.prototype.getBoundingClientRect===originalRect && PDFViewerApplication.pdfViewer.refresh===originalRefresh && Object.getOwnPropertyDescriptor(Element.prototype,"clientWidth").get===originalWidth'),true)
console.log('PASS GEOMETRY PROBE preserves return/this/args, nested scope, snapshot, reset, stop and restore')
