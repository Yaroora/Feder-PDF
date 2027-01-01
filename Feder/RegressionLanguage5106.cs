#if TEST
partial class Desk {
 async Task TestLanguage5106(){
  var t=active!;int pass=0,fail=0;
  async Task Need(string js,string label,int timeout=7000){
   var end=Environment.TickCount64+timeout;bool ok=false;
   do{if(await t.Run("Boolean("+js+")")=="true"){ok=true;break;}await Task.Delay(80);}while(Environment.TickCount64<end);
   if(ok)pass++;else{fail++;Log(await t.Run("JSON.stringify({lang:document.documentElement.lang,setting:document.documentElement.dataset.federLocale,errors})"));}
   Log((ok?"PASS ":"FAIL ")+"LANG "+label);
  }
  string Json(string s)=>System.Text.Json.JsonSerializer.Serialize(s);
  await Need("document.documentElement.dataset.federLocale==="+Json(FederLocale.Code),"configured language "+FederLocale.Code);
  await Need("document.getElementById('pen').getAttribute('aria-label').startsWith("+Json(FederLocale.T("Stift"))+")","pen translated");
  await Need("document.getElementById('prefs').getAttribute('aria-label')==="+Json(FederLocale.T("Einstellungen")),"settings translated");
  await t.Run("document.getElementById('prefs').click()");
  await Need("document.getElementById('prefsTitle')?.textContent==="+Json(FederLocale.T("Einstellungen")),"settings heading translated");
  await Need("document.getElementById('locale')?.value==="+Json(FederLocale.Choice),"persisted locale selection");
  await Need("JSON.stringify([...document.getElementById('locale').options].map(o=>o.value))==='[\"de\",\"en\",\"fr\",\"it\",\"es\"]'","all five options available");
  await Need("document.documentElement.lang.toLowerCase().startsWith("+Json(FederLocale.Code)+")","accessible document language");
  await Need("window.PDFViewerApplication?.l10n?.getLanguage()?.toLowerCase().startsWith("+Json(FederLocale.Code)+")","PDF.js locale active");
  Log(await t.Run("JSON.stringify({viewerLanguage:window.PDFViewerApplication?.l10n?.getLanguage(),previousTitle:document.querySelector('#previous')?.title})"));
  await Snap("locale-"+FederLocale.Code+"-settings");
  string next=FederLocale.Code=="de"?"en":"de";
  await t.Run("document.getElementById('locale').value="+Json(next)+";document.getElementById('okPrefs').click()");
  for(int i=0;i<60&&FederLocale.Choice!=next;i++)await Task.Delay(50);
  bool saved=FederLocale.Choice==next&&File.ReadAllText(Path.Combine(folder,"language.txt")).Trim()==next;
  if(saved)pass++;else fail++;Log((saved?"PASS ":"FAIL ")+"LANG chosen language saved");
  Log("LANG TOTAL "+pass+" pass "+fail+" fail");
 }
}
#endif
