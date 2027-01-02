const fs=require('fs')
const n=1000,objects=[null,'<< /Type /Catalog /Pages 2 0 R >>',null,'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>'],kids=[]
const add=s=>(objects.push(s),objects.length-1)
for(let p=1;p<=n;p++){
 const token=p===900?' NeedleAlpha NeedleAlpha':p===100||p===999?' NeedleAlpha':'';
 const text=`BT /F1 16 Tf 36 760 Td (Synthetic search page ${p}${token}) Tj ET`;
 const id=add(`<< /Length ${Buffer.byteLength(text)} >>\nstream\n${text}\nendstream`)
 kids.push(add(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents ${id} 0 R >>`))
}
objects[2]=`<< /Type /Pages /Count ${n} /Kids [${kids.map(x=>x+' 0 R').join(' ')}] >>`
const chunks=[Buffer.from('%PDF-1.7\n')],offsets=[0];let size=chunks[0].length;
for(let i=1;i<objects.length;i++){offsets.push(size);const b=Buffer.from(i+' 0 obj\n'+objects[i]+'\nendobj\n','ascii');chunks.push(b);size+=b.length}
chunks.push(Buffer.from(`xref\n0 ${objects.length}\n0000000000 65535 f \n`+offsets.slice(1).map(x=>String(x).padStart(10,'0')+' 00000 n \n').join('')+`trailer\n<< /Size ${objects.length} /Root 1 0 R >>\nstartxref\n${size}\n%%EOF\n`))
fs.writeFileSync('search-1000.pdf',Buffer.concat(chunks))
