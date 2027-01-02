param([Parameter(Mandatory=$true)][string]$BaselineExecutable,[Parameter(Mandatory=$true)][string]$CandidateExecutable,[Parameter(Mandatory=$true)][string]$RunRoot)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath($RunRoot)
if(Test-Path -LiteralPath $root){throw 'Use a fresh QA-only run directory'}
New-Item -ItemType Directory -Path $root | Out-Null
$jobs=@(@{Name='baseline';Exe=(Resolve-Path -LiteralPath $BaselineExecutable).Path},@{Name='candidate';Exe=(Resolve-Path -LiteralPath $CandidateExecutable).Path})
$results=@()
foreach($job in $jobs){
 $case=$job.Name;$q=Join-Path $root ("qa-transport-"+$case)
 New-Item -ItemType Directory -Path $q | Out-Null
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'transport-page-map-native.js') -Destination $q
 Set-Content -LiteralPath (Join-Path $q 'step32') -Value 'transportmap5112' -Encoding ascii
 if($case -eq 'baseline'){New-Item -ItemType File -Path (Join-Path $q 'expect-old-transport') | Out-Null}
 Push-Location $q
 try{node (Join-Path $PSScriptRoot 'make-anchor-fixture.cjs');if($LASTEXITCODE){throw 'Synthetic fixture creation failed'}}finally{Pop-Location}
 $pdf=Join-Path $q 'anchor-fixture-3.pdf'
 if((Get-FileHash -LiteralPath $pdf).Hash -ne '565495E10CD9281AB7CB5C28A1ABE34423AEF88E7BCB62F9F1786237363C75ED'){throw 'Synthetic fixture integrity mismatch'}
 $p=Start-Process -FilePath $job.Exe -WorkingDirectory $q -ArgumentList ('"'+$pdf+'"') -WindowStyle Hidden -PassThru
 $timedOut=!$p.WaitForExit(150000)
 if($timedOut){$p.Kill();$p.WaitForExit()}
 $log=Join-Path $q 'qa32.log';$body=if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Raw}else{''}
 Write-Host $body
 $lines=@($body -split '\r?\n' | Where-Object {$_.Trim()})
 $expected=if($case -eq 'baseline'){'TRANSPORT MAP TOTAL 10 pass 6 expected baseline failures'}else{'TRANSPORT MAP TOTAL 16 pass 0 fail'}
 $report=Join-Path $q 'transport-map-results.json'
 $ok=!$timedOut -and $p.ExitCode -eq 0 -and @($lines|Where-Object {$_ -eq $expected}).Count -eq 1 -and $lines.Count -gt 0 -and $lines[-1].Trim() -eq '[]' -and (Test-Path -LiteralPath $report) -and $body -notmatch '(?m)^(?:System\.\w+Exception\b|Unhandled exception\b|\s+at\s)'
 if($ok){
  $json=Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
  $failures=@($json.results | Where-Object {!$_.pass})
  $ok=$json.done -and $null -eq $json.error -and @($json.results).Count -eq 16 -and $failures.Count -eq $(if($case -eq 'baseline'){6}else{0})
 }
 $results+=@{Case=$case;Passed=$ok;TimedOut=$timedOut}
 $results|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $root 'summary.json') -Encoding utf8
}
if(@($results|Where-Object {!$_.Passed}).Count){throw 'Transport map native A/B failed; inspect raw reports'}
Write-Host 'TRANSPORT NATIVE A/B 32 checks, exact baseline 6 failures, candidate 16/16; no runtime errors'
