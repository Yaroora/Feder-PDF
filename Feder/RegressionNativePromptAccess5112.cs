#if TEST
partial class Desk{
 async Task TestNativePromptAccess5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  await Ready(active!,false);int pass=0;
  void Need(bool ok,string label){if(!ok)throw new Exception("FAIL NATIVE PROMPT ACCESS "+label);Log("PASS NATIVE PROMPT ACCESS "+label);pass++;}
  void Show(string description,bool overflow){
   using var dlg=new FederPrompt(this,"Synthetic recovery detail",description,"Save",DialogResult.Yes,"Cancel",DialogResult.Cancel);
   Exception? error=null;bool shown=false;
   dlg.Shown+=(_,_)=>dlg.BeginInvoke(new Action(()=>{
    try{
     shown=true;var body=dlg.Controls.OfType<TextBox>().Single(t=>t.ReadOnly);var initial=dlg.InitialAction;
     Need(dlg.Visible&&dlg.ActiveControl==initial&&initial.Tag is DialogResult r&&r==DialogResult.Cancel&&dlg.AcceptButton==initial,"actual shown native dialog retains safe default");
     Need(body.Visible==overflow&&body.TabStop==overflow,"only overflow readonly text enters native tab order");
     bool moved=dlg.SelectNextControl(initial,false,true,true,true);
     if(overflow){
      Need(moved&&dlg.ActiveControl==body&&body.CanSelect&&body.ScrollBars==ScrollBars.Vertical,"native backward Tab traversal reaches actual scrollable readonly body");
      body.SelectAll();Need(body.SelectedText==description&&body.ReadOnly,"exact full readonly message is keyboard selectable, no clipboard accessed");
      Need(dlg.SelectNextControl(body,true,true,true,true)&&dlg.ActiveControl==initial,"native forward Tab traversal returns safe action");
     }else Need(moved&&dlg.ActiveControl!=body,"short hidden body is not a keyboard stop");
     Need(dlg.AcceptButton==initial&&dlg.CancelButton==initial,"focus traversal never changes safe default or cancel action");
     initial.PerformClick();
    }catch(Exception ex){error=ex;dlg.Close();}
   }));
   var result=dlg.Present(this);
   if(error!=null)throw error;
   Need(shown&&result==DialogResult.Cancel,"actual native dialog closes only on selected Cancel");
  }
  var longDescription=string.Join(Environment.NewLine,Enumerable.Range(0,200).Select(i=>"Synthetic local recovery entry "+i.ToString("D3")+"  C:\\Synthetic\\recovery.pdf"));
  Show(longDescription,true);Show("Short synthetic local notice.",false);
  Log("NATIVE PROMPT ACCESS TOTAL "+pass+" pass 0 fail");
 }
}
#endif
