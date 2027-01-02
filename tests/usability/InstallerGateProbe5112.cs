// Compile with the exact installer sources, /main:InstallerGateProbe5112, as a
// console executable. No Setup object, installed path, registry or filesystem
// operation is invoked: only the actual production mutex helper is exercised.
using System;
using System.IO;
using System.Threading;
class InstallerGateProbe5112 {
    static int pass;
    static void Need(bool ok,string label){if(!ok)throw new Exception("FAIL INSTALLER GATE "+label);Console.WriteLine("PASS INSTALLER GATE "+label);pass++;}
    static int Main(){
        string name=@"Local\FederPDF.QA.InstallerGate."+Guid.NewGuid().ToString("N");
        bool entered=false,appBlocked=false,installerBlocked=false,otherEntered=false;
        Setup.WithInstallerGate(name,"busy",delegate{
            entered=true;
            var contender=new Thread(delegate(){
                bool appFirst;
                using(var app=new Mutex(true,name,out appFirst)){appBlocked=!appFirst;if(appFirst)app.ReleaseMutex();}
                try{Setup.WithInstallerGate(name,"busy",delegate{otherEntered=true;});}catch(IOException){installerBlocked=true;}
            });
            contender.IsBackground=true;contender.Start();if(!contender.Join(5000))throw new Exception("mutex contender unexpectedly waited");
            Need(appBlocked&&installerBlocked&&!otherEntered,"exact app-lifetime mutex prevents concurrent app and installer ownership during callback");
        });
        Need(entered,"installer callback executed once");
        bool afterFirst;
        using(var app=new Mutex(true,name,out afterFirst)){if(afterFirst)app.ReleaseMutex();}
        Need(afterFirst,"callback return releases and disposes exact mutex before app launch");
        bool failed=false;
        try{Setup.WithInstallerGate(name,"busy",delegate{throw new InvalidOperationException("synthetic extraction or registry failure");});}catch(InvalidOperationException){failed=true;}
        Need(failed,"installer callback failure propagates without forced close or deadlock");
        bool retry=false;Setup.WithInstallerGate(name,"busy",delegate{retry=true;});Need(retry,"failure path releases mutex and allows explicit retry");
        bool running;
        using(var app=new Mutex(true,name,out running)){
            Need(running,"synthetic running app owns the gate");
            bool rejected=false;try{Setup.WithInstallerGate(name,"busy",delegate{otherEntered=true;});}catch(IOException){rejected=true;}
            Need(rejected&&!otherEntered,"installer never executes while an app instance owns gate");app.ReleaseMutex();
        }
        string abandonedName=name+".abandoned";Mutex abandonedHandle=null;bool abandonedFirst=false;
        var abandoningThread=new Thread(delegate(){abandonedHandle=new Mutex(true,abandonedName,out abandonedFirst);});
        abandoningThread.IsBackground=true;abandoningThread.Start();if(!abandoningThread.Join(5000))throw new Exception("abandoned fixture did not exit");
        Need(abandonedFirst&&abandonedHandle!=null,"synthetic abandoned owner leaves named mutex handle alive");
        try{
            bool rejected=false;try{Setup.WithInstallerGate(abandonedName,"busy",delegate{otherEntered=true;});}catch(IOException){rejected=true;}
            Need(rejected&&!otherEntered,"existing abandoned mutex fails closed like app startup, without waiting or forced acquisition");
        }finally{abandonedHandle.Dispose();}
        bool recovered=false;Setup.WithInstallerGate(abandonedName,"busy",delegate{recovered=true;});Need(recovered,"abandoned name can be retried after final handle disposal");
        Console.WriteLine("INSTALLER GATE TOTAL "+pass+" pass 0 fail");return 0;
    }
}
