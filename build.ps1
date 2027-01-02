param([switch]$Repack)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
[xml]$project=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Feder/Feder.csproj')
$version=[string]$project.Project.PropertyGroup.Version
if($version -notmatch '^[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}$'){throw 'Feder project must have a stable three-part version'}
$setupPath=Join-Path $PSScriptRoot ('Feder_PDF_Setup_'+$version+'.exe')
if($Repack){py pack.py;if($LASTEXITCODE){throw 'PDF.js assets'}}
$dotnet=Get-Command dotnet -ErrorAction SilentlyContinue
$sdk=Join-Path (Split-Path $PSScriptRoot) '.dotnet\dotnet.exe'
if(!(Test-Path $sdk)){$sdk=Join-Path $env:USERPROFILE 'Feder-5.8-Development\.dotnet\dotnet.exe'}
if(Test-Path $sdk){$dotnet=$sdk}elseif($dotnet){$dotnet=$dotnet.Source}else{throw 'Install .NET 8 SDK first'}
& $dotnet publish "$PSScriptRoot\Feder" -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -p:ContinuousIntegrationBuild=true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o "$PSScriptRoot\dist"
if($LASTEXITCODE){throw 'Build'}
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc '/nologo' '/define:FEDER_SETUP' '/target:winexe' '/platform:x64' "/win32icon:$PSScriptRoot\Feder\feder.ico" "/resource:$PSScriptRoot\dist\Feder.exe,Feder.exe" "/resource:$PSScriptRoot\Feder\pdf-document.ico,FederPdfDocument.ico" "/out:$setupPath" "$PSScriptRoot\Setup.cs" "$PSScriptRoot\Feder\PdfDocumentIcon.cs" "$PSScriptRoot\Feder\FederPrompt.cs"
if($LASTEXITCODE){throw 'Setup'}
