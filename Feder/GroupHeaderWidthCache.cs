// Header measurements depend on the exact label, current control font and DPI.
// Keep only a small bounded set so renaming/closing many groups cannot build a cache forever.
internal sealed class GroupHeaderWidthCache {
    internal const int Capacity=128;
    readonly Dictionary<string,int> widths=new(StringComparer.Ordinal);
    readonly Func<string,Font,int> measure;
    Font? measuredFont;
    int measuredDpi;
    internal GroupHeaderWidthCache(Func<string,Font,int>? measure=null){
        this.measure=measure??((name,font)=>TextRenderer.MeasureText(name,font).Width);
    }
    internal int Get(string name,Font font,int dpi){
        if(!ReferenceEquals(measuredFont,font)||measuredDpi!=dpi){
            widths.Clear();measuredFont=font;measuredDpi=dpi;
        }
        if(widths.TryGetValue(name,out int width))return width;
        if(widths.Count>=Capacity)widths.Clear();
        width=measure(name,font);widths.Add(name,width);return width;
    }
}
