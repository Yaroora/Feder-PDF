def frontend(s):
 # Keep annotation editor state on OS focus loss rather than committing/removing it.
 old = """  focusout(event) {
    if (!this._focusEventsAllowed || !this.isAttachedToDOM) {"""
 new = """  focusout(event) {
    // Leaving the host window is not an editor action. A real in-document
    // focus change (including a click on the PDF) still commits normally.
    if (!event.relatedTarget) return;
    if (!this._focusEventsAllowed || !this.isAttachedToDOM) {"""
 assert s.count(old)==1
 s=s.replace(old,new,1)
 # Returning to an already focused DOM node does not emit another focusin.
 s=s.replace('    lastActiveElement.focus();','    lastActiveElement.focus();\n    lastEditor._focusEventsAllowed = true;',1)
 a=s.index('class FreeTextEditor extends'); b=s.index('class DrawingEditor extends')
 t=s[a:b]
 t=t.replace('this.editorDiv.className = "internal";','this.editorDiv.className = "internal"; this.div.federEditor=this;')
 t=t.replace('this.editorDiv.contentEditable = true;\n    this._isDraggable = false;', 'this.editorDiv.contentEditable = true; window.federFocus?.(this);\n    this._isDraggable = false;')
 t=t.replace('this.isEditing = true;','this.isEditing = true; window.federFocus?.(this);')
 t=t.replace('const savedText = this.#content;', '''const savedText = this.#content;
    const savedStyle=this.federStyle || [];
    const newStyle=this.federStyle=window.readRuns(this.editorDiv);''')
 t=t.replace('this.#extractText().trimEnd()', 'this.editorDiv.innerText.trimEnd()')
 t=t.replace('if (savedText === newText)', 'if (savedText === newText && JSON.stringify(savedStyle)===JSON.stringify(newStyle))')
 t=t.replace('setText(newText);','this.federStyle=newStyle;setText(newText);').replace('setText(savedText);','this.federStyle=savedStyle;setText(savedText);')
 t=t.replace('this.editorDiv.replaceChildren();','''this.editorDiv.replaceChildren();
    if(this.federStyle?.length){window.paintRuns(this.editorDiv,this.#content,this.federStyle);return;}''')
 t=t.replace('    annotation.updateEdited({','    content.classList.add("federWrap");\n    if(this.federStyle?.length)window.paintRuns(content,this.#content,this.federStyle);\n    annotation.updateEdited({')
 t=t.replace('    if (data instanceof FreeTextAnnotationElement) {','    if (data instanceof FreeTextAnnotationElement) {')
 t=t.replace('value: textContent.join("\\n"),','''value: data.data.federStyle && contentsObj?.str ? contentsObj.str : textContent.join("\\n"),federStyle:data.data.federStyle||[],''')
 t=t.replace('editor.#fontSize = data.fontSize;', 'editor.#fontSize = data.fontSize;editor.federStyle=data.federStyle||[];')
 t=t.replace('value: this.#serializeContent()', 'value: this.#serializeContent(),federStyle:this.federStyle||[]')
 t=t.replace('return this.hasEditedComment ||', 'return JSON.stringify(serialized.federStyle)!==JSON.stringify(this._initialData.federStyle||[]) || this.hasEditedComment ||')
 t=t.replace('  editorDivPaste(event) {','''  editorDivPaste(event) {
    if(event.clipboardData){event.preventDefault();document.execCommand("insertText",false,event.clipboardData.getData("text/plain"));return;}''')
 t=t.replace('this.editorDiv.className = "internal";', 'this.editorDiv.className = "internal"; this.editorDiv.spellcheck=true; this.editorDiv.lang=globalThis.FEDER_LOCALE||"de-DE"; this.federApplyWidth();')
 t=t.replace('  #setEditorDimensions() {', """  federApplyWidth() {
    this.div.classList.toggle("federFixedWidth", !!this.federWidth);
    this.div.style.setProperty("--feder-width", this.federWidth ? this.federWidth + "px" : "");
    this.federFitWidth();
  }
  federFitWidth(){
    if(!this.div)return;
    const [w,h]=this.pageDimensions;
    const space=[w*(1-this.x),h*this.y,w*this.x,h*(1-this.y)][this.rotation/90];
    const width=Math.max(12,Math.min(this.rotation%180?h:w,space)-5);
    this.div.style.setProperty("--feder-width-limit", width + "px");
  }
  #federClampAnchor(x,y){
    const [w,h]=this.pageDimensions;
    const a=Math.min(.5,48/w),b=Math.min(.5,48/h),m=Math.min(.25,5/w),n=Math.min(.25,5/h);
    const clamp=(p,lo,hi)=>Math.max(lo,Math.min(p,hi));
    switch(this.rotation){
      case 90:return [clamp(x,m,1-m),clamp(y,b,1-n)];
      case 180:return [clamp(x,a,1-m),clamp(y,n,1-n)];
      case 270:return [clamp(x,m,1-m),clamp(y,n,1-b)];
      default:return [clamp(x,m,1-a),clamp(y,n,1-n)];
    }
  }
  fixAndSetPosition(rotation=this.rotation,layout=true,dimensions=null){
    if(!layout)return super.fixAndSetPosition(rotation,false,dimensions);
    [this.x,this.y]=this.#federClampAnchor(this.x,this.y);
    this.federFitWidth();
    const result=super.fixAndSetPosition(rotation,true,dimensions);
    this.federFitWidth();
    return result;
  }
  drag(tx,ty){
    const [pw,ph]=this.parentDimensions;
    const [x,y]=this.#federClampAnchor(this.x+tx/pw,this.y+ty/ph);
    super.drag((x-this.x)*pw,(y-this.y)*ph);
    this.federFitWidth();
  }
  translationDone(){
    if(this.editorDiv?.isConnected)this.#setEditorDimensions();
    super.translationDone();
  }
  federSetWidth(width) {
    this.federWidth=width;
    this.federApplyWidth();
    this.#setEditorDimensions();
    this._uiManager.rebuild(this);
  }
  #setEditorDimensions() {""")
 # Measure the live draft without asking PDF.js to move its editing node in the DOM.
 t=t.replace('  #setEditorDimensions() {',"""  #federDraftRect(){
    const rect=this.div.getBoundingClientRect();
    const [pw,ph]=this.parentDimensions;
    const same=this.rotation % 180 === this.parentRotation % 180;
    const w=(same?rect.width:rect.height)/pw,h=(same?rect.height:rect.width)/ph;
    const [x,y]=this.fixAndSetPosition(this.rotation,false,[w,h]);
    const padding=FreeTextEditor._internalPadding*this.parentScale;
    return this.getRect(padding,padding,this.rotation,[x,y,w,h]);
  }
  #setEditorDimensions() {""")
 t=t.replace('data.data.federStyle && contentsObj?.str', '(data.data.federStyle || data.data.federWidth || data.data.federWrap) && contentsObj?.str')
 t=t.replace('federStyle:data.data.federStyle||[],', 'federStyle:data.data.federStyle||[],federWidth:data.data.federWidth||0,')
 t=t.replace('editor.federStyle=data.federStyle||[];', 'editor.federStyle=data.federStyle||[];editor.federWidth=data.federWidth||0;')
 # Restore Feder-authored fields from their stored rectangle, not from
 # text extracted from the appearance (which may start on a wrapped lower line).
 t=t.replace('      if (this.annotationElementId) {\n        const {\n          position',"""      if(this.annotationElementId&&this.federNative){
        const [pw,ph]=this.pageDimensions,[px,py]=this.pageTranslation,p=FreeTextEditor._internalPadding;
        const [dx,dy]=[[p,p],[p,-p],[-p,-p],[-p,p]][this.rotation/90];
        this.x=baseX-(px+dx)/pw;
        this.y=baseY+(py-dy)/ph;
        this.fixAndSetPosition();
      }else if (this.annotationElementId) {
        const {
          position""")
 t=t.replace('        position: textPosition,','        position: textPosition,federNative:data.data.federNative||data.data.federWrap,')
 t=t.replace('editor.federWidth=data.federWidth||0;','editor.federWidth=data.federWidth||0;editor.federNative=!!data.federNative;')
 t=t.replace('return content.replaceAll(" ", "\\xa0");','return content;')
 t=t.replace('this.editorDiv.focus();','this.editorDiv.focus({preventScroll:true});')
 t=t.replace('      fontSize: this.#fontSize,\n      value:', '      fontSize: this.#fontSize,\n      federWidth:this.federWidth||0,\n      federWrap:true,\n      value:')
 t=t.replace('return JSON.stringify(serialized.federStyle)', 'return serialized.federWidth !== (this._initialData.federWidth||0) || JSON.stringify(serialized.federStyle)')
 # Whole-box recoloring must remove only per-run color flags, retaining
 # bold/italic/underline/strike. It records one undoable editor command.
 t=t.replace('  #updateColor(color) {', '''  federRecolorAll(color){
    const wasEditing=this.isInEditMode();
    const el=this.editorDiv;
    if(!el)return false;
    let caret=null;
    if(wasEditing){
      const selection=getSelection();
      if(selection?.rangeCount&&selection.isCollapsed&&el.contains(selection.anchorNode)){
        const range=document.createRange();
        range.selectNodeContents(el);range.setEnd(selection.anchorNode,selection.anchorOffset);
        caret=range.toString().length;
      }
      this.commit();
    }
    if(!this.div?.isConnected)return false;
    const oldColor=this.color,oldStyle=(this.federStyle||[]).map(r=>r.slice());
    const plain=[];
    for(const [end,flags] of oldStyle){
      const bits=flags&0x6000000f;
      if(plain.length&&plain.at(-1)[1]===bits)plain.at(-1)[0]=end;
      else plain.push([end,bits]);
    }
    const nextStyle=plain.some(r=>r[1])?plain:[];
    const changed=oldColor!==color||JSON.stringify(oldStyle)!==JSON.stringify(nextStyle);
    const apply=(base,style)=>{
      this.color=base;this.federStyle=style.map(r=>r.slice());
      this.onUpdatedColor();this.#setContent();
      this.#setEditorDimensions();this._uiManager.rebuild(this);
    };
    if(changed)this.addCommands({cmd:()=>apply(color,nextStyle),undo:()=>apply(oldColor,oldStyle),mustExec:true});
    if(wasEditing&&this.div?.isConnected){
      this.enterInEditMode();
      const selection=getSelection(),walker=document.createTreeWalker(el,NodeFilter.SHOW_TEXT);
      let remaining=caret??Infinity,restored=false,last=null;
      while(walker.nextNode()){
        last=walker.currentNode;
        if(remaining<=last.length){selection.collapse(last,remaining);restored=true;break}
        remaining-=last.length;
      }
      if(!restored&&last)selection.collapse(last,last.length);
    }
    return changed;
  }
  #updateColor(color) {''',1)
 return s[:a]+t+s[b:]
def worker(s):
 s=s.replace("this.data.defaultAppearanceData.fontColor = fontColor;", """const base=params.dict.getArray("FederBase");
      this.data.defaultAppearanceData.fontColor = Array.isArray(base)&&base.length===3&&base.every(Number.isFinite)?new Uint8ClampedArray(base):fontColor;""")
 a=s.index('class FreeTextAnnotation extends');b=s.index('class LineAnnotation extends',a)
 t=s[a:b]
 # Preserve a loaded FreeText appearance in its own canvas. Editing-mode
 # page rerenders no longer remove its pixels before the DOM editor is ready.
 t=t.replace('    this.data.hasOwnCanvas = this.data.noRotate;', '    this.data.hasOwnCanvas = !this.data.noHTML || this.data.noRotate;',1)
 t=t.replace('  get hasTextContent() {', '''  mustBeViewedWhenEditing(isEditing, modifiedIds=null) {
    if(this.data.isEditable)this.data.hasOwnCanvas=true;
    return !modifiedIds?.has(this.data.id);
  }
  get hasTextContent() {''',1)
 t=t.replace('    this.data.hasOwnCanvas', '''    try{
      const w=params.dict.get("FederWidth");
      if(Number.isFinite(w)&&w>0&&w<20000)this.data.federWidth=w;
      this.data.federWrap=params.dict.get("FederWrap")===true;
      this.data.federNative=Array.isArray(params.dict.getArray("FederBase"));
      const spans=JSON.parse(params.dict.get("FederStyle")||"null");
      if(Array.isArray(spans)&&spans.every(r=>Array.isArray(r)&&r.length===2&&Number.isSafeInteger(r[0])&&r[0]>=0&&r[0]<10000000&&Number.isInteger(r[1])))this.data.federStyle=spans;
    }catch{}
    this.data.hasOwnCanvas''',1)
 t=t.replace('freetext.set("DA", da);','''freetext.set("DA", da);
    freetext.set("FederBase",Array.from(annotation.color));
    if(annotation.federWidth)freetext.set("FederWidth",annotation.federWidth);else freetext.delete("FederWidth");
    if(annotation.federWrap)freetext.set("FederWrap",true);
    if(annotation.federStyle?.length)freetext.set("FederStyle",JSON.stringify(annotation.federStyle));else freetext.delete("FederStyle");''')
 i=t.index('    buffer.push(`${firstPoint');j=t.index('    const appearance =',i)
 t=t[:i]+'''    if(annotation.federStyle?.length){
      const bold=new Dict(xref);
      for(const [key,val] of Object.entries({Type:"Font",Subtype:"Type1",BaseFont:"Helvetica-Bold",Encoding:"WinAnsiEncoding"}))bold.setIfName(key,val);
      font.set("Bold",bold);
      const bf=await WidgetAnnotation._getFontData(evaluator,task,{fontName:"Bold",fontSize},resources);
      const faces={Helv:helv,Bold:bf};
      for(const name of ["Oblique","BoldOblique"]){
        const f=new Dict(xref);
        for(const [key,val] of Object.entries({Type:"Font",Subtype:"Type1",BaseFont:"Helvetica-"+name,Encoding:"WinAnsiEncoding"}))f.setIfName(key,val);
        font.set(name,f);
        faces[name]=await WidgetAnnotation._getFontData(evaluator,task,{fontName:name,fontSize},resources);
      }
      buffer.push("ET",getPdfColor(color,false));
      let k=0,idx=0;
      const spans=annotation.federStyle;
      for(let row=0;row<encodedLines.length;row++){
        const line=encodedLines[row], y=firstPoint[1]-row*lineHeight;
        let x=firstPoint[0];
        for(let i=0;i<line.length;){
          while(idx<spans.length&&k>=spans[idx][0])idx++;
          const flags=spans[idx]?.[1]||0, n=Math.min(line.length-i,idx<spans.length?spans[idx][0]-k:line.length);
          const str=line.slice(i,i+n), name=flags&8?(flags&1?"BoldOblique":"Oblique"):(flags&1?"Bold":"Helv"),face=faces[name];
          const rgb=flags&16?[(flags>>>21)&255,(flags>>>13)&255,(flags>>>5)&255]:color;
          buffer.push(getPdfColor(rgb,true),getPdfColor(rgb,false));
          let width=0;
          for(const glyph of face.charsToGlyphs(str))width+=glyph.width*newFontSize/1000;
          buffer.push(`BT /${name} ${newFontSize} Tf ${x} ${y} Td (${escapeString(str)}) Tj ET`);
          for(const [mask,delta] of [[2,-.1],[4,.29]]){
            if(flags&mask){const yy=y+newFontSize*delta;buffer.push(`${newFontSize*.055} w ${x} ${yy} m ${x+width} ${yy} l S`)}
          }
          i+=n;k+=n;x+=width;
        }
      }
      buffer.push("Q");
    }else{
'''+t[i:j]+'''    }
'''+t[j:]
 # Seed editable text for external FreeText boxes whose AP consists of outlines.
 # PDF.js will overwrite it when it can extract actual text and its exact origin.
 t=t.replace('    this._hasAppearance = !!this.appearance;', r"""
    const declared=this.data.defaultAppearanceData;
    const source=this._contents.str?.trim()?this._contents.str:(this.data.richText?.str||"");
    const savedSize=declared.fontSize>0?declared.fontSize:10;
    const savedColor=declared.fontColor;
    if(source.trim()){
      this.data.textContent=source.split(/\r\n?|\n/);
      const info=FakeUnicodeFont.getFirstPositionInfo(this.rectangle,this.rotation,savedSize);
      this.data.textPosition=this._transformPoint(info.coords,info.bbox,info.matrix);
    }
    this._hasAppearance = !!this.appearance;""")
 t=t.replace("this.data.defaultAppearanceData.fontSize = fontSize || 10;", """this.data.defaultAppearanceData.fontSize = fontSize || savedSize;
      if(!fontSize&&savedColor&&!base)this.data.defaultAppearanceData.fontColor=savedColor;""")
 t=t.replace('if (this._contents.str) {','if (source) {').replace('this._contents.str.split(', 'source.split(').replace('createAppearance(this._contents.str,', 'createAppearance(source,')
 t=t.replace('    const lines = value.split("\\n");', """    const originalLines = value.split("\\n");
    const limit=Math.max(1,(w-5)*1000/fontSize);
    const lines=annotation.federWrap||annotation.federWidth ? originalLines.flatMap(line=>{
      const rows=[];let row="",used=0;
      for(const word of line.match(/\\S+[ ]*|[ ]+/gu)||[]){
        const enc=helv.encodeString(word);
        const width=helv.charsToGlyphs(enc.join("")).reduce((n,g)=>n+g.width,0);
        if(row && used+width>limit){rows.push(row);row="";used=0;}
        if(width<=limit){row+=word;used+=width;continue;}
        for(const ch of word){
          const cw=helv.charsToGlyphs(helv.encodeString(ch).join("")).reduce((n,g)=>n+g.width,0);
          if(row&&used+cw>limit){rows.push(row);row="";used=0;}
          row+=ch;used+=cw;
        }
      }
      rows.push(row);return rows;
    }):originalLines;""")
 t=t.replace('const newFontSize = fontSize * fscale;', 'const newFontSize = annotation.federWrap||annotation.federWidth ? fontSize : fontSize * fscale;')
 return s[:a]+t+s[b:]
