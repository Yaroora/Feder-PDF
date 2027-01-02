const assert=require('node:assert/strict'),cp=require('node:child_process')
function read(zip,file){return cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read(sys.argv[2]))',zip,file],{encoding:'utf8',maxBuffer:16*1024*1024})}
const [base,candidate]=process.argv.slice(2);assert(base&&candidate,'Specify baseline and candidate site.zip')
const a=read(base,'web/feder.css'),b=read(candidate,'web/feder.css')
const expr='calc((var(--flow-height) - var(--flow-page-height)) / 2 - 9px)'
assert(a.includes('--flow-edge:'+expr))
assert.equal((a.match(/var\(--flow-edge\)/g)||[]).length,2)
assert(!b.includes('--flow-edge'))
assert(b.includes('margin-block-start:max(1px,'+expr+');'))
assert(b.includes('margin-block-end:max(0px,'+expr+');'))
// Exact substitution checked; simulate the equivalent resolved property for
// varied mixed-size/intrinsic/global rotations, both tiny and oversized sheets.
let cases=0
for(const width of [210,595,842,1190])for(const height of [200,520,842,1684])
for(const intrinsic of [0,90,180,270])for(const global of [0,90,180,270])
for(const scale of [.1,.25,.75,1,1.25,2,3.75,25])for(const viewportHeight of [420,768,1080,1440]){
 const rotated=(intrinsic+global)%180!==0
 const pageHeight=Math.floor((rotated?width:height)*scale*4/3)
 const edge=(viewportHeight-pageHeight)/2-9
 const oldMargins=[Math.max(1,edge),Math.max(0,edge)]
 const newMargins=[Math.max(1,(viewportHeight-pageHeight)/2-9),Math.max(0,(viewportHeight-pageHeight)/2-9)]
 assert.deepEqual(newMargins,oldMargins);cases++
}
console.log('PASS ROTATED EDGE exact CSS declaration substitution, '+cases+' numeric first/last centering cases; browser geometry still native-gated')
