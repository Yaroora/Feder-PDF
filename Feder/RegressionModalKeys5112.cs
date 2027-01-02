#if TEST
using System.Text.Json;
partial class Desk {
    async Task TestModalKeys5112(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
        var t=active!;await Ready(t,false);int pass=0;
        async Task Need(string js,string label,bool score=true){long end=Environment.TickCount64+10000;do{if(await t.Run("Boolean("+js+")")=="true"){if(score){Log("PASS MODAL KEYS "+label);pass++;}return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL MODAL KEYS "+label+" "+await t.Run("JSON.stringify({state:window.qaModalState?.(),trace:window.qaModalTrace,prefs:document.getElementById('settings')?.open,errors:window.errors})"));}
        async Task FocusPrefs(){
            await Need("document.getElementById('prefs')?.isConnected&&!document.getElementById('prefs').disabled&&document.getElementById('prefs').getClientRects().length>0","visible enabled original viewer control",false);
            await t.Run("document.getElementById('prefs').focus({preventScroll:true})");
            await Need("document.activeElement===document.getElementById('prefs')","actual original viewer focus before opening",false);
            await Task.Delay(80);
            await Need("document.activeElement===document.getElementById('prefs')","original focus remains stable before opening",false);
        }
        async Task Key(string type,string key,string code,int vk,int modifiers=0,bool repeat=false){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,modifiers,autoRepeat=repeat}));}
        async Task Press(string key,string code,int vk,int modifiers=0){await Key("rawKeyDown",key,code,vk,modifiers);await Key("keyUp",key,code,vk,modifiers);}
        await t.Run("""
          window.qaPrefsClicks=0;window.qaAfterModalEsc=0;window.qaModalTrace=[];
          window.qaModalEl=e=>e&&({tag:e.tagName,id:e.id,cls:typeof e.className==='string'?e.className:'',visible:!!e.getClientRects?.().length,connected:e.isConnected,disabled:e.disabled});
          window.qaModalState=()=>({focus:qaModalEl(document.activeElement),prefs:qaModalEl(document.getElementById('prefs')),hasFocus:document.hasFocus(),bodyInert:document.body.inert,dialogs:Array.from(document.querySelectorAll('dialog[open]'),e=>e.id)});
          window.qaModalLog=(name,target=null,related=null)=>{qaModalTrace.push([name,qaModalEl(target),qaModalEl(related),qaModalState()]);if(qaModalTrace.length>45)qaModalTrace.shift()};
          document.getElementById('prefs').addEventListener('click',()=>qaPrefsClicks++);
          window.addEventListener('keydown',e=>{if(e.key==='Escape'&&!document.querySelector('#federModal[open]'))qaAfterModalEsc++},true);
          for(const name of ['focusin','focusout','focus','blur'])window.addEventListener(name,e=>qaModalLog(name,e.target,e.relatedTarget),true);
          // Observe the actual browser operations without changing their
          // arguments, return values, timing or focus behavior.
          const show=HTMLDialogElement.prototype.showModal,close=HTMLDialogElement.prototype.close,remove=Element.prototype.remove,focus=HTMLElement.prototype.focus;
          HTMLDialogElement.prototype.showModal=function(...args){if(this.id==='federModal')qaModalLog('before showModal',this);const r=show.apply(this,args);if(this.id==='federModal')qaModalLog('after showModal',this);return r};
          HTMLDialogElement.prototype.close=function(...args){if(this.id==='federModal')qaModalLog('before close',this);const r=close.apply(this,args);if(this.id==='federModal')qaModalLog('after close',this);return r};
          Element.prototype.remove=function(...args){if(this.id==='federModal')qaModalLog('before remove',this);const r=remove.apply(this,args);if(this.id==='federModal')qaModalLog('after remove',this);return r};
          HTMLElement.prototype.focus=function(...args){const trace=this.id==='prefs'||this.closest?.('#federModal');if(trace)qaModalLog('before focus()',this);const r=focus.apply(this,args);if(trace)qaModalLog('after focus()',this);return r};
          """);
        await FocusPrefs();
        Task<DialogResult> OpenPrompt()=>PromptAsync("QA modal","Synthetic keyboard focus","OK",DialogResult.OK,"Cancel",DialogResult.Cancel);
        async Task WaitModal()=>await Need("Boolean(document.querySelector('#federModal[open]'))&&document.activeElement.textContent==='Cancel'","native modal starts on safe Cancel");
        var modalTask=OpenPrompt();await WaitModal();
        await Press("Tab","Tab",9);await Need("document.activeElement.textContent==='OK'","trusted Tab reaches primary button");
        await Press("Tab","Tab",9,8);await Need("document.activeElement.textContent==='Cancel'","trusted Shift+Tab returns safe button");
        await Key("rawKeyDown","Escape","Escape",27);
        if(await modalTask.WaitAsync(TimeSpan.FromSeconds(10))!=DialogResult.Cancel)throw new Exception("Escape accepted modal");
        await Need("!document.querySelector('#federModal[open]')&&document.activeElement.id==='prefs'","Escape closes and restores original viewer focus");
        await Key("rawKeyDown","Escape","Escape",27,repeat:true);await Key("rawKeyDown","Escape","Escape",27);await Key("keyUp","Escape","Escape",27);
        await Need("qaAfterModalEsc===0&&qaPrefsClicks===0","held Escape cannot leak to document after modal closes");
        foreach(var tuple in new[]{("Enter","Enter",13),(" ","Space",32)}){
            var (key,code,vk)=tuple;await FocusPrefs();
            modalTask=OpenPrompt();await WaitModal();var before=int.Parse(await t.Run("qaPrefsClicks"));
            await Key("rawKeyDown",key,code,vk);
            if(await modalTask.WaitAsync(TimeSpan.FromSeconds(10))!=DialogResult.Cancel)throw new Exception("Safe modal button not selected exactly once");
            await Need("!document.querySelector('#federModal[open]')&&document.activeElement.id==='prefs'","held "+code+" closes safe action and restores focus");
            await Key("rawKeyDown",key,code,vk,repeat:true);await Key("rawKeyDown",key,code,vk);await Key("keyUp",key,code,vk);
            await Need("qaPrefsClicks==="+before+"&&!document.querySelector('#settings[open]')","repeated "+code+" cannot reopen settings through modal close");
            await Press(key,code,vk);
            await Need("qaPrefsClicks==="+(before+1)+"&&Boolean(document.querySelector('#settings[open]'))","fresh "+code+" after release activates viewer normally exactly once");
            await t.Run("document.getElementById('settings').close();document.getElementById('prefs').focus()");
        }
        await Need("window.errors.length===0","no JavaScript errors");Log("MODAL KEYS TOTAL "+pass+" pass 0 fail");
    }
}
#endif
