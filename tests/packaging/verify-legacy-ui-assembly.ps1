# Inspect CLR metadata directly, without loading/running app or WinForms dependencies.
param(
 [Parameter(Mandatory=$true)][string]$ProductionDll,
 [Parameter(Mandatory=$true)][string]$TestDll,
 [string]$BaselineProductionDll
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Reflection.Metadata
function Read-TypeNames([string]$Path){
 $full=(Resolve-Path -LiteralPath $Path).Path
 if([IO.Path]::GetFileName($full) -ne 'Feder.dll'){throw 'Expected non-single-file Feder.dll'}
 $stream=[IO.File]::OpenRead($full)
 $reader=$null
 try{
  $reader=[System.Reflection.PortableExecutable.PEReader]::new($stream)
  if(!$reader.HasMetadata){throw 'Expected CLR assembly metadata'}
  $metadata=[System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($reader)
  $names=@(foreach($handle in $metadata.TypeDefinitions){$definition=$metadata.GetTypeDefinition($handle);$metadata.GetString($definition.Name)})
  if($names -notcontains 'FederWindow' -or $names -notcontains 'Desk'){throw 'Unexpected app assembly'}
  [pscustomobject]@{bytes=$stream.Length;names=$names;sha256=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash}
 }finally{
  if($reader){$reader.Dispose()};$stream.Dispose()
 }
}
$production=Read-TypeNames $ProductionDll
$test=Read-TypeNames $TestDll
foreach($name in @('FederUpdateDialog','FederProgress')){
 if($production.names -contains $name){throw "Obsolete type still shipped: $name"}
 if($test.names -notcontains $name){throw "Historical TEST type missing: $name"}
}
[pscustomobject]@{productionBytes=$production.bytes;productionSha=$production.sha256;testBytes=$test.bytes;testSha=$test.sha256;legacyAbsentInRelease=$true;legacyRetainedInTest=$true}|ConvertTo-Json -Compress
if($BaselineProductionDll){
 $base=Read-TypeNames $BaselineProductionDll
 if($base.names -notcontains 'FederUpdateDialog' -or $base.names -notcontains 'FederProgress'){throw 'Baseline legacy types unexpectedly absent'}
 [pscustomobject]@{baselineBytes=$base.bytes;baselineSha=$base.sha256;candidateBytes=$production.bytes;totalAssemblyDelta=$production.bytes-$base.bytes;note='Total diff includes other merged changes; not attributable only to legacy dialog'}|ConvertTo-Json -Compress
}
