using System.Runtime.InteropServices;

// Speculative blank renderer only. Never apply this policy to a real tab,
// even a clean hidden document. Failed telemetry retains prior behavior.
internal readonly record struct SpareMemorySnapshot(uint MemoryLoad,ulong AvailablePhysical);
internal enum SpareMemoryDecision { Warm,Keep,Release }
internal static class SpareMemoryBudget {
    const ulong MiB=1024UL*1024;
    internal static SpareMemoryDecision Decide(SpareMemorySnapshot? snapshot){
        if(snapshot is not SpareMemorySnapshot memory||memory.MemoryLoad>100)return SpareMemoryDecision.Warm;
        if(memory.AvailablePhysical<1024*MiB||memory.MemoryLoad>=92)return SpareMemoryDecision.Release;
        if(memory.AvailablePhysical>=1536*MiB&&memory.MemoryLoad<=85)return SpareMemoryDecision.Warm;
        return SpareMemoryDecision.Keep; // Hysteresis: no create or evict in between.
    }
    [StructLayout(LayoutKind.Sequential)] struct NativeMemoryStatus {
        internal uint length,memoryLoad;
        internal ulong totalPhysical,availablePhysical,totalPageFile,availablePageFile,totalVirtual,availableVirtual,availableExtendedVirtual;
    }
    [DllImport("kernel32.dll",ExactSpelling=true,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool GlobalMemoryStatusEx(ref NativeMemoryStatus status);
    internal static SpareMemorySnapshot? Read(){
        var status=new NativeMemoryStatus{length=(uint)Marshal.SizeOf<NativeMemoryStatus>()};
        try{
            if(!GlobalMemoryStatusEx(ref status)||status.memoryLoad>100||status.totalPhysical==0||status.availablePhysical>status.totalPhysical)return null;
            return new(status.memoryLoad,status.availablePhysical);
        }catch(EntryPointNotFoundException){return null;}catch(DllNotFoundException){return null;}
    }
}
