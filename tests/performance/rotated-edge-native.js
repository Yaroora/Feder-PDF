(()=>{
 const report=window.rotatedEdgeQA={done:false,error:null,results:[]},app=PDFViewerApplication,v=app.pdfViewer,c=v.container;
 const frame=()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));
 const check=(name,pass,detail)=>{report.results.push({name,pass:!!pass,detail});if(!pass)throw Error(name+' '+JSON.stringify(detail))};
 const margin=p=>{const s=getComputedStyle(p.div);return [parseFloat(s.marginBlockStart),parseFloat(s.marginBlockEnd)]};
 const centerDelta=p=>{const r=p.div.getBoundingClientRect(),q=c.getBoundingClientRect();return r.top+r.height/2-q.top-c.clientTop-c.clientHeight/2};
 (async()=>{
  if(v.pagesCount!==3)throw Error('dedicated anchor fixture required');await v.pagesPromise;document.getElementById('mouse').click();v.scrollMode=0;
  const first=v.getPageView(0),middle=v.getPageView(1),last=v.getPageView(2),scales=[.15,.75,2.5,3.75],middleOrdinary=new Map();
  v.pagesRotation=0;
  for(const scale of scales){v.currentScale=scale;await frame();middleOrdinary.set(scale,margin(middle))}
  for(const rotation of [90,180,270])for(const scale of scales){
   v.pagesRotation=rotation;v.currentScale=scale;await frame();
   const flowHeight=parseFloat(getComputedStyle(c).getPropertyValue('--flow-height'));
   const firstHeight=parseFloat(getComputedStyle(first.div).height),lastHeight=parseFloat(getComputedStyle(last.div).height);
   const expected=[Math.max(1,(flowHeight-firstHeight)/2-9),Math.max(0,(flowHeight-lastHeight)/2-9)];
   const actual=[margin(first)[0],margin(last)[1]],mid=margin(middle),ordinary=middleOrdinary.get(scale);
   check('edge margin geometry rot'+rotation+' scale'+scale,c.classList.contains('rotatedFlow')&&Math.abs(flowHeight-c.clientHeight)<=1&&actual.every((x,i)=>Math.abs(x-expected[i])<=1.1)&&mid.every((x,i)=>Math.abs(x-ordinary[i])<=.1),{expected,actual,mid,ordinary,flowHeight,firstHeight,lastHeight});
   for(const [id,p] of [[1,first],[3,last]]){
    v.currentPageNumber=id;v.scrollPageIntoView({pageNumber:id});await frame();
    const delta=centerDelta(p),r=p.div.getBoundingClientRect(),bounds=[c.scrollWidth-c.clientWidth,c.scrollHeight-c.clientHeight];
    // Centering is required only for the existing small-sheet policy.
    check('edge navigation rot'+rotation+' scale'+scale+' p'+id,Number.isFinite(delta)&&c.scrollLeft>=-1&&c.scrollTop>=-1&&c.scrollLeft<=bounds[0]+1&&c.scrollTop<=bounds[1]+1&&v._getVisiblePages().ids.has(id)&&(r.height>c.clientHeight+18||r.width>c.clientWidth+2||Math.abs(delta)<=2.5),{delta,height:r.height,width:r.width,viewerHeight:c.clientHeight,viewerWidth:c.clientWidth,scroll:[c.scrollLeft,c.scrollTop],bounds});
   }
  }
  check('no runtime errors and unchanged synthetic document',!window.errors?.length&&!federDirty(false),{errors:window.errors});
 })().catch(e=>report.error=String(e)+' '+e.stack).finally(()=>report.done=true);
 return true;
})()
