const fs=require('fs');
const file=__dirname+'/render-async-5113.pdf';
let objects=['<< /Type /Catalog /Pages 2 0 R >>'];
let kids=[]; for(let i=0;i<2;i++)kids.push((3+i*2)+' 0 R');
objects.push('<< /Type /Pages /Count 2 /Kids ['+kids.join(' ')+'] >>');
for(let i=0;i<2;i++) {const p=3+i*2,c=p+1; objects.push('<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents '+c+' 0 R /Resources << >> >>'); const stream='0.9 0.95 0.98 rg 20 20 555 802 re f\n0.1 0.3 0.6 RG 2 w 30 '+(50+i*15)+' m 560 750 l S\n';objects.push('<< /Length '+Buffer.byteLength(stream)+' >>\nstream\n'+stream+'endstream');}
let out='%PDF-1.4\n',offsets=[0];for(let i=0;i<objects.length;i++){offsets.push(Buffer.byteLength(out));out+=(i+1)+' 0 obj\n'+objects[i]+'\nendobj\n'}const xref=Buffer.byteLength(out);out+='xref\n0 '+(objects.length+1)+'\n0000000000 65535 f \n';for(const off of offsets.slice(1))out+=String(off).padStart(10,'0')+' 00000 n \n';out+='trailer\n<< /Root 1 0 R /Size '+(objects.length+1)+' >>\nstartxref\n'+xref+'\n%%EOF\n';fs.writeFileSync(file,out);console.log(file,Buffer.byteLength(out));
