// One fresh synthetic page for the native rich-reset regression.
const fs=require('node:fs'),path=require('node:path');
const o=[null,'<< /Type /Catalog /Pages 2 0 R >>','<< /Type /Pages /Count 1 /Kids [3 0 R] >>','<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << >> /Contents 4 0 R >>','<< /Length 0 >>\nstream\n\nendstream'];
let out='%PDF-1.7\n',offsets=[0];
for(let i=1;i<o.length;i++){offsets.push(Buffer.byteLength(out));out+=i+' 0 obj\n'+o[i]+'\nendobj\n';}
const x=Buffer.byteLength(out);
out+='xref\n0 '+o.length+'\n0000000000 65535 f \n'+offsets.slice(1).map(n=>String(n).padStart(10,'0')+' 00000 n \n').join('')+'trailer\n<< /Size '+o.length+' /Root 1 0 R >>\nstartxref\n'+x+'\n%%EOF\n';
fs.writeFileSync(path.join(__dirname,'rich-override-5112.pdf'),out,'ascii');
