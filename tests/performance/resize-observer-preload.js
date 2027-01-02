// Optional TEST-only diagnostic; records native-provided resize entries, not
// layout reads or DOM writes. Does not preventDefault or alter callback results.
(()=>{
 const Native=window.ResizeObserver;if(typeof Native!=='function')throw Error('Native ResizeObserver unavailable');
 const descriptor=Object.getOwnPropertyDescriptor(window,'ResizeObserver');
 let next=0;
 const state=window.wwResizeTrace={active:false,registered:[],records:[],warnings:[],dropped:0,label:null};
 const add=(list,value,limit)=>{if(list.length===limit){list.shift();return false;}return true;};
 const push=(list,value,limit)=>{if(!add(list,value,limit))state.dropped++;list.push(value);};
 const box=b=>b?.length?[b[0].inlineSize,b[0].blockSize]:null;
 const target=t=>({id:t.id||'',tag:t.tagName||'',className:typeof t.className==='string'?t.className:t.className?.baseVal||''});
 class TracedResizeObserver extends Native {
  constructor(callback){
   const id=++next, name=typeof callback==='function'?callback.name||'(anonymous)':String(typeof callback);
   const stack=String(new Error('ResizeObserver construction').stack||'').split('\n').slice(1,9).join('\n').slice(0,1800);
   push(state.registered,{id,name,stack},128);
   // Keep native argument validation for non-functions. For valid callbacks,
   // use a regular function and Reflect.apply to preserve this/arguments/result.
   super(typeof callback==='function'?function(entries,observer){
    if(state.active){
     try{push(state.records,{id,at:performance.now(),entries:Array.from(entries,e=>({target:target(e.target),content:box(e.contentBoxSize),border:box(e.borderBoxSize),rect:[e.contentRect.width,e.contentRect.height]}))},256)}catch(e){/* trace must not interfere with real observer */}
    }
    return Reflect.apply(callback,this,arguments);
   }:callback);
  }
 }
 Object.defineProperty(window,'ResizeObserver',{...descriptor,value:TracedResizeObserver});
 window.addEventListener('error',e=>{
  if(state.active&&e.message==='ResizeObserver loop completed with undelivered notifications.'){
   push(state.warnings,{at:performance.now(),message:e.message,line:e.lineno??null,recent:state.records.slice(-24)},16);
  }
 },true);
 state.start=label=>{state.label=label;state.records.length=0;state.warnings.length=0;state.dropped=0;state.active=true;return true};
 state.snapshot=(stop=false)=>{if(stop)state.active=false;return {label:state.label,active:state.active,registered:state.registered,records:state.records,warnings:state.warnings,dropped:state.dropped}};
})();
