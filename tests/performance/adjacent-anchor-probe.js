(()=>{
 const app=PDFViewerApplication,v=app.pdfViewer,c=v.container;
 const out=window.adjacentQA={done:false,rows:[],error:null};
 const frame=()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));
 const clamp=(x,l,h)=>Math.max(l,Math.min(h,x));
 const p=id=>v.getPageView(id-1);
 async function run(){
  if(v.pagesCount!==3)throw Error('Requires synthetic 3-sheet fixture');await v.pagesPromise;for(let i=0;i<40;i++){if((!document.getElementById('federLoad')||document.getElementById('federLoad').hidden)&&v.getPageView(0).renderingState===3)break;await new Promise(r=>setTimeout(r,50));}
  document.getElementById('mouse').click();v.scrollMode=0;
  for(const rotation of [90,180,270])for(const split of [.3,.7]){
   v.pagesRotation=rotation;v.currentScale=2.5;v.currentPageNumber=1;await frame();
   const q=c.getBoundingClientRect(),r=p(2).div.getBoundingClientRect();
   c.scrollLeft=Math.max(0,(p(1).div.getBoundingClientRect().width-c.clientWidth)/2);
   c.scrollTop+=r.top-q.top-c.clientTop-c.clientHeight*split;v.update();await frame();
   const current=v.currentPageNumber,target=current===1?2:1,t=p(target),tr=t.div.getBoundingClientRect(),cr=c.getBoundingClientRect();
   const origin=[(Math.max(tr.left+t.div.clientLeft,cr.left+c.clientLeft)+Math.min(tr.right-t.div.clientLeft,cr.left+c.clientLeft+c.clientWidth))/2,(Math.max(tr.top+t.div.clientTop,cr.top+c.clientTop)+Math.min(tr.bottom-t.div.clientTop,cr.top+c.clientTop+c.clientHeight))/2];
   const hit=document.elementFromPoint(...origin)?.closest('.page')?.dataset.pageNumber;
   if(+hit!==target||target===current){out.rows.push({rotation,split,current,target,hit,skip:'unable to obtain adjacent-page hit'});continue}
   const pdf=t.viewport.convertToPdfPoint(origin[0]-tr.left-t.div.clientLeft,origin[1]-tr.top-t.div.clientTop);
   v.updateScale({drawingDelay:500,scaleFactor:1.5,origin});await frame();
   const nr=t.div.getBoundingClientRect(),np=t.viewport.convertToViewportPoint(...pdf),delta=[nr.left+t.div.clientLeft+np[0]-origin[0],nr.top+t.div.clientTop+np[1]-origin[1]];
   const actual=[c.scrollLeft,c.scrollTop],max=[c.scrollWidth-c.clientWidth,c.scrollHeight-c.clientHeight],desired=actual.map((x,i)=>x+delta[i]),globalClamp=desired.map((x,i)=>x-clamp(x,0,max[i]));
   const visible=v._getVisiblePages().views.map(x=>x.id);
   out.rows.push({rotation,split,current,target,hit,scale:v.currentScale,delta,drift:Math.hypot(...delta),globalClamp,actual,desired,bounds:max,visible,currentAfter:v.currentPageNumber});
  }
 }
 run().catch(e=>out.error=String(e.stack||e)).finally(()=>out.done=true);
 return true;
})()
