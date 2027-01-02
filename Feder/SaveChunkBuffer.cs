using System.Buffers;

// One bounded decode buffer per save transaction, returned and cleared at its
// terminal state. This is a transport optimization, not a change to PDF data.
internal sealed class SaveChunkBuffer : IDisposable {
    internal const int MaximumBytes = 524288;
    internal const int MaximumCharacters = ((MaximumBytes + 2) / 3) * 4;
    byte[]? buffer;
    bool disposed;
    internal void WriteTo(Stream output, ReadOnlySpan<char> base64) {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(base64.Length>MaximumCharacters)throw new FormatException("Save packet exceeds the supported chunk size.");
        buffer??=ArrayPool<byte>.Shared.Rent(MaximumBytes);
        if(!Convert.TryFromBase64Chars(base64,buffer.AsSpan(0,MaximumBytes),out int count))
            throw new FormatException("Invalid Base64 save packet.");
        output.Write(buffer.AsSpan(0,count));
    }
    public void Dispose() {
        if(disposed)return;
        disposed=true;
        var owned=buffer;buffer=null;
        if(owned!=null)ArrayPool<byte>.Shared.Return(owned,clearArray:true);
    }
}
