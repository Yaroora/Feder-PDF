#if TEST
using System.Text.Json;
partial class Desk {
    async Task TestModalKeys5112(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
        var t=active!;await Ready(t,false);int pass=0;
        async Task Need(string js,string label){long end=Environment.TickCount64+10000;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS MODAL KEYS "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL MODAL KEYS "+label+" "+await t.Run("JSON.stringify({focus:document.activeElement?.id,text:document.activeElement?.textContent,prefs:document.getElementById('settings')?.open,errors:window.errors})"));}
        async Task Key(string type,string key,string code,int vk,int modifiers=0,bool repeat=false){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,modifiers,autoRepeat=repeat}));}
        async Task Press(string key,string code,int vk,int modifiers=0){await Key("rawKeyDown",key,code,vk,modifiers);await Key("keyUp",key,code,vk,modifiers);}
        await t.Run("window.qaPrefsClicks=0;window.qaAfterModalEsc=0;document.getElementById('prefs').addEventListener('click',()=>qaPrefsClicks++);window.addEventListener('keydown',e=>{if(e.key==='Escape'&&!document.querySelector('#federModal[open]'))qaAfterModalEsc++},true);document.getElementById('prefs').focus()");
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
            var (key,code,vk)=tuple;await t.Run("document.getElementById('prefs').focus()");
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
