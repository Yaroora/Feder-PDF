# A/B native WebView2 performance, one runner, synthetic PDFs, no installation.
param(
 [Parameter(Mandatory=$true)][string]$BaselineExecutable,
 [Parameter(Mandatory=$true)][string]$CandidateExecutable,
 [Parameter(Mandatory=$true)][string]$RunRoot,
 [int[]]$Pages=@(300),
 [ValidateRange(1,3)][int]$Repeats=2,
 [switch]$SyntheticOnly
)
$ErrorActionPreference='Stop'
if(!$SyntheticOnly){throw 'Explicit -SyntheticOnly required for the TEST benchmark'}
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0){throw 'Interactive native desktop required'}
if(@($Pages|Where-Object {$_ -notin @(24,100,300,1000)}).Count){throw 'Pages must be 24 (dense), 100, 300 or 1000'}
if($Pages.Count -eq 0 -or @($Pages|Select-Object -Unique).Count -ne $Pages.Count){throw 'Unique page counts required'}
$executables=@{baseline=(Resolve-Path -LiteralPath $BaselineExecutable).Path;candidate=(Resolve-Path -LiteralPath $CandidateExecutable).Path}
if($executables.baseline -eq $executables.candidate){throw 'Two isolated TEST builds required'}
$builds=@{}
foreach($label in @('baseline','candidate')){
 $exe=$executables[$label]
 if([IO.Path]::GetFileName($exe) -ne 'Feder.exe' -or $exe -like "$env:LOCALAPPDATA\Programs\FederPDF\*"){throw 'Use only isolated Feder TEST output, never installed app'}
 $dll=Join-Path ([IO.Path]::GetDirectoryName($exe)) 'Feder.dll'
 if(!(Test-Path -LiteralPath $dll)){throw 'Expected non-single-file TEST build with companion managed DLL'}
 $builds[$label]=@{exeSha=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash;dllSha=(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash}
}
$root=[IO.Path]::GetFullPath($RunRoot)
if(Test-Path -LiteralPath $root){throw 'Fresh run root required'}
New-Item -ItemType Directory -Path $root|Out-Null
$fixtures=Join-Path $root 'fixtures';New-Item -ItemType Directory -Path $fixtures|Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'make-zoom-fixtures.cjs') -Destination $fixtures
if($Pages -contains 1000){Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'make-zoom-1000.cjs') -Destination $fixtures}
if($Pages -contains 24){Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'make-zoom-dense.cjs') -Destination $fixtures}
Push-Location $fixtures
try{
 node make-zoom-fixtures.cjs
 if($LASTEXITCODE){throw 'Mixed PDF fixture generator failed'}
 if($Pages -contains 1000){node make-zoom-1000.cjs;if($LASTEXITCODE){throw '1000-page fixture failed'}}
 if($Pages -contains 24){node make-zoom-dense.cjs;if($LASTEXITCODE){throw 'Dense raster/vector fixture failed'}}
}finally{Pop-Location}
$meta=@{imageOS=$env:ImageOS;imageVersion=$env:ImageVersion;os=[Environment]::OSVersion.ToString();cpuCount=[Environment]::ProcessorCount;repeats=$Repeats;pages=$Pages;builds=$builds;fixtures=@{}}
foreach($n in $Pages){ $fixtureName=if($n -eq 24){'zoom-dense24.pdf'}else{"zoom-$n.pdf"};$f=Join-Path $fixtures $fixtureName;$meta.fixtures["$n"]=@{sha256=(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash;bytes=(Get-Item -LiteralPath $f).Length}}
$meta.profilerSha=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'zoom-profiler.js') -Algorithm SHA256).Hash
$meta.preloadSha=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'zoom-preload.js') -Algorithm SHA256).Hash
$runtimePath='HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
try{$meta.webView2=(Get-ItemProperty -LiteralPath $runtimePath -ErrorAction Stop).pv}catch{$meta.webView2='not recorded'}
$meta|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $root 'metadata.json') -Encoding utf8
$summary=@()
$labels=@('trackpad-burst','mouse-burst','intrinsic90-burst','intrinsic90-global90')
foreach($n in $Pages){
 for($i=1;$i -le $Repeats;$i++){
  $order=if($i%2){@('baseline','candidate')}else{@('candidate','baseline')}
  foreach($label in $order){
   $name="qa-zoom-$n-$label-$i";$q=Join-Path $root $name
   New-Item -ItemType Directory -Path $q|Out-Null
   $fixtureName=if($n -eq 24){'zoom-dense24.pdf'}else{"zoom-$n.pdf"}
   Copy-Item -LiteralPath (Join-Path $fixtures $fixtureName) -Destination (Join-Path $q 'fixture.pdf')
   foreach($f in @('zoom-profiler.js','zoom-preload.js')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $f) -Destination $q}
   Set-Content -LiteralPath (Join-Path $q 'step32') -Value 'zoomburst5112' -Encoding ascii
   $log=Join-Path $q 'qa32.log';$results=Join-Path $q 'zoom-results.json'
   $readyObserved=$null;$readyInternal=$null;$sw=[Diagnostics.Stopwatch]::StartNew()
   $child=Start-Process -FilePath ($executables[$label]) -WorkingDirectory $q -ArgumentList 'fixture.pdf' -WindowStyle Hidden -PassThru
   while(!$child.HasExited -and $sw.ElapsedMilliseconds -lt 180000){
    if($null -eq $readyObserved -and (Test-Path -LiteralPath $log)){
     try{$first=Get-Content -LiteralPath $log -TotalCount 8 -ErrorAction Stop|Where-Object {$_ -match '^ready\s+fixture\.pdf\s+\d+$'}|Select-Object -First 1
      if($first -match '^ready\s+fixture\.pdf\s+(\d+)$'){$readyObserved=$sw.Elapsed.TotalMilliseconds;$readyInternal=[int]$Matches[1]}
     }catch{}
    }
    Start-Sleep -Milliseconds 50
   }
   $timedOut=!$child.HasExited
   if($timedOut){$child.Kill();$child.WaitForExit()}else{$child.WaitForExit()}
   $wall=$sw.Elapsed.TotalMilliseconds
   $body=if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Raw}else{''}
   $lines=@($body -split '\r?\n'|Where-Object {$_.Trim().Length -gt 0})
   $passed=!$timedOut -and $child.ExitCode -eq 0 -and $body -match '(?m)^ZOOM COMPLETE 4 cases; user PDF and installed app untouched\r?$' -and $body -notmatch '(?m)^(?:FAIL\b|System\.\w+Exception\b|Unhandled exception\b|\s+at\s)' -and $lines.Count -gt 0 -and $lines[-1].Trim() -eq '[]'
   $errorText=''
   try{
    $rows=@(Get-Content -LiteralPath $results -Raw|ConvertFrom-Json)
    if($rows.Count -ne 4){throw 'Expected four actual zoom series'}
    for($j=0;$j -lt 4;$j++){
     $r=$rows[$j];$f=$r.final;$p=$r.phase
     $abs=if($r.mouse){3840}else{384}
     if($r.label -ne $labels[$j] -or $f.footprint.pages -ne $n -or $r.preFootprint.visibility -ne 'visible' -or $f.footprint.visibility -ne 'visible' -or [Math]::Abs([double]$f.wheelSignedDelta) -gt .01 -or [Math]::Abs([double]$f.wheelAbsoluteDelta-$abs) -gt .01 -or $f.deliveredWheels -lt 1 -or $f.trustedWheels -ne $f.deliveredWheels -or $f.zoomCpu.n -lt 1 -or $f.scaleEvents -lt 1 -or $p.frames.n -lt 2 -or @($f.errors).Count -ne 0){
      throw "Incomparable/invalid native workload: $($r.label)"
     }
    }
   }catch{$passed=$false;$errorText=$_.Exception.Message}
   $summary+=[pscustomobject]@{name=$name;version=$label;pages=$n;repeat=$i;passed=$passed;timedOut=$timedOut;readyObservedMs=$readyObserved;readyInternalMs=$readyInternal;wallMs=$wall;error=$errorText}
   ConvertTo-Json -InputObject @($summary) -Depth 6|Set-Content -LiteralPath (Join-Path $root 'summary.json') -Encoding utf8
   Write-Host "$name passed=$passed readyObservationMs=$readyObserved internalReadyMs=$readyInternal elapsedMs=$wall"
   if(!$passed){Write-Host $body;Write-Host $errorText;throw "Benchmark failed; preserve partial logs at $q"}
  }
 }
}
python (Join-Path $PSScriptRoot 'compare-zoom-ab.py') $root
if($LASTEXITCODE){throw 'Native comparison validation failed'}
