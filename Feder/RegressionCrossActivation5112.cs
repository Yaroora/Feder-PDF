#if TEST
using System.Text.Json;
partial class Desk {
    async Task TestCrossActivation5112(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
        var t=active!;await Ready(t,false);int pass=0;
        async Task Need(string js,string label,bool score=true){long end=Environment.TickCount64+10000;do{if(await t.Run("Boolean("+js+")")=="true"){if(score){Log("PASS CROSS ACTIVATION "+label);pass++;}return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL CROSS ACTIVATION "+label+" "+await t.Run("JSON.stringify({state:window.qaCrossState?.(),trace:window.qaCrossTrace,settings:document.querySelector('#settings')?.open,modal:!!document.querySelector('#federModal[open]'),errors:window.errors})"));}
        async Task Key(string type,string key,string code,int vk,bool repeat=false){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,autoRepeat=repeat}));}
        async Task Press(string key,string code,int vk){await Key("rawKeyDown",key,code,vk);await Key("keyUp",key,code,vk);}
        string id=NewUpdateId();using var token=new CancellationTokenSource();updateCancel=token;updateBusy=true;
        try{
            await t.Run("""
              window.qaCrossClicks=0;window.qaCrossTrace=[];
              window.qaCrossEl=e=>e&&({tag:e.tagName,id:e.id,connected:e.isConnected,disabled:e.disabled,visible:!!e.getClientRects?.().length,hidden:!!e.closest?.('[hidden],[inert]'),inDialog:!!e.closest?.('dialog')});
              window.qaCrossState=()=>({focus:qaCrossEl(document.activeElement),open:qaCrossEl(document.getElementById('open')),hasFocus:document.hasFocus(),panel:document.querySelector('#federUpdatePanel')?.dataset.kind,shellHidden:document.getElementById('federUpdateCentre').hidden,panelHidden:document.getElementById('federUpdatePanel').hidden});
              window.qaCrossMark=(name,target=null,related=null)=>{qaCrossTrace.push([name,qaCrossEl(target),qaCrossEl(related),qaCrossState()]);if(qaCrossTrace.length>65)qaCrossTrace.shift()};
              for(const name of ['focusin','focusout','focus','blur'])window.addEventListener(name,e=>qaCrossMark(name,e.target,e.relatedTarget),true);
              document.getElementById('federUpdateCentre').addEventListener('click',()=>qaCrossClicks++);
              document.getElementById('open').focus();
              """);
            // Start-Process Hidden on hosted CI may leave the WebView
            // without real keyboard focus despite a DOM activeElement.
            // Activate its native control and use a trusted neutral click
            // (logo, not Open) before the actual viewer-focus assertion.
            Activate();t.Wake(false);
            var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=document.querySelector('#fed strong').getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]})()"))!;
            foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
            if(await t.Run("document.hasFocus()")!="true")await Press("Shift","ShiftLeft",16);
            await t.Run("document.getElementById('open').focus({preventScroll:true});qaCrossMark('after native activation')");
            await Need("document.hasFocus()&&document.activeElement.id==='open'","native viewer control actually focused before background update",false);
            SetUpdateUi(new(id,"downloading",false,"Download",cancel:"Cancel",hideLabel:"Hide",percent:20,indicator:"Download"));
            await Need("document.activeElement.id==='open'&&!document.getElementById('federUpdateIndicator').hidden","background progress leaves non-settings viewer control focused");
            // A DOM activeElement can be set before the hosted WebView has
            // actual native keyboard focus. Require the real transition so
            // relatedTarget is a meaningful original invoking control.
            await Need("document.hasFocus()&&document.activeElement.id==='open'&&document.getElementById('open').getClientRects().length>0","actual native viewer focus before entering updater",false);
            await t.Run("qaCrossMark('before indicator entry');document.getElementById('federUpdateIndicator').focus();qaCrossMark('after indicator entry')");await Key("rawKeyDown","Enter","Enter",13);
            await Need("qaCrossClicks===1&&!document.getElementById('federUpdatePanel').hidden&&document.activeElement.id==='federUpdateClose'","updater activation key held after actual show");
            var dialog=PromptAsync("QA modal","Synthetic asynchronous prompt","OK",DialogResult.OK,"Cancel",DialogResult.Cancel);
            await Need("document.querySelector('#federModal[open]')?.contains(document.activeElement)","new inline modal takes focus while updater key is held");
            await Key("rawKeyDown","Enter","Enter",13,true);await Key("rawKeyDown","Enter","Enter",13);
            await Need("Boolean(document.querySelector('#federModal[open]'))&&qaCrossClicks===1","same held key cannot accept a newly opened modal");
            if(dialog.IsCompleted)throw new Exception("Held updater activation accepted unrelated prompt");
            await Key("keyUp","Enter","Enter",13);
            await Need("Boolean(document.querySelector('#federModal[open]'))","matching release clears all owners without closing prompt");
            await t.Run("document.querySelector('#federModal .feder-modal-close').click()");await dialog;
            await Need("!document.querySelector('#federModal[open]')&&document.activeElement.id==='federUpdateClose'","dismiss restores actual updater focus");
            await Press("Enter","Enter",13);
            await Need("qaCrossClicks===2&&document.getElementById('federUpdatePanel').hidden&&document.activeElement.id==='federUpdateIndicator'","fresh Enter after modal release acts on updater exactly once");
            await Press(" ","Space",32);
            await Need("qaCrossClicks===3&&!document.getElementById('federUpdatePanel').hidden&&document.activeElement.id==='federUpdateClose'","fresh Space reopens updater");
            await t.Run("qaCrossMark('before idle')");
            UpdateIdle();await Need("document.getElementById('federUpdateCentre').hidden&&document.activeElement.id==='open'","transient modal button cannot replace original viewer return focus");
            await t.Run("document.getElementById('prefs').focus()");await Key("rawKeyDown"," ","Space",32);
            await Need("Boolean(document.querySelector('#settings[open]'))","actual toolbar activation held while settings open");
            await t.Run("document.getElementById('settings').close();document.getElementById('prefs').focus()");
            dialog=PromptAsync("QA modal","Second prompt while toolbar key held","OK",DialogResult.OK,"Cancel",DialogResult.Cancel);
            await Need("document.querySelector('#federModal[open]')?.contains(document.activeElement)","inline modal intercepts release from earlier toolbar activation");
            await Key("keyUp"," ","Space",32);await t.Run("document.querySelector('#federModal .feder-modal-close').click()");await dialog;
            // Settings always reopens on View; the autosave checkbox is in
            // the hidden Save section until the real navigation control opens it.
            await t.Run("document.getElementById('prefs').click();document.querySelector('#settings [data-section=save]').click();window.qaCrossAuto=document.getElementById('auto').checked;document.getElementById('auto').focus()");
            await Need("document.hasFocus()&&document.activeElement.id==='auto'&&!document.getElementById('pref-save').hidden&&document.getElementById('auto').getClientRects().length>0&&Boolean(document.querySelector('#settings[open]'))","actual normal settings checkbox focused");
            await Press(" ","Space",32);
            await Need("document.activeElement.id==='auto'&&document.getElementById('auto').checked!==qaCrossAuto","fresh Space checkbox default isn't swallowed by stale toolbar keyup");
            await t.Run("document.getElementById('settings').close()");
            await Need("window.errors.length===0&&!document.querySelector('dialog[open]')","no runtime errors through cross-module keyboard scenario");
            if(token.IsCancellationRequested||pendingUpdate!=null)throw new Exception("Unexpected cancellation or installation");
            Log("PASS CROSS ACTIVATION no transfer cancel or restart");pass++;
        }finally{updateCancel=null;pendingUpdate=null;UpdateIdle();}
        Log("CROSS ACTIVATION TOTAL "+pass+" pass 0 fail");
    }
}
#endif
