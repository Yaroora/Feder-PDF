// Two distinguishable synthetic two-page PDFs for same-WebView extraction QA.
const fs=require('node:fs'),path=require('node:path')
for(const prefix of ['OLD','NEW']){
 const o=[null,'<< /Type /Catalog /Pages 2 0 R >>','<< /Type /Pages /Count 2 /Kids [3 0 R 4 0 R] >>',
  '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 5 0 R >> >> /Contents 6 0 R >>',
  '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 5 0 R >> >> /Contents 7 0 R >>',
  '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>']
 for(const suffix of ['ONE','TWO']){const stream='BT /F1 18 Tf 70 760 Td ('+prefix+' '+suffix+') Tj ET';o.push('<< /Length '+Buffer.byteLength(stream)+' >>\nstream\n'+stream+'\nendstream')}
 let out='%PDF-1.7\n',offsets=[0];for(let i=1;i<o.length;i++){offsets.push(Buffer.byteLength(out));out+=i+' 0 obj\n'+o[i]+'\nendobj\n'}
 const x=Buffer.byteLength(out);out+='xref\n0 '+o.length+'\n0000000000 65535 f \n'+offsets.slice(1).map(n=>String(n).padStart(10,'0')+' 00000 n \n').join('')+'trailer\n<< /Size '+o.length+' /Root 1 0 R >>\nstartxref\n'+x+'\n%%EOF\n'
 fs.writeFileSync(path.join(__dirname,'copy-all-'+prefix.toLowerCase()+'-5112.pdf'),out,'ascii')
}
