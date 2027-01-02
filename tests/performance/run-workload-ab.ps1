# Real native large-PDF workload: two isolated TEST builds, fresh generated PDFs.
param(
 [Parameter(Mandatory=$true)][string]$BaselineExecutable,
 [Parameter(Mandatory=$true)][string]$CandidateExecutable,
 [Parameter(Mandatory=$true)][string]$RunRoot,
 [ValidateSet(100,300,1000)][int]$Pages=300,
 [ValidateRange(1,2)][int]$Repeats=1,
 [switch]$TraceResizeObserver,
 [switch]$SidebarTraceOnly,
 [switch]$AllowKnownBaselineSidebarWarning,
 [switch]$SyntheticOnly
)
$ErrorActionPreference='Stop'
if(!$SyntheticOnly){throw 'Explicit -SyntheticOnly required'}
if($SidebarTraceOnly -and !$TraceResizeObserver){throw '-SidebarTraceOnly requires explicit -TraceResizeObserver'}
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0){throw 'Interactive native desktop required'}
$executables=@{baseline=(Resolve-Path -LiteralPath $BaselineExecutable).Path;candidate=(Resolve-Path -LiteralPath $CandidateExecutable).Path}
if($executables.baseline -eq $executables.candidate){throw 'Two isolated TEST builds required'}
$builds=@{}
foreach($label in @('baseline','candidate')){
 $exe=$executables[$label];$dll=Join-Path ([IO.Path]::GetDirectoryName($exe)) 'Feder.dll'
 if([IO.Path]::GetFileName($exe) -ne 'Feder.exe' -or $exe -like "$env:LOCALAPPDATA\Programs\FederPDF\*" -or !(Test-Path -LiteralPath $dll)){throw 'Use isolated non-single-file TEST executable only'}
 $builds[$label]=@{exeSha=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash;dllSha=(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash}
}
$root=[IO.Path]::GetFullPath($RunRoot)
if(Test-Path -LiteralPath $root){throw 'Fresh run root required'}
New-Item -ItemType Directory -Path $root|Out-Null
$fixtures=Join-Path $root 'fixtures';New-Item -ItemType Directory -Path $fixtures|Out-Null
$generator=if($Pages -eq 1000){'make-zoom-1000.cjs'}else{'make-zoom-fixtures.cjs'}
foreach($script in @($generator,'make-zoom-dense.cjs','make-two-blank-pages.cjs')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $script) -Destination $fixtures}
Push-Location $fixtures
try{
 foreach($script in @($generator,'make-zoom-dense.cjs','make-two-blank-pages.cjs')){node $script;if($LASTEXITCODE){throw "Fixture generator failed $script"}}
}finally{Pop-Location}
$mapping=@{'workload-long.pdf'="zoom-$Pages.pdf";'workload-dense.pdf'='zoom-dense24.pdf';'workload-small-1.pdf'='two-blank-pages.pdf';'workload-small-2.pdf'='two-blank-pages.pdf';'workload-small-3.pdf'='two-blank-pages.pdf'}
$meta=@{pages=$Pages;repeats=$Repeats;builds=$builds;imageOS=$env:ImageOS;imageVersion=$env:ImageVersion;cpuCount=[Environment]::ProcessorCount;os=[Environment]::OSVersion.ToString();fixtures=@{}}
foreach($name in $mapping.Keys){$f=Join-Path $fixtures $mapping[$name];$meta.fixtures[$name]=@{bytes=(Get-Item -LiteralPath $f).Length;sha256=(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash}}
$meta.baselineSidebarKnownWarning='ResizeObserver loop completed with undelivered notifications. 0'
$meta.allowKnownBaselineSidebarWarning=[bool]$AllowKnownBaselineSidebarWarning
$meta.sidebarTraceOnly=[bool]$SidebarTraceOnly
$meta.profilerSha=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'workload-profiler.js') -Algorithm SHA256).Hash
$meta.preloadSha=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'zoom-preload.js') -Algorithm SHA256).Hash
$meta.traceResizeObserver=[bool]$TraceResizeObserver
if($TraceResizeObserver){$meta.resizeTraceSha=(Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'resize-observer-preload.js') -Algorithm SHA256).Hash;$meta.timingCaveat='Diagnostic callback trace enabled; timings are not ordinary throughput proof'}
$meta|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $root 'metadata.json') -Encoding utf8
$summary=@()
for($i=1;$i -le $Repeats;$i++){
 $order=if($i%2){@('baseline','candidate')}else{@('candidate','baseline')}
 foreach($label in $order){
  $name="qa-workload-$label-$i";$q=Join-Path $root $name
  New-Item -ItemType Directory -Path $q|Out-Null
  foreach($file in $mapping.Keys){Copy-Item -LiteralPath (Join-Path $fixtures $mapping[$file]) -Destination (Join-Path $q $file)}
  foreach($file in @('workload-profiler.js','zoom-preload.js')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $q}
  if($TraceResizeObserver){
   $preload=Get-Content -LiteralPath (Join-Path $q 'zoom-preload.js') -Raw
   $trace=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'resize-observer-preload.js') -Raw
   Set-Content -LiteralPath (Join-Path $q 'zoom-preload.js') -Value ($preload+"`n"+$trace) -Encoding utf8
  }
  Set-Content -LiteralPath (Join-Path $q 'step32') -Value 'workload5112' -Encoding ascii
  Set-Content -LiteralPath (Join-Path $q 'workload.allow') -Value 'FEDER-SYNTHETIC-ONLY' -Encoding ascii
  if($label -eq 'baseline' -and $AllowKnownBaselineSidebarWarning){Set-Content -LiteralPath (Join-Path $q 'workload-baseline.allow') -Value 'FEDER-SYNTHETIC-KNOWN-RESIZEOBSERVER' -Encoding ascii}
  if($SidebarTraceOnly){Set-Content -LiteralPath (Join-Path $q 'workload-sidebar-trace-only.allow') -Value 'FEDER-SYNTHETIC-TRACE-ONLY' -Encoding ascii}
  Set-Content -LiteralPath (Join-Path $q 'workload-pages.txt') -Value $Pages -Encoding ascii
  $watch=[Diagnostics.Stopwatch]::StartNew()
  $child=Start-Process -FilePath ($executables[$label]) -WorkingDirectory $q -WindowStyle Hidden -PassThru
  $timedOut=!$child.WaitForExit(240000)
  if($timedOut){$child.Kill();$child.WaitForExit()}
  $body=if(Test-Path -LiteralPath (Join-Path $q 'qa32.log')){Get-Content -LiteralPath (Join-Path $q 'qa32.log') -Raw}else{''}
  $lines=@($body -split '\r?\n'|Where-Object {$_.Trim().Length -gt 0})
  $totalPattern=if($SidebarTraceOnly){'(?m)^WORKLOAD SIDEBAR TRACE TOTAL (\d+) pass 0 fail; diagnostic only, not throughput proof\r?$'}else{'(?m)^WORKLOAD TOTAL (\d+) pass 0 fail\r?$'}
  $checks=[regex]::Matches($body,$totalPattern)
  $lastOk=$lines.Count -gt 0 -and $lines[-1].Trim() -eq '[]'
  if(!$lastOk -and $SidebarTraceOnly -and $label -eq 'baseline' -and $AllowKnownBaselineSidebarWarning -and $lines.Count -gt 0){
   try{$lastErrors=@(ConvertFrom-Json -InputObject $lines[-1]);$lastOk=$lastErrors.Count -gt 0 -and @($lastErrors|Where-Object {$_ -ne $meta.baselineSidebarKnownWarning}).Count -eq 0}catch{$lastOk=$false}
  }
  $passed=!$timedOut -and $child.ExitCode -eq 0 -and $checks.Count -eq 1 -and $body -notmatch '(?m)^(?:FAIL\b|System\.\w+Exception\b|Unhandled exception\b|\s+at\s)' -and $lastOk
  $errorText=''
  try{
   $phases=@(Get-Content -LiteralPath (Join-Path $q 'workload-results.json') -Raw|ConvertFrom-Json)
   $required=@('blank-idle','large-open-visible','large-page-proxies','scroll-main','thumbnail-open','scroll-sidebar','large-after-scroll','large-save-copy','grouped-batch-lazy','grouped-lazy-idle','dense-open-visible','lazy-first-visit-workload-small-1','lazy-first-visit-workload-small-2','all-tabs-warm-idle','group-toggle-move','warm-tab-switches','large-copy-reopen','close-all-documents','post-close-idle','post-close-one-blank-idle')
   if($SidebarTraceOnly){$required=@('blank-idle','large-open-visible','large-page-proxies','scroll-main','thumbnail-open','scroll-sidebar')}
   if($phases.Count -ne $required.Count -or @($required|Where-Object {$_ -notin $phases.phase}).Count){throw 'Missing complete requested workload phases'}
   $copy=Join-Path $q 'workload-copy.pdf'
   if($SidebarTraceOnly){
    if(Test-Path -LiteralPath $copy){throw 'Focused diagnostic unexpectedly wrote a PDF copy'}
    foreach($traceName in @('workload-resize-observer-open.json','workload-resize-observer.json','workload-resize-observer-close.json')){if(!(Test-Path -LiteralPath (Join-Path $q $traceName))){throw "Missing focused callback trace: $traceName"}}
    $closedTrace=Get-Content -LiteralPath (Join-Path $q 'workload-resize-observer-close.json') -Raw|ConvertFrom-Json
    if(@($closedTrace.registered).Count -lt 1 -or $closedTrace.active){throw 'Missing bounded native callback trace or trace not stopped'}
    $sidebar=$phases|Where-Object phase -eq 'scroll-sidebar'
    if($sidebar.extra.knownBaselineWarnings -gt 0 -and @($closedTrace.warnings).Count -lt 1){throw 'Known baseline warning missing callback provenance'}
   }else{if((Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash -ne $meta.fixtures['workload-long.pdf'].sha256){throw 'Copy digest differs'}}
  }catch{$passed=$false;$errorText=$_.Exception.Message}
  $assertions=if($checks.Count -eq 1){[int]$checks[0].Groups[1].Value}else{0}
  $summary+=[pscustomobject]@{name=$name;version=$label;repeat=$i;passed=$passed;timedOut=$timedOut;assertions=$assertions;wallMs=$watch.Elapsed.TotalMilliseconds;error=$errorText}
  ConvertTo-Json -InputObject @($summary) -Depth 6|Set-Content -LiteralPath (Join-Path $root 'summary.json') -Encoding utf8
  Write-Host "$name passed=$passed elapsedMs=$($watch.Elapsed.TotalMilliseconds)"
  if(!$passed){Write-Host $body;Write-Host $errorText;throw "Workload failed; inspect $q"}
 }
}
if($SidebarTraceOnly){Write-Host 'Focused ResizeObserver diagnostic completed; no throughput comparison generated.'}
else{
 python (Join-Path $PSScriptRoot 'compare-workload-ab.py') $root
 if($LASTEXITCODE){throw 'Workload comparison failed'}
}
