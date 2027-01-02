#if TEST
partial class Desk {
 async Task TestFileHashCancel5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use a fresh isolated blank TEST session");
  string a=Path.GetFullPath("hash-cancel-a.pdf"),b=Path.GetFullPath("hash-cancel-b.pdf"),c=Path.GetFullPath("hash-cancel-c.pdf");
  MakeResourceFixture(a,2048);MakeResourceFixture(b,4096);MakeResourceFixture(c,8192);
  await active!.TestFileHashCancellation5112(a,b,c);
 }
}
partial class FederWindow {
 // Hold the first read of the native SHA256.HashDataAsync implementation;
 // cancellation must propagate into the real read token, not just its callback.
 sealed class HeldHashRead(Stream source):Stream {
  internal readonly TaskCompletionSource<bool> Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
  internal readonly TaskCompletionSource<bool> Cancelled=new(TaskCreationOptions.RunContinuationsAsynchronously);
  async Task<int> Hold(CancellationToken stop){
   Entered.TrySetResult(true);
   try{await Task.Delay(Timeout.Infinite,stop);throw new Exception("Unexpected hash read completion");}
   catch(OperationCanceledException){Cancelled.TrySetResult(true);throw;}
  }
  public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default)=>new(Hold(cancellationToken));
  public override Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken cancellationToken)=>Hold(cancellationToken);
  public override bool CanRead=>true;public override bool CanSeek=>source.CanSeek;public override bool CanWrite=>false;
  public override long Length=>source.Length;
  public override long Position{get=>source.Position;set=>source.Position=value;}
  public override long Seek(long offset,SeekOrigin origin)=>source.Seek(offset,origin);
  public override int Read(byte[] buffer,int offset,int count)=>throw new Exception("Unexpected synchronous hash read");
  public override void Flush()=>throw new NotSupportedException();
  public override void SetLength(long value)=>throw new NotSupportedException();
  public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
 }
 internal async Task TestFileHashCancellation5112(string a,string b,string c){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" FILE HASH CANCEL "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<bool> done,string label){
   long until=Environment.TickCount64+15000;
   do{if(done()){Check(true,label);return;}await Task.Delay(25);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  string hashB=Hash(b),hashC=Hash(c);
  HeldHashRead? held=null;
  fileHashStreamWrapper=s=>{var h=new HeldHashRead(s);Volatile.Write(ref held,h);return h;};
  try{
   desk.Open(a);
   await Wait(()=>Volatile.Read(ref held)?.Entered.Task.IsCompletedSuccessfully==true&&pendingFileHash!=null&&current==a,"first SHA read actually held");
   var stop=pendingFileHash!;var firstRead=held!;
   await Pick(b);
   await Wait(()=>desk.tabs.Any(t=>t!=this&&t.FilePath==b&&t.baseline==hashB),"second PDF forwarded and independently hashed");
   var second=desk.tabs.Single(t=>t!=this&&t.FilePath==b);
   Check(ReferenceEquals(pendingFileHash,stop)&&!stop.IsCancellationRequested&&!firstRead.Cancelled.Task.IsCompleted,"legitimate forward leaves first accepted hash running");
   desk.CloseOne(this);
   await Wait(()=>IsDisposed&&!desk.tabs.Contains(this),"obsolete source tab closed");
   await Wait(()=>firstRead.Cancelled.Task.IsCompletedSuccessfully&&pendingFileHash==null,"close cancels actual outstanding SHA read and releases token");
   Check(second.current==b&&second.baseline==hashB&&Hash(b)==hashB,"active forwarded document retained");
  }finally{fileHashStreamWrapper=null;CancelPendingFileHash();}
  desk.AddBlank();var third=desk.active!;
  await Wait(()=>third.ready,"new disposable tab ready");
  HeldHashRead? thirdHeld=null;
  third.fileHashStreamWrapper=s=>{var h=new HeldHashRead(s);Volatile.Write(ref thirdHeld,h);return h;};
  try{
   desk.Open(c);
   await Wait(()=>Volatile.Read(ref thirdHeld)?.Entered.Task.IsCompletedSuccessfully==true&&third.pendingFileHash!=null,"second native hash read held");
   await third.HandleRequest("reset");
   await Wait(()=>thirdHeld!.Cancelled.Task.IsCompletedSuccessfully&&third.pendingFileHash==null&&third.current==null&&third.baseline==null&&third.FilePath==null,"reset cancels actual hash read without stale load state");
   third.fileHashStreamWrapper=null;
   desk.Open(c);
   await Wait(()=>third.current==c&&third.baseline==hashC,"new accepted request after reset hashes normally");
   Check(Hash(c)==hashC&&Hash(b)==hashB,"cancelled read never modifies PDF bytes");
  }finally{third.fileHashStreamWrapper=null;third.CancelPendingFileHash();}
  File.AppendAllText("qa32.log","FILE HASH CANCEL TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
