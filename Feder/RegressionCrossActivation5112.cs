#if TEST
using System.Text.Json;
partial class Desk {
    async Task TestCrossActivation5112(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
        var t=active!;await Ready(t,false);int pass=0;
        async Task Need(string js,string label){long end=Environment.TickCount64+10000;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS CROSS ACTIVATION "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL CROSS ACTIVATION "+label+" "+await t.Run("JSON.stringify({focus:document.activeElement?.id,panel:document.querySelector('#federUpdatePanel')?.dataset.kind,settings:document.querySelector('#settings')?.open,modal:!!document.querySelector('#federModal[open]'),errors:window.errors})"));}
        async Task Key(string type,string key,string code,int vk,bool repeat=false){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,autoRepeat=repeat}));}
        async Task Press(string key,string code,int vk){await Key("rawKeyDown",key,code,vk);await Key("keyUp",key,code,vk);}
        string id=NewUpdateId();using var token=new CancellationTokenSource();updateCancel=token;updateBusy=true;
        try{
            await t.Run("window.qaCrossClicks=0;document.getElementById('federUpdateCentre').addEventListener('click',()=>qaCrossClicks++);document.getElementById('open').focus()");
            SetUpdateUi(new(id,"downloading",false,"Download",cancel:"Cancel",hideLabel:"Hide",percent:20,indicator:"Download"));
            await Need("document.activeElement.id==='open'&&!document.getElementById('federUpdateIndicator').hidden","background progress leaves non-settings viewer control focused");
            await t.Run("document.getElementById('federUpdateIndicator').focus()");await Key("rawKeyDown","Enter","Enter",13);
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
            UpdateIdle();await Need("document.getElementById('federUpdateCentre').hidden&&document.activeElement.id==='open'","transient modal button cannot replace original viewer return focus");
            await t.Run("document.getElementById('prefs').focus()");await Key("rawKeyDown"," ","Space",32);
            await Need("Boolean(document.querySelector('#settings[open]'))","actual toolbar activation held while settings open");
            await t.Run("document.getElementById('settings').close();document.getElementById('prefs').focus()");
            dialog=PromptAsync("QA modal","Second prompt while toolbar key held","OK",DialogResult.OK,"Cancel",DialogResult.Cancel);
            await Need("document.querySelector('#federModal[open]')?.contains(document.activeElement)","inline modal intercepts release from earlier toolbar activation");
            await Key("keyUp"," ","Space",32);await t.Run("document.querySelector('#federModal .feder-modal-close').click()");await dialog;
            await t.Run("document.getElementById('prefs').click();window.qaCrossAuto=document.getElementById('auto').checked;document.getElementById('auto').focus()");
            await Need("document.activeElement.id==='auto'&&Boolean(document.querySelector('#settings[open]'))","actual normal settings checkbox focused");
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
