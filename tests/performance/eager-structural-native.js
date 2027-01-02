(()=>{
 const report=window.eagerStructuralQA={done:false,error:null,results:[],details:{}};
 const check=(name,pass,detail=null)=>report.results.push({name,pass:!!pass,detail});
 const wait=async(fn,name,ms=20000)=>{const end=performance.now()+ms;do{if(fn())return;await new Promise(r=>setTimeout(r,10))}while(performance.now()<end);throw Error('wait '+name)};
 const gate=()=>{let resolve;const promise=new Promise(r=>resolve=r);return{promise,resolve}};
 const width=i=>320+(i%5)*31,height=i=>420+(i%7)*19,rotation=i=>[0,90,180,270][(i-1)%4],ref=i=>3+(i-1)*2;
 // Exact generated synthetic mixed-size/intrinsic-rotation PDF. No user file.
 function bytes(label){
  const count=600,font=3+count*2,o=['','<< /Type /Catalog /Pages 2 0 R >>',null],kids=[];
  for(let i=1;i<=count;i++){
   const n=ref(i),stream='BT /F1 16 Tf 30 35 Td (EAGER '+label+' PAGE '+i+') Tj ET\n';kids.push(n+' 0 R');
   o[n]='<< /Type /Page /Parent 2 0 R /MediaBox [0 0 '+width(i)+' '+height(i)+'] /Rotate '+rotation(i)+' /Resources << /Font << /F1 '+font+' 0 R >> >> /Contents '+(n+1)+' 0 R >>';
   o[n+1]='<< /Length '+stream.length+' >>\nstream\n'+stream+'endstream';
  }
  o[2]='<< /Type /Pages /Count '+count+' /Kids ['+kids.join(' ')+'] >>';o[font]='<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>';
  let s='%PDF-1.4\n',offsets=['0000000000 65535 f \n'];for(let i=1;i<o.length;i++){offsets.push(String(s.length).padStart(10,'0')+' 00000 n \n');s+=i+' 0 obj\n'+o[i]+'\nendobj\n'}
  const xref=s.length;s+='xref\n0 '+o.length+'\n'+offsets.join('')+'trailer\n<< /Size '+o.length+' /Root 1 0 R >>\nstartxref\n'+xref+'\n%%EOF\n';return new TextEncoder().encode(s)
 }
 (async()=>{
  const app=PDFViewerApplication,active=app.pdfDocument;
  if(!active||active.numPages!==3)throw Error('Dedicated exact anchor fixture required');
  const originalBytes=await active.getData(),auto=localStorage.getItem('federAuto'),delay=localStorage.getItem('saveDelay');
  const setAuto=value=>{if(value===null)localStorage.removeItem('federAuto');else localStorage.setItem('federAuto',value);window.dispatchEvent(new StorageEvent('storage',{key:'federAuto',newValue:value,storageArea:localStorage}))};
  setAuto('off');localStorage.setItem('saveDelay','3600');
  const originalLoad=app.load;
  async function scenario(undo){
   const label=undo?'UNDO':'SHRINK',holds=new Map([[250,gate()]]);if(undo)holds.set(249,gate());
   const reached=new Set(),released=new Set(),requests=[],events=[],ac=new AbortController();let doc=null,rawGet=null;
   app.eventBus.on('pagesedited',e=>{if(e.pagesMapper===doc?.pagesMapper)events.push(e.type)},{signal:ac.signal});
   app.load=function(d){
    if(!doc){doc=d;rawGet=d.getPage.bind(d);
     d.getPage=async n=>{const count=d.pagesMapper.pagesNumber,physical=d.pagesMapper.getPageId(n),row={n,count,physical,invalid:n>count||n<1};requests.push(row);
      try{const pdfPage=await rawGet(n);if(holds.has(n)&&!released.has(n)){reached.add(n);await holds.get(n).promise}return pdfPage}catch(error){row.error=String(error);throw error}
     };
    }
    return originalLoad.call(this,d);
   };
   const release=n=>{if(holds.has(n)){released.add(n);holds.get(n).resolve()}};
   try{
    await app.open({data:bytes(label),filename:'synthetic-eager-'+label+'.pdf'});
    await wait(()=>doc&&app.pdfDocument===doc&&[...holds.keys()].every(n=>reached.has(n)),'real worker initial eager held '+label);
    const v=app.pdfViewer,tm=app.pdfThumbnailViewer,capability=v.pagesPromise;
    check(label+' actual native eager worker barrier held',v.pagesCount===600&&doc.pagesMapper.pagesNumber===600&&!v.pageViewsReady,{reached:[...reached],requested:requests.length,views:v.pagesCount});
    if(app.viewsManager.visibleView!==1)document.getElementById('viewsManagerToggleButton').click();
    await wait(()=>app.viewsManager.visibleView===1&&tm.getThumbnail(599)?.checkbox,'real pages sidebar ready '+label);
    // Invoke the actual sidebar checkbox and delete handlers, never mutate
    // the document mapper or viewer page arrays directly in this test.
    for(let i=0;i<300;i++){const box=tm.getThumbnail(i).checkbox;if(!box.checked)box.click()}
    const del=document.getElementById('viewsManagerStatusActionDelete');
    if(!del||del.disabled)throw Error('Actual delete command not enabled '+label);
    del.click();
    await wait(()=>v.pagesCount===300&&doc.pagesMapper.pagesNumber===300&&events.includes('delete'),'actual early structural deletion '+label);
    check(label+' actual UI removed first300 pages',doc.pagesMapper.getPageId(1)===301&&doc.pagesMapper.getPageId(300)===600&&tm.hasStructuralChanges(),{events:[...events],currentViews:v.pagesCount});
    if(undo){
     // One already-resolved old worker response reaches its awaiting callback
     // while B is current, so undo A restoration cannot merely compare array
     // object equality at the end.
     release(249);await new Promise(r=>setTimeout(r,80));
     const und=document.getElementById('viewsManagerStatusUndoButton');
     if(!und||und.disabled)throw Error('Actual undo command not enabled');
     und.click();await wait(()=>v.pagesCount===600&&doc.pagesMapper.pagesNumber===600&&events.includes('cancelDelete'),'actual undo of early delete');
     check('UNDO actual UI restored saved page array and physical order',doc.pagesMapper.getPageId(249)===249&&!tm.hasStructuralChanges(),{events:[...events],views:v.pagesCount});
    }
    release(250);
    let settled=false;capability.then(()=>settled=true);await wait(()=>settled,'initial geometry capability settled '+label);
    const wrong=[],expectedCount=undo?600:300;
    for(let n=1;n<=expectedCount;n++){
     const physical=undo?n:n+300,p=v.getPageView(n-1),pdf=p?.pdfPage,vp=p?.viewport;
     let ok=!!pdf&&pdf.pageNumber===n&&pdf.ref?.num===ref(physical)&&pdf.rotate===rotation(physical);
     if(ok){const actual=pdf.getViewport({scale:vp.scale,rotation:vp.rotation});ok=Math.abs(vp.width-actual.width)<1e-6&&Math.abs(vp.height-actual.height)<1e-6&&pdf.view[2]===width(physical)&&pdf.view[3]===height(physical)}
     if(!ok)wrong.push({n,physical,loaded:!!pdf,number:pdf?.pageNumber,ref:pdf?.ref?.num});
    }
    const invalid=requests.filter(r=>r.invalid);
    report.details[label]={requests:requests.length,invalid:invalid.length,wrong:wrong.length,firstInvalid:invalid.slice(0,6),firstWrong:wrong.slice(0,6),events:[...events],ready:v.pageViewsReady};
    check(label+' no obsolete invalid page requests',invalid.length===0,report.details[label]);
    check(label+' every current page has exact physical geometry and proxy identity',wrong.length===0&&v.pageViewsReady,report.details[label]);
    if(!undo){
     v.currentPageNumber=150;v.scrollPageIntoView({pageNumber:150});v.update();app.forceRendering();
     await wait(()=>v.getPageView(149).renderingState===3&&v.getPageView(149).div.querySelector('.textLayer span')?.textContent?.includes('EAGER SHRINK PAGE 450'),'retained mid-document page actually rendered');
     check('SHRINK actual retained midpoint page renders correct text',v.getPageView(149).pdfPage.ref.num===ref(450));
    }
   }finally{
    for(const n of holds.keys())release(n);
    if(doc&&rawGet)doc.getPage=rawGet;app.load=originalLoad;ac.abort();
   }
  }
  try{await scenario(false);await scenario(true)}
  finally{
   app.load=originalLoad;await app.open({data:originalBytes.slice(),filename:'anchor-fixture-3.pdf'});await app.pdfViewer.firstPagePromise;
   await wait(()=>app.pdfDocument?.numPages===3&&!federDirty(false),'original synthetic fixture restored clean');
   if(delay===null)localStorage.removeItem('saveDelay');else localStorage.setItem('saveDelay',delay);setAuto(auto);
  }
  check('original synthetic fixture restored and no runtime errors',app.pdfDocument.numPages===3&&!federDirty(false)&&window.errors.length===0,{errorCount:window.errors.length,firstErrors:window.errors.slice(0,5)});
 })().catch(e=>report.error=String(e.stack||e)).finally(()=>report.done=true);
 return true;
})()
