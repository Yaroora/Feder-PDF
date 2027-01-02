#if TEST
using System.Text.Json;
partial class Desk {
    async Task TestUpdaterFocus5112(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
        var t=active!;await Ready(t,false);int pass=0;
        async Task Need(string js,string label){long end=Environment.TickCount64+10000;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS UPDATER FOCUS "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL UPDATER FOCUS "+label+" "+await t.Run("JSON.stringify({focus:document.activeElement?.id,panel:document.querySelector('#federUpdatePanel')?.dataset.kind,hidden:document.querySelector('#federUpdatePanel')?.hidden,settings:document.querySelector('#settings')?.open,skip:{checked:document.querySelector('#federUpdateSkip')?.checked,visible:!!document.querySelector('#federUpdateSkip')?.getClientRects().length,disabled:document.querySelector('#federUpdateSkip')?.disabled,rowHidden:document.querySelector('#federUpdateSkipRow')?.hidden},trace:window.qaUpdateTrace,errors:window.errors})"));}
        async Task Key(string type,string key,string code,int vk,bool repeat=false){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,autoRepeat=repeat}));}
        async Task Press(string key,string code,int vk){await Key("rawKeyDown",key,code,vk);await Key("keyUp",key,code,vk);}
        string id=NewUpdateId();using var token=new CancellationTokenSource();updateCancel=token;updateBusy=true;
        UpdateUi Download(bool open,int percent=30)=>new(id,"downloading",open,"Downloading",cancel:"Cancel",hideLabel:"Hide",percent:percent,indicator:"Downloading");
        UpdateUi ReadyState(bool open)=>new(id,"ready",open,"Ready",primary:"Restart",secondary:"Later",indicator:"Ready");
        try{
            await t.Run("window.qaUpdateClicks=0;window.qaUpdateChanges=0;window.qaUpdateTrace=[];document.querySelector('#federUpdateCentre').addEventListener('click',()=>qaUpdateClicks++);document.querySelector('#federUpdateSkip').addEventListener('change',()=>{qaUpdateChanges++;qaUpdateTrace.push(['change',document.activeElement?.id,document.querySelector('#federUpdateSkip').checked])});document.addEventListener('focusin',e=>{qaUpdateTrace.push(['focus',e.target.id]);if(qaUpdateTrace.length>80)qaUpdateTrace.shift()});window.addEventListener('keydown',e=>{if(qaUpdateTrace.length<80)qaUpdateTrace.push(['unblocked key',e.key,e.target.id])},true);document.getElementById('prefs').focus()");
            SetUpdateUi(Download(false));
            await Need("document.activeElement.id==='prefs'&&!document.getElementById('federUpdateIndicator').hidden","background update never takes viewer focus");
            await t.Run("document.getElementById('federUpdateIndicator').focus()");await Key("rawKeyDown","Enter","Enter",13);
            await Need("!document.getElementById('federUpdatePanel').hidden&&document.activeElement.id==='federUpdateClose'&&qaUpdateClicks===1","trusted Enter opens indicator and moves focus to safe close exactly once");
            SetUpdateUi(ReadyState(true));
            await Need("document.getElementById('federUpdatePanel').dataset.kind==='ready'&&document.activeElement.id==='federUpdateClose'","ready phase arrives while activation key held");
            await Key("rawKeyDown","Enter","Enter",13,true);await Key("rawKeyDown","Enter","Enter",13);await Key("keyUp","Enter","Enter",13);
            await Need("qaUpdateClicks===1&&!document.getElementById('federUpdatePanel').hidden","held Enter cannot activate another action during ready transition");
            SetUpdateUi(Download(true,99));await Need("document.getElementById('federUpdatePanel').dataset.kind==='downloading'","synthetic progress phase restored");
            await t.Run("document.getElementById('federUpdatePrimary').focus()");SetUpdateUi(ReadyState(true));
            await Need("document.activeElement.id==='federUpdateClose'&&document.getElementById('federUpdatePrimary').dataset.action==='restart'","old focused primary is not left focused when it becomes Restart");
            SetUpdateUi(Download(true,99));await Need("document.getElementById('federUpdatePanel').dataset.kind==='downloading'","progress restored for held-primary activation");
            await t.Run("document.getElementById('federUpdatePrimary').focus()");await Key("rawKeyDown"," ","Space",32);
            await Need("document.getElementById('federUpdatePanel').hidden&&document.activeElement.id==='federUpdateIndicator'&&qaUpdateClicks===2","holding Space on primary hides transfer exactly once");
            SetUpdateUi(ReadyState(true));await Need("document.getElementById('federUpdatePanel').dataset.kind==='ready'&&document.activeElement.id==='federUpdateClose'","new ready state transfers hidden indicator focus to safe control");
            await Key("rawKeyDown"," ","Space",32,true);await Key("rawKeyDown"," ","Space",32);await Key("keyUp"," ","Space",32);
            await Need("qaUpdateClicks===2&&!document.getElementById('federUpdatePanel').hidden","held primary activation cannot hide or restart replacement phase");
            await Press("Escape","Escape",27);
            await Need("document.getElementById('federUpdatePanel').hidden&&document.activeElement.id==='federUpdateIndicator'","Escape hides ready panel and focuses indicator");
            await Press(" ","Space",32);
            await Need("!document.getElementById('federUpdatePanel').hidden&&document.activeElement.id==='federUpdateClose'&&qaUpdateClicks===3","trusted Space reopens indicator once and preserves safe focus");
            await t.Run("document.getElementById('prefs').focus()");SetUpdateUi(new(NewUpdateId(),"offer",true,"Available",primary:"Download",secondary:"Later",skipLabel:"Skip"));
            // The previous ready card was also visible. Wait for the actual
            // asynchronous host offer phase, not merely a visible panel.
            await Need("document.activeElement.id==='prefs'&&document.getElementById('federUpdatePanel').dataset.kind==='offer'&&!document.getElementById('federUpdatePanel').hidden&&!document.getElementById('federUpdateSkipRow').hidden&&document.getElementById('federUpdateSkip').getClientRects().length>0","new offer remains nonmodal and does not steal focus");
            await t.Run("document.getElementById('federUpdateSkip').focus()");
            await Need("document.activeElement.id==='federUpdateSkip'&&!document.getElementById('federUpdateSkip').checked&&!document.getElementById('federUpdateSkip').disabled&&!document.querySelector('#settings[open]')","actual visible unchecked checkbox focused before dispatch");
            await Press(" ","Space",32);
            await Need("document.getElementById('federUpdateSkip').checked&&document.activeElement.id==='federUpdateSkip'&&qaUpdateChanges===1&&!document.querySelector('#settings[open]')","actual native checkbox toggles once by Space and keeps focus");
            await Press("Escape","Escape",27);
            await Need("document.getElementById('federUpdateCentre').hidden&&document.activeElement.id==='prefs'","dismiss restores invoking viewer control");
            SetUpdateUi(Download(true,50));await Need("!document.getElementById('federUpdatePanel').hidden","new progress panel visible");
            await t.Run("document.getElementById('federUpdateClose').focus()");
            var modalTask=PromptAsync("QA dialog","Synthetic dialog while update progresses","OK",DialogResult.OK);
            await Need("Boolean(document.querySelector('#federModal[open]'))&&document.querySelector('#federModal').contains(document.activeElement)","modal owns focus over existing updater card");
            SetUpdateUi(Download(true,75));
            await Need("document.getElementById('federUpdatePercent').textContent==='75%'&&document.querySelector('#federModal').contains(document.activeElement)","background progress cannot steal focus from modal");
            await t.Run("document.querySelector('#federModal .feder-modal-close').click()");await modalTask;
            await Need("!document.querySelector('dialog[open]')&&window.errors.length===0","modal closes and updater remains error-free");
            if(token.IsCancellationRequested||pendingUpdate!=null)throw new Exception("Hide/show cancelled transfer or armed install");
            Log("PASS UPDATER FOCUS hide/show never cancels or launches");pass++;
        }finally{updateCancel=null;pendingUpdate=null;UpdateIdle();}
        Log("UPDATER FOCUS TOTAL "+pass+" pass 0 fail");
    }
}
#endif
