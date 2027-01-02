#if TEST
using System.Text.Json;
partial class Desk {
    async Task TestLanguageAck5112(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
        int pass=0;
        void Check(bool ok,string label){if(!ok)throw new Exception("FAIL LANGUAGE ACK "+label);Log("PASS LANGUAGE ACK "+label);pass++;}
        async Task Need(Func<Task<bool>> condition,string label){long end=Environment.TickCount64+10000;do{if(await condition()){Check(true,label);return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL LANGUAGE ACK "+label);}
        string J(string s)=>JsonSerializer.Serialize(s);
        string original=FederLocale.Choice,next=original=="de"?"en":"de",other=next=="fr"?"it":"fr";
        var first=active!;await Ready(first,false);var second=Add(null);SelectTab(second);await Ready(second,false);SelectTab(first);
        async Task<bool> Choice(FederWindow t,string code)=>await t.Run("Boolean(window.FEDER_LANGUAGE_AUTHORITATIVE&&window.FEDER_LANGUAGE_CHOICE==="+J(code)+")")=="true";
        async Task<bool> Both(string code)=>FederLocale.Choice==code&&await Choice(first,code)&&await Choice(second,code);
        async Task Choose(FederWindow t,string code){await t.Run("document.getElementById('prefs').click();document.getElementById('locale').value="+J(code)+";document.getElementById('okPrefs').click()");}
        async Task WaitModal(string label){await Need(async()=>ModalOpen&&await first.Run("Boolean(document.querySelector('#federModal[open]'))")=="true",label);}
        async Task Dismiss(){await first.Run("document.querySelector('#federModal .feder-modal-close').click()");await Need(()=>Task.FromResult(!ModalOpen),"native modal dismissed");}
        await Need(()=>Both(original),"both existing viewers receive persisted authoritative choice");
        updateBusy=true;SetUpdateUi(new(NewUpdateId(),"downloading",false));
        await Choose(first,next);await WaitModal("language change blocked during actual host transfer state");
        await Need(()=>Both(original),"blocked request preserves disk preference and both viewer choices");await Dismiss();UpdateIdle();
        var temporary=Path.Combine(folder,"language.txt.tmp");if(File.Exists(temporary)||Directory.Exists(temporary))throw new Exception("Unexpected language temp in synthetic fixture");
        Directory.CreateDirectory(temporary);
        try{
            await Choose(first,next);await WaitModal("real preference write failure reported through custom modal");
            await Need(()=>Both(original),"failed write cannot leave optimistic language choice in either viewer");await Dismiss();
        }finally{Directory.Delete(temporary);}
        await Choose(first,next);
        await Need(async()=>await Both(next)&&File.ReadAllText(Path.Combine(folder,"language.txt")).Trim()==next,"same choice retry succeeds and broadcasts actual persisted preference");
        SelectTab(second);await second.Run("document.getElementById('prefs').click()");
        await Need(async()=>await second.Run("document.getElementById('locale').value==="+J(next))=="true","newly activated viewer settings show current language preference");
        await second.Run("document.getElementById('locale').value="+J(original)+";document.getElementById('okPrefs').click()");
        await Need(()=>Both(original),"language can be changed back from other tab without restart");
        SelectTab(first);testLanguagePrompt=true;
        try{
            var op=RequestLanguage(next);await WaitModal("successful change offers explicit restart");
            await RequestLanguage(other);
            await Need(()=>Both(next),"second request cannot replace preference behind open restart dialog");
            await Dismiss();await op;Check(!restartLanguage,"dismissed restart remains deferred");
        }finally{testLanguagePrompt=false;}
        await RequestLanguage(original);await Need(()=>Both(original),"original synthetic preference restored");
        Check(await first.Run("window.errors.length===0")=="true"&&await second.Run("window.errors.length===0")=="true","no JavaScript errors in either viewer");
        Log("LANGUAGE ACK TOTAL "+pass+" pass 0 fail");
    }
}
#endif
