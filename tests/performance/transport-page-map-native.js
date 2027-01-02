(()=>{
 const report=window.transportMapQA={done:false,error:null,results:[]};
 // Isolated tiny PDF loaded through the actual production PDF.js worker; the
 // app's active fixture is never mutated. Unique sizes, text, and solid color.
 const widths=[200,330,410],heights=[300,220,290],labels=['COLD-A','COLD-B','COLD-C'],rgb=[[255,0,0],[0,255,0],[0,0,255]];
 function makePdf(){
  const o=['','<< /Type /Catalog /Pages 2 0 R >>','<< /Type /Pages /Count 3 /Kids [3 0 R 5 0 R 7 0 R] >>'];
  for(let i=0;i<3;i++){
   const n=3+i*2,w=widths[i],h=heights[i],color=rgb[i].map(x=>x/255).join(' ');
   const stream=color+' rg 0 0 '+w+' '+h+' re f 0 0 0 rg BT /F1 18 Tf 20 28 Td ('+labels[i]+') Tj ET\n';
   o[n]='<< /Type /Page /Parent 2 0 R /MediaBox [0 0 '+w+' '+h+'] /Resources << /Font << /F1 9 0 R >> >> /Contents '+(n+1)+' 0 R >>';
   o[n+1]='<< /Length '+stream.length+' >>\nstream\n'+stream+'endstream';
  }
  o[9]='<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>';
  let s='%PDF-1.4\n',offsets=['0000000000 65535 f \n'];
  for(let i=1;i<o.length;i++){offsets.push(String(s.length).padStart(10,'0')+' 00000 n \n');s+=i+' 0 obj\n'+o[i]+'\nendobj\n'}
  const xref=s.length;s+='xref\n0 '+o.length+'\n'+offsets.join('')+'trailer\n<< /Size '+o.length+' /Root 1 0 R >>\nstartxref\n'+xref+'\n%%EOF\n';
  return new TextEncoder().encode(s);
 }
 const row=(name,pass,detail={})=>report.results.push({name,pass:!!pass,detail});
 async function inspect(name,page,number,id){
  const viewport=page.getViewport({scale:1}),text=(await page.getTextContent()).items.map(x=>x.str).join(' ');
  const canvas=document.createElement('canvas');canvas.width=viewport.width;canvas.height=viewport.height;
  const ctx=canvas.getContext('2d',{willReadFrequently:true});let color;
  try{await page.render({canvas,canvasContext:ctx,viewport}).promise;color=Array.from(ctx.getImageData(5,5,1,1).data).slice(0,3)}finally{canvas.width=canvas.height=0}
  row(name,page.pageNumber===number&&viewport.width===widths[id]&&viewport.height===heights[id]&&text===labels[id]&&color.every((x,i)=>Math.abs(x-rgb[id][i])<=2),{pageNumber:page.pageNumber,expectedNumber:number,viewport:[viewport.width,viewport.height],expectedViewport:[widths[id],heights[id]],text,expectedText:labels[id],color,expectedColor:rgb[id]});
 }
 (async()=>{
  const app=PDFViewerApplication,active=app.pdfDocument;
  if(!active||active.numPages!==3)throw Error('Dedicated three-page anchor fixture required');
  const{getDocument,GlobalWorkerOptions}=await import(new URL('../build/pdf.mjs',location.href));
  if(!GlobalWorkerOptions.workerSrc)throw Error('Production worker URL not initialized');
  const withDoc=async fn=>{const task=getDocument({data:makePdf(),disableFontFace:true,standardFontDataUrl:new URL('standard_fonts/',location.href).href,cMapUrl:new URL('cmaps/',location.href).href,cMapPacked:true});try{const doc=await task.promise;await fn(doc,doc.pagesMapper)}finally{await task.destroy()}};
  await withDoc(async(doc,m)=>{
   const a=await doc.getPage(1);await inspect('initial physical A',a,1,0);
   // B was never requested. Move loaded A to logical 2, then hydrate logical 1.
   m.movePages(new Set([1]),[1],2);a.pageNumber=2;
   const b=await doc.getPage(1);await inspect('cold destination after move',b,1,1);
   row('moved proxy retained at new slot',await doc.getPage(2)===a&&a!==b);
   await inspect('moved original physical A',a,2,0);
   const c=await doc.getPage(3);await inspect('unaffected cold physical C',c,3,2);
  });
  await withDoc(async(doc,m)=>{
   const a=await doc.getPage(1);m.copyPages(Uint32Array.of(1));m.pastePages(0);a.pageNumber=2;
   const copy=await doc.getPage(1);await inspect('same-physical cold copied slot',copy,1,0);
   row('same-physical distinct logical proxies',copy!==a&&await doc.getPage(2)===a);
   // Exercise actual eager clone too; exactly like a hydrated paste.
   const clone=a.clone(0);row('actual clone owns pasted slot',clone!==a&&await doc.getPage(1)===clone);
   await inspect('clone physical A',clone,1,0);
   const b=await doc.getPage(3);await inspect('cold physical B after paste',b,3,1);
  });
  await withDoc(async(doc,m)=>{
   const a=await doc.getPage(1),b=await doc.getPage(2);
   m.deletePages([1]);b.pageNumber=1;
   const c=await doc.getPage(2);await inspect('cold destination after delete',c,2,2);
   row('deleted page slot distinct',c!==b&&await doc.getPage(1)===b);
   m.cancelDelete(); b.pageNumber=2;a.pageNumber=1;
   // Restore C only if it actually represented C: the old baseline's alias
   // is B itself, and mutating it would manufacture a false undo failure.
   if(c!==b)c.pageNumber=3;
   await inspect('undo restores physical A',await doc.getPage(1),1,0);
   await inspect('undo restores physical B',await doc.getPage(2),2,1);
   await inspect('undo restores physical C',await doc.getPage(3),3,2);
  });
  row('active app document unchanged',app.pdfDocument===active&&active.numPages===3);
 })().catch(e=>report.error=String(e.stack||e)).finally(()=>report.done=true);
 return true;
})()
