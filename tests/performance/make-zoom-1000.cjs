const fs=require('fs');
function pdf(count){
 const objects=[null,'<< /Type /Catalog /Pages 2 0 R >>',null,'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'];
 const add=s=>(objects.push(s),objects.length-1), kids=[];
 for(let p=1;p<=count;p++){
  const w=p%5===0?842:595,h=p%5===0?595:842,rotation=p%7===0?90:0;
  const ops=['q','0.94 0.96 0.98 rg',`0 0 ${w} ${h} re f`,'Q','0.15 0.2 0.25 rg','BT /F1 12 Tf',`36 ${h-36} Td`,`(Feder synthetic page ${p} of ${count}) Tj`,'ET'];
  for(let r=0;r<65;r++){const y=h-70-r*10;if(y<20)break;ops.push(`BT /F1 7 Tf 36 ${y} Td (Synthetic PDF performance line ${r+1}: ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789) Tj ET`);}
  for(let g=0;g<25;g++)ops.push(`0.75 0.8 0.85 RG 0.3 w ${30+g*15} 20 m ${30+g*15} ${h-55} l S`);
  const stream=ops.join('\n');const content=add(`<< /Length ${Buffer.byteLength(stream)} >>\nstream\n${stream}\nendstream`);
  const anns=[];
  for(let a=0;a<12;a++){const x=45+(a%3)*150,y=45+Math.floor(a/3)*26;anns.push(add(`<< /Type /Annot /Subtype /FreeText /Rect [${x} ${y} ${x+130} ${y+20}] /Contents (Synthetic annotation ${a+1}) /DA (/Helv 9 Tf 0 0.2 0.8 rg) /F 4 /Border [0 0 0] /C [1 1 1] >>`));}
  const id=add(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${w} ${h}] /Rotate ${rotation} /Resources << /Font << /F1 3 0 R /Helv 3 0 R >> >> /Contents ${content} 0 R /Annots [${anns.map(x=>x+' 0 R').join(' ')}] >>`);kids.push(id);
 }
 objects[2]=`<< /Type /Pages /Count ${count} /Kids [${kids.map(x=>x+' 0 R').join(' ')}] >>`;
 const chunks=[Buffer.from('%PDF-1.7\n')],offsets=[0];let size=chunks[0].length;
 for(let i=1;i<objects.length;i++){offsets.push(size);const b=Buffer.from(i+' 0 obj\n'+objects[i]+'\nendobj\n','ascii');chunks.push(b);size+=b.length;}
 chunks.push(Buffer.from(`xref\n0 ${objects.length}\n0000000000 65535 f \n`+offsets.slice(1).map(x=>String(x).padStart(10,'0')+' 00000 n \n').join('')+`trailer\n<< /Size ${objects.length} /Root 1 0 R >>\nstartxref\n${size}\n%%EOF\n`));return Buffer.concat(chunks);
}
for(const n of [1000])fs.writeFileSync('zoom-'+n+'.pdf',pdf(n),'ascii');
