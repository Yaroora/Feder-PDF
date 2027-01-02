const fs=require('fs'),zlib=require('zlib');
function densePdf(n){
 const objects=[null,Buffer.from('<< /Type /Catalog /Pages 2 0 R >>'),null,Buffer.from('<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>')];
 const add=s=>(objects.push(Buffer.isBuffer(s)?s:Buffer.from(s,'ascii')),objects.length-1),kids=[];
 for(let p=1;p<=n;p++){
  const iw=768,ih=1024,raw=Buffer.alloc(iw*ih*3);
  for(let y=0;y<ih;y++)for(let x=0;x<iw;x++){const i=(y*iw+x)*3,v=((x>>3)*17+(y>>3)*29+p*17)&255;raw[i]=160+(v%80);raw[i+1]=160+((v*3)%80);raw[i+2]=160+((v*7)%80);}
  const def=zlib.deflateSync(raw),im=add(Buffer.concat([Buffer.from(`<< /Type /XObject /Subtype /Image /Width ${iw} /Height ${ih} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length ${def.length} >>\nstream\n`),def,Buffer.from('\nendstream')]));
  const ops=['q 595 0 0 842 0 0 cm /Im0 Do Q','0 0 0 rg',`BT /F1 16 Tf 32 806 Td (Original synthetic dense page ${p}) Tj ET`];
  for(let i=0;i<1800;i++){const x=20+(i%45)*12,y=30+Math.floor(i/45)*18;ops.push(`${((i%7)/10).toFixed(1)} 0.2 0.4 RG .4 w ${x} ${y} 9 12 re S`);}
  for(let i=0;i<70;i++)ops.push(`BT /F1 7 Tf 30 ${780-i*10} Td (Synthetic dense chart text ${i}: ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789) Tj ET`);
  const stream=ops.join('\n'),content=add(`<< /Length ${Buffer.byteLength(stream)} >>\nstream\n${stream}\nendstream`);
  kids.push(add(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Rotate ${p%7===0?90:0} /Resources << /Font << /F1 3 0 R >> /XObject << /Im0 ${im} 0 R >> >> /Contents ${content} 0 R >>`));
 }
 objects[2]=Buffer.from(`<< /Type /Pages /Count ${n} /Kids [${kids.map(x=>x+' 0 R').join(' ')}] >>`);
 const chunks=[Buffer.from('%PDF-1.7\n')],offsets=[0];let size=chunks[0].length;for(let i=1;i<objects.length;i++){offsets.push(size);const b=Buffer.concat([Buffer.from(i+' 0 obj\n'),objects[i],Buffer.from('\nendobj\n')]);chunks.push(b);size+=b.length;}
 chunks.push(Buffer.from(`xref\n0 ${objects.length}\n0000000000 65535 f \n`+offsets.slice(1).map(x=>String(x).padStart(10,'0')+' 00000 n \n').join('')+`trailer\n<< /Size ${objects.length} /Root 1 0 R >>\nstartxref\n${size}\n%%EOF\n`));return Buffer.concat(chunks);
}
fs.writeFileSync('zoom-dense24.pdf',densePdf(24));
