const fs=require('fs');
const o=[null,'<< /Type /Catalog /Pages 2 0 R >>',null,'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'];
const add=s=>(o.push(s),o.length-1),kids=[];
for(let n=1;n<=2;n++){
 const w=n===1?595:842,h=n===1?842:595;
 const stream=`BT /F1 16 Tf 36 ${h-36} Td (${n===1?'UniqueZoomSearchOne':'UniqueZoomSearchTwo'}) Tj ET`;
 const c=add(`<< /Length ${Buffer.byteLength(stream)} >>\nstream\n${stream}\nendstream`);
 const a=add(`<< /Type /Annot /Subtype /FreeText /Rect [70 ${h-145} 250 ${h-115}] /Contents (Imported annotation page ${n}) /T (Feder QA) /Subj (Zoom import test) /M (D:20270102170000Z) /DA (/Helv 11 Tf 0 0.2 0.8 rg) /F 4 /Border [0 0 0] /C [1 1 1] >>`);
 const page=add(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${w} ${h}] /Rotate ${n===1?0:90} /Resources << /Font << /F1 3 0 R /Helv 3 0 R >> >> /Contents ${c} 0 R /Annots [${a} 0 R] >>`);kids.push(page);
}
o[2]=`<< /Type /Pages /Count 2 /Kids [${kids.map(x=>x+' 0 R').join(' ')}] >>`;
let out='%PDF-1.7\n',offsets=[0];for(let i=1;i<o.length;i++){offsets.push(Buffer.byteLength(out));out+=i+' 0 obj\n'+o[i]+'\nendobj\n';}
const at=Buffer.byteLength(out);out+=`xref\n0 ${o.length}\n0000000000 65535 f \n`+offsets.slice(1).map(x=>String(x).padStart(10,'0')+' 00000 n \n').join('')+`trailer\n<< /Size ${o.length} /Root 1 0 R >>\nstartxref\n${at}\n%%EOF\n`;
fs.writeFileSync(require('path').join(__dirname,'zoom-annotation-5112.pdf'),out,'ascii');
