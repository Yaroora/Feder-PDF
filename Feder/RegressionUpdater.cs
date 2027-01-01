#if TEST
using System.Text.Json;
using System.Security.Cryptography;
partial class Desk{
 async Task TestUpdateService(){
  int pass=0,fail=0;
  void Check(bool ok,string label){Log((ok?"PASS ":"FAIL ")+"UPDATER "+label);if(ok)pass++;else fail++;}
  var current=new Version(5,10,4,0);
  var payload=new byte[2048];Array.Fill(payload,(byte)0x31);
  var sha=Convert.ToHexString(SHA256.HashData(payload));
  string Release(string tag="v5.10.5",bool draft=false,bool pre=false,string? url=null,string? digest=null,long size=2048,string state="uploaded",bool duplicate=false){
    var name="Feder_PDF_Setup_"+tag.TrimStart('v')+".exe";
    var a=new{name,state,browser_download_url=url??"https://github.com/"+FederUpdates.Repository+"/releases/download/"+tag+"/"+name,digest=digest??"sha256:"+sha,size};
    return JsonSerializer.Serialize(new{draft,prerelease=pre,tag_name=tag,assets=duplicate?new[]{a,a}:new[]{a}});
  }
  var offer=FederUpdates.Parse(Release(),current);
  Check(offer?.Version==new Version(5,10,5,0)&&offer.Bytes==2048,"valid newer stable release");
  Check(FederUpdates.Parse(Release("v5.10.4"),current)==null,"same version rejected");
  Check(FederUpdates.Parse(Release("v5.9.9"),current)==null,"downgrade rejected");
  Check(FederUpdates.Parse(Release("v5.10.5-beta"),current)==null,"non-numeric tag rejected");
  Check(FederUpdates.Parse(Release(draft:true),current)==null,"draft rejected");
  Check(FederUpdates.Parse(Release(pre:true),current)==null,"prerelease rejected");
  Check(FederUpdates.Parse(Release(url:"https://example.com/update.exe"),current)==null,"unexpected repository rejected");
  Check(FederUpdates.Parse(Release(url:"http://github.com/"+FederUpdates.Repository+"/releases/download/v5.10.5/Feder_PDF_Setup_5.10.5.exe"),current)==null,"non-TLS URL rejected");
  Check(FederUpdates.Parse(Release(digest:"sha256:abc"),current)==null,"invalid digest rejected");
  Check(FederUpdates.Parse(Release(size:301L*1024*1024),current)==null,"oversized asset rejected");
  Check(FederUpdates.Parse(Release(state:"open"),current)==null,"incomplete asset rejected");
  Check(FederUpdates.Parse(Release(duplicate:true),current)==null,"duplicate installer rejected");
  Check(FederUpdates.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com/file")),"GitHub CDN allowed");
  Check(!FederUpdates.AllowedRedirect(new Uri("https://example.com/file"))&&!FederUpdates.AllowedRedirect(new Uri("http://release-assets.githubusercontent.com/file"))&&!FederUpdates.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com.evil.test/file")),"foreign and non-TLS redirects rejected");
  string sample=Path.Combine(Environment.CurrentDirectory,"synthetic-update.bin");File.WriteAllBytes(sample,payload);
  Check(offer!=null&&await FederUpdates.Verify(sample,offer,CancellationToken.None),"matching SHA-256 and size");
  payload[0]=0;File.WriteAllBytes(sample,payload);
  Check(offer!=null&&!await FederUpdates.Verify(sample,offer,CancellationToken.None),"tampered file rejected");
  File.WriteAllBytes(sample,payload[..100]);
  Check(offer!=null&&!await FederUpdates.Verify(sample,offer,CancellationToken.None),"wrong length rejected");
  Log("UPDATER TOTAL "+pass+" pass "+fail+" fail");
 }
}
#endif
