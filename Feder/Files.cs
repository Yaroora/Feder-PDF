using System.Text.Json;
partial class FederWindow{
    async Task Pick(string path){
        var c=view.CoreWebView2;
        if(!File.Exists(path))throw new FileNotFoundException(FederLocale.T("Datei verschoben oder nicht mehr verfügbar."));
        using var doc=JsonDocument.Parse(await c.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));
        int nodeId=doc.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32();
        using var el=JsonDocument.Parse(await c.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId,selector="#fileInput"})));
        nodeId=el.RootElement.GetProperty("nodeId").GetInt32();
        await c.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId,files=new[]{path}}));
    }
    string Limits=>Path.Combine(root,Profile,"limits.json");
    int[] GetLimits()=>File.Exists(Limits)?JsonSerializer.Deserialize<int[]>(File.ReadAllText(Limits))!:[15,256];
    void Usage(){
        var folder=Path.Combine(root,"Versionen");
        var bytes=Directory.Exists(folder)?new DirectoryInfo(folder).EnumerateFiles("*.pdf",SearchOption.AllDirectories).Sum(f=>f.Length):0;
        Reply(new{action="usage",bytes,limits=GetLimits()});
    }
    void TrimVersions(string versions){
        var limits=GetLimits();
        long sum=0;int n=0;
        foreach(var file in new DirectoryInfo(versions).GetFiles("*.pdf").OrderByDescending(f=>f.Name)){
            sum+=file.Length;n++;
            if(n>1&&(n>limits[0]||sum>limits[1]*1048576L)){
                try { if(file.IsReadOnly)file.IsReadOnly=false; file.Delete(); } catch { }
            }
        }
    }
}
