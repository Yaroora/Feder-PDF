// Deterministic synthetic fixture: blank page and intrinsically rotated page with filled PDF shapes.
const fs=require('node:fs'),path=require('node:path');
const o=[null,'<< /Type /Catalog /Pages 2 0 R >>',null];const add=s=>(o.push(s),o.length-1);
const blank=add('<< /Length 0 >>\nstream\n\nendstream');
const apSquare='0.82 0.91 1 rg 0.12 0.35 0.68 RG 2 w 1 1 198 198 re B';
const apCircle='1 0.90 0.72 rg 0.68 0.37 0.12 RG 2 w 199 100 m 199 154.67 154.67 199 100 199 c 45.33 199 1 154.67 1 100 c 1 45.33 45.33 1 100 1 c 154.67 1 199 45.33 199 100 c B';
const form=s=>add(`<< /Type /XObject /Subtype /Form /BBox [0 0 200 200] /Resources << >> /Length ${Buffer.byteLength(s)} >>\nstream\n${s}\nendstream`);
const s=form(apSquare),c=form(apCircle);
const sq=add(`<< /Type /Annot /Subtype /Square /Rect [120 200 320 400] /C [0.12 0.35 0.68] /IC [0.82 0.91 1] /BS << /W 2 >> /AP << /N ${s} 0 R >> /T (Feder QA Square) /Contents (Imported filled square) /M (D:20270102170000Z) /F 4 >>`);
const ci=add(`<< /Type /Annot /Subtype /Circle /Rect [450 100 650 300] /C [0.68 0.37 0.12] /IC [1 0.90 0.72] /BS << /W 2 >> /AP << /N ${c} 0 R >> /T (Feder QA Circle) /Contents (Imported filled circle) /M (D:20270102170000Z) /F 4 >>`);
const p1=add(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << >> /Contents ${blank} 0 R >>`),p2=add(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Rotate 90 /Resources << >> /Contents ${blank} 0 R /Annots [${sq} 0 R ${ci} 0 R] >>`);
o[2]=`<< /Type /Pages /Count 2 /Kids [${p1} 0 R ${p2} 0 R] >>`;let out='%PDF-1.7\n',offsets=[0];for(let n=1;n<o.length;n++){offsets.push(Buffer.byteLength(out));out+=n+' 0 obj\n'+o[n]+'\nendobj\n'}const x=Buffer.byteLength(out);out+=`xref\n0 ${o.length}\n0000000000 65535 f \n`+offsets.slice(1).map(n=>String(n).padStart(10,'0')+' 00000 n \n').join('')+`trailer\n<< /Size ${o.length} /Root 1 0 R >>\nstartxref\n${x}\n%%EOF\n`;fs.writeFileSync(path.join(__dirname,'text-over-shapes-5111.pdf'),out,'ascii');
