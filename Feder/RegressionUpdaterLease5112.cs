#if TEST
using System.Security.Cryptography;
partial class Desk {
    async Task TestUpdaterLease5112(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
        int pass=0;
        void Need(bool ok,string label){if(!ok)throw new Exception("FAIL UPDATER LEASE "+label);Log("PASS UPDATER LEASE "+label);pass++;}
        string path=Path.Combine(folder,"synthetic-updater-lease.bin"),moved=Path.Combine(folder,"synthetic-updater-lease-moved.bin");
        if(File.Exists(path)||File.Exists(moved))throw new Exception("Use fresh synthetic update fixture");
        var bytes=new byte[4*1024*1024+137];new Random(5112).NextBytes(bytes);File.WriteAllBytes(path,bytes);
        var digest=Convert.ToHexString(SHA256.HashData(bytes));
        var offer=new FederUpdates.Offer(new Version(99,8,7,0),"v99.8.7","Feder_PDF_Setup_99.8.7.exe",new Uri("https://github.com/Yaroora/Feder-PDF/releases/download/v99.8.7/Feder_PDF_Setup_99.8.7.exe"),digest,bytes.Length);
        bool WriterBlocked(){try{using var f=new FileStream(path,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);return false;}catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}}
        bool RenameBlocked(){try{File.Move(path,moved);}catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}File.Move(moved,path);return false;}
        try{
            using(var lease=await FederUpdates.OpenVerifiedRead(path,offer,CancellationToken.None)){
                Need(lease!=null&&lease.Length==bytes.Length,"real size and SHA-256 validated before returning lease");
                Need(WriterBlocked()&&RenameBlocked(),"verified Windows file cannot be written or replaced while lease held");
            }
            Need(!WriterBlocked()&&!RenameBlocked(),"lease disposed unlocks synthetic file");
            Need(await FederUpdates.OpenVerifiedRead(path,offer with{Bytes=bytes.Length+1},CancellationToken.None)==null,"wrong length rejected");
            Need(await FederUpdates.OpenVerifiedRead(path,offer with{Sha256=new string('0',64)},CancellationToken.None)==null,"wrong digest rejected");
            Need(!WriterBlocked(),"failed verification releases file handle");
            using(var cancellation=new CancellationTokenSource()){
                cancellation.Cancel();bool cancelled=false;try{using var ignored=await FederUpdates.OpenVerifiedRead(path,offer,cancellation.Token);}catch(OperationCanceledException){cancelled=true;}
                Need(cancelled&&!WriterBlocked(),"cancelled verification releases handle");
            }
            int calls=0;bool blocked=false;
            // TEST hook is the only possible launch path in this fixture. No
            // executable, updater, external process or installation is launched.
            testLaunchInstaller=location=>{calls++;blocked=location==path&&WriterBlocked()&&RenameBlocked();};
            updateOffer=offer;updateInstaller=path;pendingUpdate=path;
            await LaunchPendingUpdate();
            Need(calls==1&&blocked&&pendingUpdate==null,"actual host launch boundary retains exact verified file lease through callback");
            Need(!WriterBlocked()&&!RenameBlocked(),"actual launch completion releases lease");
            updateOffer=offer with{Sha256=new string('0',64)};updateInstaller=path;pendingUpdate=path;
            bool rejected=false;try{await LaunchPendingUpdate();}catch(IOException){rejected=true;}
            Need(rejected&&calls==1&&updateUi.kind=="error"&&updateInstaller==null,"tampered final verification cannot invoke launch callback");
            Need(!WriterBlocked(),"failed final host verification releases lease");
        }finally{
            testLaunchInstaller=null;pendingUpdate=null;UpdateIdle();File.Delete(path);if(File.Exists(moved))File.Delete(moved);
        }
        Log("UPDATER LEASE TOTAL "+pass+" pass 0 fail");
    }
}
#endif
