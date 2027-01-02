const fs=require('fs');
const a=[null,'<< /Type /Catalog /Pages 2 0 R >>',null,'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'];
const add=s=>(a.push(s),a.length-1),kids=[];
for(const [i,w,h,rot] of [[1,595,842,0],[2,842,595,90],[3,510,710,270]]){
 const stream=`q 0.95 0.97 0.98 rg 0 0 ${w} ${h} re f Q BT /F1 16 Tf 30 ${h-40} Td (Anchor fixture ${i} intrinsic ${rot}) Tj ET`;
 const content=add(`<< /Length ${Buffer.byteLength(stream)} >>\nstream\n${stream}\nendstream`);
 kids.push(add(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${w} ${h}] /Rotate ${rot} /Resources << /Font << /F1 3 0 R >> >> /Contents ${content} 0 R >>`));
}
a[2]=`<< /Type /Pages /Count 3 /Kids [${kids.map(i=>i+' 0 R').join(' ')}] >>`;
let out='%PDF-1.7\n',offs=[0];for(let i=1;i<a.length;i++){offs.push(Buffer.byteLength(out));out+=`${i} 0 obj\n${a[i]}\nendobj\n`};const n=Buffer.byteLength(out);out+=`xref\n0 ${a.length}\n0000000000 65535 f \n`+offs.slice(1).map(x=>String(x).padStart(10,'0')+' 00000 n \n').join('')+`trailer\n<< /Size ${a.length} /Root 1 0 R >>\nstartxref\n${n}\n%%EOF\n`;fs.writeFileSync('anchor-fixture-3.pdf',out,'ascii');
