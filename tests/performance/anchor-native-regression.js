(()=>{
 const app=PDFViewerApplication,v=app.pdfViewer,c=v.container;
 const out=window.federAnchorQA={done:false,results:[],failures:[]};
 const pause=(ms=30)=>new Promise(r=>setTimeout(r,ms));
 const frame=()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));
 const clamp=(x,lo,hi)=>Math.min(hi,Math.max(lo,x));
 const xy=()=>[c.scrollLeft,c.scrollTop];
 const bounds=()=>[c.scrollWidth-c.clientWidth,c.scrollHeight-c.clientHeight];
 const finite=()=>[...xy(),...bounds(),v.currentScale].every(Number.isFinite);
 const check=(name,pass,detail)=>{const r={name,pass:!!pass,detail};out.results.push(r);if(!pass)out.failures.push(r)};
 const page=()=>v.getPageView(v.currentPageNumber-1);
 function center(p){const r=p.div.getBoundingClientRect(),q=c.getBoundingClientRect();c.scrollLeft+=r.left+r.width/2-q.left-c.clientLeft-c.clientWidth/2;c.scrollTop+=r.top+r.height/2-q.top-c.clientTop-c.clientHeight/2;v.update()}
 const origin=(dx=0,dy=0)=>{const q=c.getBoundingClientRect();return [q.left+c.clientLeft+c.clientWidth/2+dx,q.top+c.clientTop+c.clientHeight/2+dy]};
 function capture(p,o){const r=p.div.getBoundingClientRect();return p.viewport.convertToPdfPoint(o[0]-r.left-p.div.clientLeft,o[1]-r.top-p.div.clientTop)}
 function delta(p,pdf,o,pan=[0,0]){const r=p.div.getBoundingClientRect(),p2=p.viewport.convertToViewportPoint(...pdf);return [r.left+p.div.clientLeft+p2[0]-o[0]-pan[0],r.top+p.div.clientTop+p2[1]-o[1]-pan[1]]}
 async function setup(id,rot,scale){v.pagesRotation=rot;v.currentScale=scale;v.currentPageNumber=id;const p=v.getPageView(id-1);await frame();center(p);await frame();return p}
 function zoom(scale,o,pan=null){v.updateScale({drawingDelay:500,scaleFactor:scale/v.currentScale,origin:o,pan})}
 const eps=2.5;
 async function run(){
  if(v.pagesCount!==3)throw Error('Requires dedicated synthetic 3-page fixture');
  await v.pagesPromise;document.getElementById('mouse').click();v.scrollMode=0;
  // Every global quarter-turn, each asymmetric sheet including intrinsic 90 and 270.
  for(const id of [1,2,3])for(const rot of [0,90,180,270]){
   const p=await setup(id,rot,2.5),o=origin(31,-23),pdf=capture(p,o);
   const hit=document.elementFromPoint(...o)?.closest('.page');
   check(`fixture-hit p${id} r${rot}`,hit===p.div,{actual:hit?.dataset.pageNumber,origin:o});
   for(const scale of [3.75,2.5]){
    zoom(scale,o);await frame();const d=delta(p,pdf,o);
    check(`anchor p${id} r${rot} @${scale}`,finite()&&Math.abs(v.currentScale-scale)<.001&&Math.hypot(...d)<=eps,{delta:d,actualScale:v.currentScale,viewportRotation:p.viewport.rotation,scroll:xy(),bounds:bounds()});
   }
  }
  // Real same-scale branch at max/near max: compare pan against measured
  // post-anchor actual scroll. Repeated fractional pan must accumulate, not jump.
  for(const rot of [0,90,180,270]){
   const p=await setup(2,rot,2.5),o=origin(4,-7);zoom(24.99,o);center(p);v.panBy(.49,-.49);zoom(25,o);
   const initial=xy(),max=bounds(),step=[.37,-.41],n=11;
   for(let i=0;i<n;i++)v.updateScale({drawingDelay:500,scaleFactor:2,origin:o,pan:step});
   const expected=initial.map((x,i)=>clamp(x-n*step[i],0,max[i])),actual=xy(),d=actual.map((x,i)=>x-expected[i]);
   check(`max-clamp same-scale fractional pan r${rot}`,Math.abs(v.currentScale-25)<.001&&Math.hypot(...d)<=1.5,{initial,actual,expected,delta:d});
   // Lower bound has no oversized page; only clamp/finite behavior is expected.
   zoom(.1,o);v.updateScale({drawingDelay:500,scaleFactor:.001,origin:origin(),pan:[-3.5,-3.5]});await frame();
   check(`min-clamp pan r${rot}`,finite()&&v.currentScale===.1&&xy().every((x,i)=>x>=-1&&x<=bounds()[i]+1),{scroll:xy(),bounds:bounds()});
  }
  // Whitespace must use native fallback in nonrotated vertical mode.
  const p=await setup(2,0,.25),q=c.getBoundingClientRect(),o=[q.left+c.clientLeft+3,q.top+c.clientTop+c.clientHeight/2];
  check('ordinary whitespace no exact anchor',window.federZoomAnchor(p.div,o,null)===null,{hit:document.elementFromPoint(...o)?.closest('.page')?.dataset.pageNumber});
  zoom(.5,o);await frame();check('whitespace zoom remains bounded',finite()&&v.currentScale===.5,{scroll:xy(),bounds:bounds()});
  for(const rot of [0,90,180,270]){
   const p=await setup(2,rot,1.25);v.currentScaleValue='page-fit';await frame();
   check(`preset page-fit r${rot}`,finite()&&v.currentScale>0&&v._getVisiblePages().views.some(x=>x.id===2),{currentPage:v.currentPageNumber,scale:v.currentScale,visible:v._getVisiblePages().views.map(x=>x.id)});
   if(rot){const r=p.div.getBoundingClientRect(),q=c.getBoundingClientRect();const d=r.top+r.height/2-q.top-c.clientTop-c.clientHeight/2;check(`rotated-fit centered r${rot}`,r.height>c.clientHeight+18||Math.abs(d)<=2.5,{deltaY:d,pageHeight:r.height,containerHeight:c.clientHeight})}
  }
  await pause(700);check('no uncaught errors',!window.errors?.length,{errors:window.errors});
 }
 run().catch(e=>{out.failures.push({name:'exception',error:String(e.stack||e)})}).finally(()=>out.done=true);
 return true;
})()
