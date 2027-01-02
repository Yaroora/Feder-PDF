#if TEST
partial class Desk {
    async Task TestShellClean5112(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use a fresh isolated blank TEST session");
        int pass=0;
        void Need(bool ok,string label){if(!ok)throw new Exception("FAIL SHELL CLEAN "+label);Log("PASS SHELL CLEAN "+label);pass++;}
        var first=active!;await Ready(first,false);
        var second=Add(null,useSpare:false);strip.Reveal();
        Need(strip.TestLayoutParity(),"two-tab actual layout and every hit match prior static algorithm");
        var targetBox=strip.TestTabBox(second);var target=new Point(targetBox.Right-3,targetBox.Top+targetBox.Height/2);
        Need(strip.TestDragPreview(first,target)!=null,"native left tab drag selects a valid destination");
        strip.TestOtherButton(target,MouseButtons.Middle,true);
        Need(tabs.Count==2&&tabs[0]==first&&tabs[1]==second,"middle press during left drag does not close or reorder tabs");
        strip.TestOtherButton(target,MouseButtons.Middle,false);
        Need(tabs.Count==2&&tabs[0]==first&&tabs[1]==second,"middle release cannot commit left tab drag");
        strip.TestDrop(target);
        Need(tabs.Count==2&&tabs[0]==second&&tabs[1]==first,"actual left release commits the original intended reorder");
        var group=new TabGroup{Name="Math",ColorIndex=4};Assign(second,group);Assign(first,group);
        var stale=Add(null,useSpare:false);stale.Group=group;Drop(stale);group.Collapsed=true;SelectTab(stale);
        Need(group.Collapsed&&active==first,"stale disposed tab selection cannot unfold current group");
        strip.Reveal();Need(strip.TestLayoutParity(),"collapsed group and active chip match prior layout and hits");
        group.Collapsed=false;strip.Reveal();Need(strip.TestLayoutParity(),"expanded group matches prior layout and hits");
        Need(strip.TestAnimationWidths(group),"all visible member tab rectangles use one animation factor per frame");
        Need(strip.TestThemeColors(true)&&strip.TestLayoutParity(),"original light theme colors and geometry exactly preserved");
        Need(strip.TestThemeColors(false)&&strip.TestLayoutParity(),"original dark theme colors and geometry exactly preserved");
        var other=new TabGroup{Name="Économie",ColorIndex=7};
        for(int i=0;i<12;i++){var tab=Add(null,useSpare:false);tab.Group=i<5?other:null;}
        strip.Reveal();Need(strip.TestLayoutParity(),"many tabs and group headers with overflow match prior layout and hits");
        other.Collapsed=true;strip.Reveal();Need(strip.TestLayoutParity(),"overflow layout with collapsed group exactly matches prior algorithm");
        other.Collapsed=false;strip.Reveal();
        var costs=strip.TestLayoutBudget(240);
        Need(costs.actualBytes<costs.legacyBytes,"steady layout allocates less managed memory than prior algorithm");
        Log($"SHELL CLEAN MEASURE 240 native strip arrangements legacyBytes={costs.legacyBytes} actualBytes={costs.actualBytes} legacyTicks={costs.legacyTicks} actualTicks={costs.actualTicks} frequency={System.Diagnostics.Stopwatch.Frequency}");
        using(var prompt=new FederPrompt(this,"QA modal","Native fallback layout","OK",DialogResult.OK,"Cancel",DialogResult.Cancel)){
            bool Probe(string phase){
                var controls=prompt.Controls.Cast<Control>().ToArray();var bounds=controls.Select(c=>c.Bounds).ToArray();
                var size=prompt.ClientSize;int reads=prompt.TestDpiReads;prompt.TestArrangePrompt();
                var after=controls.Select(c=>c.Bounds).ToArray();
                Log($"SHELL CLEAN DPI {phase} reads={reads}->{prompt.TestDpiReads} client={size}->{prompt.ClientSize} visible={prompt.Visible} handle={prompt.IsHandleCreated}");
                for(int i=0;i<controls.Length;i++)Log($"SHELL CLEAN DPI {controls[i].GetType().Name} index={i} rect={bounds[i]}->{after[i]}");
                return prompt.TestDpiReads-reads==1&&size==prompt.ClientSize&&bounds.SequenceEqual(after);
            }
            _=prompt.Handle;Probe("hidden first handle"); // diagnostic for constructor/first-show transitions
            Exception? probeFailure=null;bool shown=false;
            prompt.Shown+=(_,_)=>prompt.BeginInvoke(new Action(()=>{
                try{
                    shown=true;
                    Need(Probe("shown stable"),"native fallback repeat layout reads actual DPI once and preserves every control rectangle");
                    var close=prompt.Controls.OfType<Button>().Single(b=>b.Text=="×");
                    Need(close.Font.Size==13f&&prompt.Controls.OfType<Button>().Where(b=>b!=close).All(b=>b.Font.Size==9.5f),"native dialog retains close and action font sizes");
                }catch(Exception ex){probeFailure=ex;}finally{prompt.Close();}
            }));
            prompt.Present(this);
            if(probeFailure!=null)throw probeFailure;
            Need(shown,"actual native fallback dialog was shown for stable layout probe");
        }
        Need(await first.Run("window.errors.length===0")=="true","no renderer errors through shell interactions");
        Log("SHELL CLEAN TOTAL "+pass+" pass 0 fail");
    }
}
#endif
