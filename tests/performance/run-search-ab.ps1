param([Parameter(Mandatory=$true)][string]$BaselineExecutable,[Parameter(Mandatory=$true)][string]$CandidateExecutable,[Parameter(Mandatory=$true)][string]$RunRoot)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath($RunRoot)
if(Test-Path -LiteralPath $root){throw 'Use a fresh QA-only run directory'}
New-Item -ItemType Directory -Path $root | Out-Null
$base=(Resolve-Path -LiteralPath $BaselineExecutable).Path;$candidate=(Resolve-Path -LiteralPath $CandidateExecutable).Path
$jobs=@(@{Name='baseline-1';Kind='baseline';Exe=$base},@{Name='candidate-1';Kind='candidate';Exe=$candidate},@{Name='candidate-2';Kind='candidate';Exe=$candidate},@{Name='baseline-2';Kind='baseline';Exe=$base})
$results=@()
foreach($job in $jobs){
 $case=$job.Name;$q=Join-Path $root ("qa-search-"+$case)
 New-Item -ItemType Directory -Path $q | Out-Null
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'search-priority-native.js') -Destination $q
 Set-Content -LiteralPath (Join-Path $q 'step32') -Value 'searchpriority5112' -Encoding ascii
 $marker=if($job.Kind -eq 'baseline'){'expect-sequential-search'}else{'require-fast-search'}
 New-Item -ItemType File -Path (Join-Path $q $marker) | Out-Null
 Push-Location $q
 try{node (Join-Path $PSScriptRoot 'make-search-1000.cjs');if($LASTEXITCODE){throw 'Synthetic fixture creation failed'}}finally{Pop-Location}
 $pdf=Join-Path $q 'search-1000.pdf'
 if((Get-FileHash -LiteralPath $pdf).Hash -ne 'A68CA69A1B1733EEC4FF955A83A49DFDEE117B43CBB9BFB1C76538F684BB3F96'){throw 'Synthetic fixture integrity mismatch'}
 $p=Start-Process -FilePath $job.Exe -WorkingDirectory $q -ArgumentList ('"'+$pdf+'"') -WindowStyle Hidden -PassThru
 $timedOut=!$p.WaitForExit(150000)
 if($timedOut){$p.Kill();$p.WaitForExit()}
 $log=Join-Path $q 'qa32.log';$body=if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Raw}else{''};Write-Host $body
 $lines=@($body -split '\r?\n' | Where-Object {$_.Trim()})
 $report=Join-Path $q 'search-priority-results.json'
 $ok=!$timedOut -and $p.ExitCode -eq 0 -and @($lines|Where-Object {$_ -eq 'SEARCH PRIORITY TOTAL 11 pass 0 fail'}).Count -eq 1 -and $lines.Count -gt 0 -and $lines[-1].Trim() -eq '[]' -and (Test-Path -LiteralPath $report) -and $body -notmatch '(?m)^(?:FAIL\b|System\.\w+Exception\b|Unhandled exception\b|\s+at\s)'
 $metrics=$null
 if($ok){
  $json=Get-Content -LiteralPath $report -Raw | ConvertFrom-Json;$metrics=$json.metrics
  $countOk=if($job.Kind -eq 'baseline'){$metrics.firstCompletedPages -ge 900}else{$metrics.firstCompletedPages -le 2}
  $ok=$json.done -and $null -eq $json.error -and @($json.results).Count -eq 11 -and @($json.results|Where-Object {!$_.pass}).Count -eq 0 -and $countOk -and $metrics.fullCompletedPages -eq 1000
 }
 $results+=@{Case=$case;Kind=$job.Kind;Passed=$ok;TimedOut=$timedOut;Metrics=$metrics}
 $results|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $root 'summary.json') -Encoding utf8
}
if(@($results|Where-Object {!$_.Passed}).Count){throw 'Search native A/B failed; inspect raw reports'}
Write-Host 'SEARCH NATIVE ABBA 44/44 checks, baseline sequential >=900 completed, candidate <=2, all1000 final, identical matches/wrap and zero runtime errors'
