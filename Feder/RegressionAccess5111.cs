#if TEST
using System.Text.Json;
partial class FederWindow {
    internal TaskCompletionSource<bool>? accessHistoryHold;
    internal int accessHistoryReceived,accessHistorySent;
    internal void TestAccessHistoryFixture(){
        if(current==null||Path.GetFileName(current)!="access-5111.pdf"||
           !string.Equals(Path.GetDirectoryName(Path.GetFullPath(current)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))
            throw new Exception("Fresh synthetic access fixture only");
        Directory.CreateDirectory(Versions);
        File.Copy(current,Path.Combine(Versions,"2027-01-02 18-00-00.pdf"),false);
    }
}
partial class Desk {
    async Task TestAccess5111(){
        var t=active!;int pass=0;
        if(Path.GetFileName(t.FilePath)!="access-5111.pdf"||
           !string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))
            throw new Exception("Fresh synthetic access fixture required");
        async Task Need(string js,string label,int timeout=5000){
            var end=Environment.TickCount64+timeout;
            do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS ACCESS "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);
            throw new Exception("FAIL ACCESS "+label+" "+await t.Run("JSON.stringify({focus:document.activeElement?.outerHTML?.slice(0,250),mode:PDFViewerApplication.pdfViewer.annotationEditorMode,hidden:document.getElementById('tools').hidden,documentFocused:document.hasFocus(),keys:window.aKeyTrace,clicks:window.aPaletteClicks,errors:window.errors})"));
        }
        async Task Key(string key,string code,int vk,bool shift=false,bool repeat=false){
            await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="rawKeyDown",key,code,windowsVirtualKeyCode=vk,modifiers=shift?8:0}));
            if(repeat){
                await Task.Delay(80);
                await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="rawKeyDown",key,code,windowsVirtualKeyCode=vk,modifiers=shift?8:0,autoRepeat=true}));
            }
            await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="keyUp",key,code,windowsVirtualKeyCode=vk,modifiers=shift?8:0}));
            await Task.Delay(70);
        }
        async Task Click(string sel){
            var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=document.querySelector("+JsonSerializer.Serialize(sel)+").getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()"))!;
            foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
            await Task.Delay(100);
        }
        await t.Run("document.getElementById('mouse').click();window.aKeyTrace=[];window.aPaletteClicks=0;window.aRadioClicks=0;window.addEventListener('click',e=>{if(e.target.closest?.('#swatches button'))aRadioClicks++},true);window.addEventListener('keydown',e=>aKeyTrace.push({key:e.key,trusted:e.isTrusted,defaultPrevented:e.defaultPrevented}),true);document.getElementById('palette').addEventListener('click',()=>aPaletteClicks++);document.getElementById('palette').focus()");
        await Key("Enter","Enter",13,repeat:true);
        await Need("!document.getElementById('tools').hidden&&PDFViewerApplication.pdfViewer.annotationEditorMode===15","native Enter opens pen palette");
        await Need("aPaletteClicks===1&&aRadioClicks===0","native Enter repeat and keyup cannot activate toolbar twice or activate new swatch");
        await Need("document.activeElement===document.querySelector('#swatches button.picked')","keyboard open focuses selected color");
        await Need("document.getElementById('palette').getAttribute('aria-expanded')==='true'&&document.getElementById('palette').getAttribute('aria-controls')==='tools'&&document.getElementById('tools').getAttribute('aria-labelledby')==='toolsHeading'","popup accessible control and label");
        await Need("document.querySelectorAll('#swatches [role=radio][aria-label]').length===16&&document.querySelectorAll('#swatches [aria-checked=true][tabindex=\"0\"]').length===1&&document.querySelectorAll('#swatches [tabindex=\"-1\"]').length===15","radio labels and one tab stop");
        await Need("document.activeElement.matches(':focus-visible')&&parseFloat(getComputedStyle(document.activeElement).outlineWidth)>=2","visible keyboard focus treatment");
        await t.Run("window.aIndex=()=>Array.from(document.querySelectorAll('#swatches button')).indexOf(document.activeElement);window.aBefore=aIndex()");
        await Key("ArrowRight","ArrowRight",39);
        await Need("aIndex()===(aBefore+1)%16&&document.activeElement.getAttribute('aria-checked')==='true'","ArrowRight changes color and retains focus");
        await t.Run("aBefore=aIndex()");
        await Key("ArrowDown","ArrowDown",40);
        await Need("aIndex()===(aBefore+8)%16&&document.activeElement.getAttribute('aria-checked')==='true'","ArrowDown moves color row");
        await Key("End","End",35);await Need("aIndex()===15","End selects final color");
        await t.Run("window.aCell=document.activeElement");
        await Key(" ","Space",32);
        await Need("document.activeElement===aCell&&aCell.isConnected&&aCell.getAttribute('aria-checked')==='true'","Space retains live color DOM cell");
        await Key("Tab","Tab",9);await Need("document.activeElement.id==='weight'","one Tab advances from color group to thickness");
        await Key("ArrowUp","ArrowUp",38);await t.Run("window.aWeight=document.getElementById('weight').value");
        await Key("Tab","Tab",9);await Need("document.activeElement.id==='rub'&&document.getElementById('tools').hidden&&document.getElementById('palette').getAttribute('aria-expanded')==='false'","Tab continues to next toolbar control");
        await t.Run("document.getElementById('palette').focus()");await Key("Enter","Enter",13);
        await Need("document.getElementById('weight').value===aWeight","thickness committed and retained");
        await Key("Escape","Escape",27);
        await Need("document.getElementById('tools').hidden&&document.activeElement.id==='palette'&&PDFViewerApplication.pdfViewer.annotationEditorMode===15","Escape closes popup without resetting pen mode");
        await t.Run("window.aBeforeClicks=aPaletteClicks");await Key(" ","Space",32);
        await Need("!document.getElementById('tools').hidden&&document.activeElement===document.querySelector('#swatches button.picked')&&aPaletteClicks===aBeforeClicks+1","native Space opens toolbar exactly once with selected focus");
        await Key("Tab","Tab",9,true);
        await Need("document.getElementById('tools').hidden&&document.activeElement.id==='palette'","Shift+Tab exits toward opener");
        await Click("#palette");await Click("#swatches button:nth-child(6)");
        await Need("!document.getElementById('tools').hidden&&document.querySelector('#swatches button:nth-child(6)').getAttribute('aria-checked')==='true'","native pointer color selection still works");
        await Click("#history");
        await Need("!document.getElementById('tools').hidden&&document.getElementById('history').getAttribute('aria-expanded')==='true'&&document.getElementById('palette').getAttribute('aria-expanded')==='false'","one-click palette to actual native empty history");
        await Need("document.activeElement.id==='tools'&&document.querySelectorAll('#tools .historyRow').length===0","empty history region receives focus");
        await Key("Tab","Tab",9);await Need("document.activeElement.id==='prefs'&&document.getElementById('tools').hidden","empty history Tab continues to settings");
        t.TestAccessHistoryFixture();await t.Run("document.getElementById('history').focus()");await Key("Enter","Enter",13);
        await Need("document.activeElement.classList.contains('historyRow')&&document.activeElement.getAttribute('aria-label')?.includes('2027-01-02')","actual native history row receives focus and accessible date/action");
        await Key("Escape","Escape",27);await Need("document.activeElement.id==='history'&&document.getElementById('tools').hidden","history Escape returns opener");
        var beforeReceived=t.accessHistoryReceived;var beforeSent=t.accessHistorySent;
        var hold=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        t.accessHistoryHold=hold;
        try{
            await Key("Enter","Enter",13);
            for(int i=0;i<100&&t.accessHistoryReceived==beforeReceived;i++)await Task.Delay(40);
            if(t.accessHistoryReceived!=beforeReceived+1)throw new Exception("Delayed native history request did not arrive");
            await Click("#palette");
            await Need("document.getElementById('palette').getAttribute('aria-expanded')==='true'&&document.activeElement===document.querySelector('#swatches button.picked')","palette opened while older native history reply held");
        }finally{t.accessHistoryHold=null;hold.TrySetResult(true);}
        for(int i=0;i<100&&t.accessHistorySent==beforeSent;i++)await Task.Delay(40);
        if(t.accessHistorySent!=beforeSent+1)throw new Exception("Held history reply was not sent");
        await Task.Delay(250);
        await Need("document.getElementById('palette').getAttribute('aria-expanded')==='true'&&document.getElementById('history').getAttribute('aria-expanded')==='false'&&document.activeElement===document.querySelector('#swatches button.picked')","delayed native history reply cannot replace palette or steal focus");
        await Click("#history");
        await Need("document.activeElement.classList.contains('historyRow')&&document.getElementById('history').getAttribute('aria-expanded')==='true'","fresh native history request still works after stale reply");
        await Key("Escape","Escape",27);
        await Need("!federDirty(false)&&window.errors.length===0","no document edits or runtime errors");
        Log("ACCESS TOTAL "+pass+" pass 0 fail");
    }
}
#endif
