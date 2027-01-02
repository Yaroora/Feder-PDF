import rich
import os,pathlib,re,stat,tempfile,zipfile
P=pathlib.Path
root=P.cwd().resolve()
patched_vendor=('web/viewer.html','web/viewer.mjs','build/pdf.mjs','build/pdf.worker.mjs')

def asset_path(name):
 # The archive uses portable POSIX paths even on Windows. Reject path aliases,
 # traversal, NTFS streams, symlinks and case-collisions before copying.
 parts=name.split('/')
 if len(parts)<2 or parts[0] not in ('web','build') or any(p in ('','.','..') or ':' in p or '\\' in p for p in parts):
  raise ValueError('Invalid site asset path: '+name)
 path=P(*parts)
 if any(p.is_symlink() for p in (path,*path.parents)) or not path.resolve().is_relative_to(root):
  raise ValueError('Site asset escapes source tree: '+name)
 return path

def custom_assets():
 assets={}
 for line in P('site-assets.txt').read_text(encoding='utf-8').splitlines():
  if not line.strip() or line.lstrip().startswith('#'):continue
  mode,name=line.split(None,1)
  if mode not in ('text','binary') or name in assets:raise ValueError('Invalid custom site asset: '+line)
  path=asset_path(name)
  if path.suffix.lower() in ('.pdf','.map'):raise ValueError('Excluded custom site asset: '+name)
  if not path.is_file():raise FileNotFoundError(name)
  assets[name]=mode
 return assets

def canonical_text(data):
 # Git checkout may use CRLF on Windows; the packed text format is always LF.
 data.decode('utf-8')
 return data.replace(b'\r\n',b'\n')

custom=custom_assets()
vendor={}
seen={name.casefold() for name in custom}
if len(seen)!=len(custom):raise ValueError('Case-colliding custom site assets')
with zipfile.ZipFile('pdf.zip') as z:
 # Only archive members and explicitly listed custom assets may be shipped.
 # Recreate stale vendor files, but avoid extracting excluded .map/.pdf data
 # and the four files rebuilt from the original archive below.
 for entry in z.infolist():
  name=entry.filename
  if entry.is_dir() or name.split('/')[0] not in ('web','build'):continue
  path=asset_path(name)
  if name.casefold() in seen:raise ValueError('Duplicate or conflicting site asset: '+name)
  seen.add(name.casefold())
  if stat.S_ISLNK(entry.external_attr>>16):raise ValueError('Symlink in vendor archive: '+name)
  if path.suffix.lower() in ('.map','.pdf'):continue
  vendor[name]=path
  if name in patched_vendor:continue
  data=z.read(entry)
  if not path.is_file() or path.read_bytes()!=data:
   path.parent.mkdir(parents=True,exist_ok=True)
   path.write_bytes(data)
 for file in patched_vendor:
  if file not in vendor:raise ValueError('Missing vendor patch input: '+file)
  asset_path(file).parent.mkdir(parents=True,exist_ok=True)
  s=z.read(file).decode()
  if file.endswith('html'):
   s=s.replace('</head>','<script src="pdf-lib.js"></script><link rel="stylesheet" href="feder.css"><link rel="stylesheet" href="studio.css"><script type="module" src="feder.js"></script></head>').replace('connect-src *', "connect-src 'self'").replace('<title>PDF.js viewer','<title>Start')
  elif file.startswith('web'):
   s=s.replace('AppOptions.get("enableComment")','false')
   # A tool change replaces the background render but retains both DOM annotation layers.
   # Keep those layers visible during the replacement, not just their detached geometry.
   start=s.index('  reset({\n    keepAnnotationLayer')
   end=s.index('  updateVisibleArea(',start)
   piece=s[start:end].replace('    preserveDetailViewState = false','    preserveDetailViewState = false,\n    keepFederAnnotationVisibility = false',1)
   for name in ('annotationLayerNode','annotationEditorLayerNode'):
    piece=piece.replace(f'    if ({name}) {{', f'    if ({name} && !keepFederAnnotationVisibility) {{',1)
   assert 'keepCanvasWrapper: true\n' in piece
   piece=piece.replace('      keepCanvasWrapper: true\n','      keepCanvasWrapper: true,\n      keepFederAnnotationVisibility: true\n',1)
   s=s[:start]+piece+s[end:]
   s=s[:s.index("    let altTextManager;")]+"    const altTextManager=null;\n"+s[s.index("    if (appConfig.editorUndoBar)"):]
   for option in ["enableNewAltTextWhenAddingImage","enableAltText","enableGuessAltText"]:
    s=s.replace('AppOptions.get("'+option+'")','false')
   s=s.replace("this.pagesOverview = pagesOverview;", "this.federPages = window.federPrintPages; this.pagesOverview = this.federPages ? this.federPages.map(n=>pagesOverview[n-1]) : pagesOverview;")
   s=s.replace("renderPage(this, this.pdfDocument, index + 1,", "renderPage(this, this.pdfDocument, this.federPages?.[index] ?? index + 1,")
   # Use the same CSS heights as PDF.js, including rotated and mixed-size sheets.
   s=s.replace('setLayerDimensions(div, viewport, true, false);','setLayerDimensions(div, viewport, true, false); div.style.setProperty("--flow-page-height",div.style.height);')
   s=s.replace('scrollIntoView(div, pageSpot);','scrollIntoView(div, pageSpot); if (!pageSpot) window.federCenterPage?.(div);')
   s=s.replace('this.viewer.style.setProperty("--scale-factor", newScale', 'const federZoomPage = noScroll ? null : window.federZoomAnchor?.(this._pages[this._currentPageNumber - 1]?.div,origin,pan); this.viewer.style.setProperty("--scale-factor", newScale')
   s=s.replace('this.panBy(dx, dy);\n      }\n    }\n    this.eventBus.dispatch("scalechanging"', 'this.panBy(dx, dy);\n      }\n      federZoomPage?.();\n    }\n    this.eventBus.dispatch("scalechanging"')
   for key in ['enableSignatureEditor','enableHighlightFloatingButton','enableMerge','enableSplitMerge','enableHWA']:
    s=s.replace('["'+key+'", {\n  value: false','["'+key+'", {\n  value: true')
   s=s.replace('  requestPresentationMode() {','  requestPresentationMode() { return;')
   s=s.replace('lang: navigator.language || "en-US"','lang: globalThis.FEDER_LOCALE || "de-DE"').replace('["enableScripting", {\n  value: true','["enableScripting", {\n  value: false')
   s=s.replace('if (this._hasChanges() && this._annotationStorageModified) {','if (false) {').replace('const file = evt.fileInput.files[0];','''const file = evt.fileInput.files[0];
    if(evt.fileInput instanceof HTMLInputElement)evt.fileInput.value="";
    window.federFile(file);return;''')
   s=s.replace('    this._openFileInput?.click();','    document.getElementById("open").click();')
   s=s.replace('  async downloadOrSave() {','  async downloadOrSave() {\n    if(window.federSave)return window.federSave();')
   s=s.replace('await this.download();\n      }\n    } finally','alert("Änderungen konnten nicht gespeichert werden. " + reason);\n      }\n    } finally')
   s=s.replace('  async downloadOrSave() {','  async downloadOrSave() {\n    window.federSaving?.();')
   s=s.replace('hasChangesIndicator = this._hasChanges()', 'hasChangesIndicator = (window.federDirty?.(false) ?? this._hasChanges())')
  elif file.endswith('worker.mjs'):
   s=rich.worker(s)
  else:
   s=rich.frontend(s)
   old="""        editable.hide();
        if (this.#uiManager.isDeletedAnnotationElement(editable.data.id) || annotationElementIds.has(editable.data.id)) {
          continue;
        }
        const editor = await this.deserialize(editable);
        if (!editor) {
          continue;
        }
        this.addOrRebuild(editor);
        editor.enableEditing();"""
   new="""        if (this.#uiManager.isDeletedAnnotationElement(editable.data.id)) {
          editable.hide();
          continue;
        }
        if(annotationElementIds.has(editable.data.id)){
          const existing=this.getEditorByUID(editable.data.id);
          if(existing?.div?.isConnected&&!existing.div.classList.contains("hidden")){
            this.div.hidden=false;editable.hide();
          }else if(editable.annotationEditorType===AnnotationEditorType.FREETEXT){
            editable.show();
          }
          continue;
        }
        const editor = await this.deserialize(editable);
        if(generation!==this.#federEnableGeneration||!this.div?.isConnected)return;
        if(!editor)continue;
        this.addOrRebuild(editor);
        editor.enableEditing();
        if(editor.div?.isConnected){
          this.div.hidden=false;
          editable.hide();
        }"""
   assert old in s
   s=s.replace(old,new,1)
   # Reject a stale asynchronous promotion after disabling or destroying a page.
   i=s.index('class AnnotationEditorLayer {')
   layer=s[i:]
   layer=layer.replace('  #isEnabling = false;', '  #isEnabling = false;\n  #federEnableGeneration=0;',1)
   layer=layer.replace('  async enable() {\n    this.#isEnabling = true;', '  async enable() {\n    const generation=++this.#federEnableGeneration;\n    this.#isEnabling = true;',1)
   layer=layer.replace('  disable() {\n    this.#isDisabling = true;', '  disable() {\n    this.#federEnableGeneration++;this.#isEnabling=false;\n    this.#isDisabling = true;',1)
   layer=layer.replace('  destroy() {','  destroy() {\n    this.#federEnableGeneration++;this.#isEnabling=false;',1)
   s=s[:i]+layer
   # Selection and reattachment may focus an annotation, but should never navigate to it.
   for expr in ["lastActiveElement.focus();","activeElement.focus();","this.#focusedElement?.focus();","this.div.focus();"]:
    s=s.replace(expr,expr.replace(".focus();",".focus({preventScroll:true});"))
   s=s.replace('  #createNewEditor(params) {','  federTextReady(){return this.#currentEditorType===FreeTextEditor && !this.#isEnabling && !this.#isDisabling;}  #createNewEditor(params) {')
   a=s.index('class FreeTextEditor extends');b=s.index('  #hasElementChanged(',a)
   t=s[a:b].replace('    const color = AnnotationEditor._colorManager.convert(this.isAttachedToDOM', '    const draft=this.isInEditMode() && this.editorDiv?.isConnected; const color = AnnotationEditor._colorManager.convert(this.isAttachedToDOM').replace('value: this.#serializeContent(),federStyle:this.federStyle||[]','value: draft?this.editorDiv.innerText.trimEnd().replaceAll(String.fromCharCode(160)," "):this.#serializeContent(),federStyle:draft?window.readRuns(this.editorDiv):this.federStyle||[]')
   t=t.replace('      color,\n      fontSize: this.#fontSize,','      rect: draft ? this.#federDraftRect() : this.getPDFRect(),\n      color,\n      fontSize: this.#fontSize,')
   s=s[:a]+t+s[b:]
   s=s.replace('  fixAndSetPosition(rotation = this.rotation) {','  fixAndSetPosition(rotation = this.rotation, layout = true, dimensions = null) {',1)
   s=s.replace('    width *= pageWidth;\n    height *= pageHeight;','    if(dimensions)[width,height]=dimensions;\n    width *= pageWidth;\n    height *= pageHeight;',1)
   s=s.replace('    this.x = x = (x - tx) / pageWidth;','    if(!layout)return [(x-tx)/pageWidth,(y-ty)/pageHeight];\n    this.x = x = (x - tx) / pageWidth;',1)
   s=s.replace('  getRect(tx, ty, rotation = this.rotation) {','  getRect(tx, ty, rotation = this.rotation, geometry = null) {',1)
   s=s.replace('    const x = this.x * pageWidth;\n    const y = this.y * pageHeight;\n    const width = this.width * pageWidth;\n    const height = this.height * pageHeight;', '    const [gx,gy,gw,gh]=geometry||[this.x,this.y,this.width,this.height];\n    const x = gx * pageWidth, y = gy * pageHeight, width = gw * pageWidth, height = gh * pageHeight;',1)
   s=s.replace('  moveEditorInDOM(editor) {','  moveEditorInDOM(editor) {\n    if(editor.editorType==="freetext"&&editor.isInEditMode())return;',1)

   s=s.replace('  getInitialTranslation() {','  getInitialTranslation() { if(this.federBatch)return [0,0];').replace('editor.onceAdded(!this.#isEnabling);','editor.onceAdded(!this.#isEnabling && !editor.federBatch);')
   # Copying a highlight requires its quads or original centerline, not its appearance bitmap.
   a=s.index('class HighlightEditor extends');b=s.index('class InkEditor extends',a)
   t=s[a:b].replace('if (this.isEmpty() || isForCopying)', 'if (this.isEmpty())',1).replace('if (this.annotationElementId && !this.#hasElementChanged(serialized))','if (isForCopying) return serialized; if (this.annotationElementId && !this.#hasElementChanged(serialized))',1)
   s=s[:a]+t+s[b:]
   s=s.replace('  addUndoableEditor(editor) {','  addUndoableEditor(editor) { if(editor.federBatch)return;')
   s=s.replace('  #addEditorToLayer(editor) {','''  federReplace(before,after){
      const swap=(a,b)=>{
        this.unselectAll();
        const applied=[],removed=[];
        try {
          for(const ed of b){this.#addEditorToLayer(ed);applied.push(ed);}
          for(const ed of a){ed.remove();removed.push(ed);}
        } catch (error) {
          for(const ed of applied)ed.remove();
          for(const ed of removed)this.#addEditorToLayer(ed);
          throw error;
        }
      };
      this.addCommands({cmd:()=>swap(before,after),undo:()=>swap(after,before),mustExec:true});
    }
    federDefaults(type,value){for(const editor of this.#editorTypes)editor.updateDefaultParams(type,value);}
    #addEditorToLayer(editor) {''')

   s=s.replace('this.color = params.color || FreeTextEditor._defaultColor', 'this.color = params.color || window.federTextColor?.() || FreeTextEditor._defaultColor')
   s=s.replace('this.container.classList.add(this.containerClassName);','this.container.classList.add(this.containerClassName);this.container.dataset.federMode=this.annotationEditorType;')
   s=s.replace('this._editToolbar.addButton("delete");','')
   s=s.replace('  serializeDraw(isForCopying) {','''  federPaths(paths){
      const [px,py]=this.pageTranslation,[pw,ph]=this.pageDimensions;
      const model=this.constructor.deserializeDraw(px,py,pw,ph,this.constructor._INNER_MARGIN,
        {paths,rotation:this._drawRotation,thickness:this._drawingOptions["stroke-width"]},this._uiManager);
      this._drawOutlines=model;
      this.federReshaped=true;
      if(this.parent){this.onScaleChanging();this.rotate();}
    }
    serializeDraw(isForCopying) {''')
   s=s.replace('return this.hasEditedComment || this._hasBeenMoved || this._hasBeenResized || serialized.color','return this.federReshaped || this.hasEditedComment || this._hasBeenMoved || this._hasBeenResized || serialized.color')
   a=s.index('class InkDrawOutline extends');b=s.index('class InkEditor extends',a)
   t=s[a:b]
   for axis,dimension in [('X','width'),('Y','height')]:
    rhs=f'(new{dimension.title()} - 2 * margin{axis}) / ({dimension} - 2 * margin{axis})'
    t=t.replace(rhs,f'Math.abs({dimension}-2*margin{axis})<1e-6 ? 1 : '+rhs)
   s=s[:a]+t+s[b:]
   s=s.replace('return AnnotationElement._hasPopupData(this.data) || this.enableComment && !!this.commentText;', 'return false;')
   s=s.replace('this.enableComment = parameters.enableComment;', 'this.enableComment = false;')
   s=s.replace('this._editToolbar.addButton("comment", this.addCommentButton());','')
   s=s.replace('this.container.classList.add("freeTextAnnotation");','this.container.classList.add("freeTextAnnotation");this.container.dataset.annotationId=this.data.id;')
   s=s.replace('await this._editToolbar.addButton(name, tool);','const currentToolbar=this._editToolbar; await currentToolbar.addButton(name, tool); if(this._editToolbar!==currentToolbar)return null;')
   s=s.replace('this.#mustBeCommitted = false;\n      this.commit();','this.#mustBeCommitted = false;\n      this.commit();\n      if (this.editorType === "ink") return;')
   s=s.replace('this.#setModified();','if (!value?.annotationElementId) globalThis.federModified?.(); this.#setModified();')
   for cmd in ['this.#commandManager.add(params);','this.#commandManager.undo();','this.#commandManager.redo();']:
    s=s.replace(cmd,'globalThis.federModified?.(); '+cmd)
   s=s.replace('const draw = DrawingEditor.#currentDraw;\n      const drawId', '''if (this._type === "ink" && event) {
        parent.endDrawingSession(false);
        return;
      }
      const draw = DrawingEditor.#currentDraw;
      const drawId''')
   s=s.replace('  #addEditorToLayer(editor) {','''  federCan(redo) { return redo ? this.#commandManager.hasSomethingToRedo() : this.#commandManager.hasSomethingToUndo(); }
  federErase(editor) {
    this.addCommands({cmd:()=>editor.remove(),undo:()=>this.#addEditorToLayer(editor),mustExec:true});
  }
  #addEditorToLayer(editor) {''')
  P(file).write_text('// Feder PDF modifications\n'+s if file.endswith('mjs') else s,encoding='utf8',newline='\n')
import patch510
patch510.apply()
import patch5102
patch5102.apply()
import patch5103
patch5103.apply()
import patch5104
patch5104.apply()
import patch5105
patch5105.apply()
import patch5110
patch5110.apply()
import patch5111text
patch5111text.apply()
import patch5111_render
patch5111_render.apply()
import patch5111nudge
patch5111nudge.apply()
import patch5112performance
patch5112performance.apply()
import patch5113bounty
patch5113bounty.apply()
import patch5111focusintent
patch5111focusintent.apply()
import patch5111signaturestorage
patch5111signaturestorage.apply()
import patch5112rendertail
patch5112rendertail.apply()
import patchZoomLazyViewport
patchZoomLazyViewport.apply()
import patch5112printcancel
patch5112printcancel.apply()
import patch5112rasterowner
patch5112rasterowner.apply()
import patch5112copyall
patch5112copyall.apply()
import patchScroll2Lifecycle
patchScroll2Lifecycle.apply()
import patch5112historylock
patch5112historylock.apply()
import patch5112docowner
patch5112docowner.apply()
import patch5112saveserialize
patch5112saveserialize.apply()
import patch5112unicodenfd
patch5112unicodenfd.apply()
import patch5112inkunchanged
patch5112inkunchanged.apply()
import patch5112layoutnoop
patch5112layoutnoop.apply()
import patch5112imageidentity
patch5112imageidentity.apply()
import patchSidebarResizeObserver
patchSidebarResizeObserver.apply()
import patch5112historyowner
patch5112historyowner.apply()
import patchTransportPageMap
patchTransportPageMap.apply()
import patchSearch3Priority
patchSearch3Priority.apply()
import patch5112mixedstamp
patch5112mixedstamp.apply()
import patch5112failedattach
patch5112failedattach.apply()
import patch5112pendingimage
patch5112pendingimage.apply()
import patch5112stampbitmap
patch5112stampbitmap.apply()
import patch5112stampdimensions
patch5112stampdimensions.apply()
import patch5112stampdecodeowner
patch5112stampdecodeowner.apply()
import patch5112printowner
patch5112printowner.apply()
import patchViewOwner
patchViewOwner.apply()
import patch5112passwordowner
patch5112passwordowner.apply()
import patch5112imageshared
patch5112imageshared.apply()
import patch5112modalpdfjsclipboard
patch5112modalpdfjsclipboard.apply()
import patch5112opengeneration
patch5112opengeneration.apply()
import patch5112imagesvgsettle
patch5112imagesvgsettle.apply()
import patchEagerStructural
patchEagerStructural.apply()
import patchColdPageClone
patchColdPageClone.apply()
import patch5112historynoop
patch5112historynoop.apply()
import patch5112croporigin
patch5112croporigin.apply()
# Deterministic entry order, timestamps and permissions; never overwrite the
# last valid bundle with a partial ZIP if compression or validation fails.
notices={'LICENSE':'LICENSE-PDFJS.txt','LICENSE-Feder-MIT.txt':'LICENSE',
         'WebView2-LICENSE.txt':'WebView2-LICENSE.txt','WebView2-NOTICE.txt':'WebView2-NOTICE.txt'}
with tempfile.NamedTemporaryFile(dir=root,prefix='.site-',suffix='.tmp',delete=False) as f:
 staged=P(f.name)
try:
 with zipfile.ZipFile(staged,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
  for name in sorted(set(vendor)|set(custom)|set(notices)):
   data=P(notices[name] if name in notices else name).read_bytes()
   if name in notices or custom.get(name)=='text':data=canonical_text(data)
   info=zipfile.ZipInfo(name,(1980,1,1,0,0,0))
   info.create_system=3
   info.external_attr=(stat.S_IFREG|0o644)<<16
   z.writestr(info,data,compress_type=zipfile.ZIP_DEFLATED,compresslevel=6)
 if os.name!='nt':staged.chmod(0o644)
 os.replace(staged,root/'site.zip')
finally:
 if staged.exists():staged.unlink()

