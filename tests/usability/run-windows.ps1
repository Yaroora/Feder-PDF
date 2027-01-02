# Run only isolated TEST executables with generated synthetic PDFs. No install.
param([Parameter(Mandatory=$true)][string]$Executable,[Parameter(Mandatory=$true)][string]$RunRoot,[string[]]$OnlyTasks=@())
$ErrorActionPreference='Stop'
$exe=(Resolve-Path -LiteralPath $Executable).Path
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$root=[IO.Path]::GetFullPath($RunRoot)
if(Test-Path -LiteralPath $root){throw "Use a fresh run directory: $root"}
New-Item -ItemType Directory -Path $root | Out-Null
$fixtures=Join-Path $root 'fixtures'; New-Item -ItemType Directory -Path $fixtures | Out-Null
# Copy generators to disposable directory, so no fixture modifies source.
foreach($f in @('make-selection-ux-fixture-5111.cjs','make-text-shape-fixture.cjs','make-tool-through-fixture.cjs','make-ux-mode-fixture.cjs')){
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot $f) -Destination $fixtures
}
foreach($f in @('make-two-blank-pages.cjs','make-zoom-annotation-fixture.cjs','make-anchor-fixture.cjs','make-search-1000.cjs')){
 Copy-Item -LiteralPath (Join-Path $repo "tests/performance/$f") -Destination $fixtures
}
foreach($f in @('make-group-fixture.cjs','make-render-async-fixture.cjs')){
 Copy-Item -LiteralPath (Join-Path $repo "tests/bounty/$f") -Destination $fixtures
}
foreach($f in @('make-rich-override-fixture.cjs','make-print-cancel-fixture.cjs','make-copy-all-fixtures.cjs','make-save-serialize-fixture.cjs','make-mixed-crosspage-fixture.cjs','make-ink-unchanged-fixture.cjs')){
 Copy-Item -LiteralPath (Join-Path $repo "tests/cleanup/$f") -Destination $fixtures
}
Push-Location $fixtures
try{
 foreach($f in Get-ChildItem -LiteralPath $fixtures -Filter '*.cjs'){
  node $f.FullName
  if($LASTEXITCODE){throw "Fixture generator failed: $($f.Name)"}
 }
}finally{Pop-Location}
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'access-5111.pdf')
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'blank.pdf')
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'thumb-lifecycle-fixture.pdf')
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'edit-integrity-5112.pdf')
foreach($f in @('gesture-settlement-5112.pdf','active-pointer-5112.pdf')){Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures $f)}
foreach($f in @('storage-5111.pdf','storage-5113.pdf')){Copy-Item -LiteralPath (Join-Path $fixtures 'rich-override-5112.pdf') -Destination (Join-Path $fixtures $f)}
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'ime-save-5112.pdf')
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'unicode-nfd-5112.pdf')
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'history-owner-5112.pdf')
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'mixed-stamp-5112.pdf')
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'failed-batch-attach-5112.pdf')
Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $fixtures 'modal-clipboard-5112.pdf')
$cases=@(
 @{Task='textshape5111';File='text-over-shapes-5111.pdf';Summary='TEXTSHAPE TOTAL'},
 @{Task='toolthrough5111';File='tool-through-control-5111.pdf';Summary='TOOLS TOTAL'},
 @{Task='selectionux5111';File='selection-ux-5111.pdf';Summary='SELUX TOTAL'},
 @{Task='modeintent5111';File='mode-fixture-5111.pdf';Summary='MODE INTENT TOTAL';Folder='qa-mode-integrated';Script='mode-intent-native.js'},
 @{Task='access5111';File='access-5111.pdf';Summary='ACCESS TOTAL'},
 @{Task='batchopen5111';File=$null;Summary='BATCH OPEN TOTAL'},
 @{Task='startup5113';File=$null;Summary='STARTUP TOTAL'},
 @{Task='tabsource5113';File=$null;Summary='TABSOURCE TOTAL'},
 @{Task='renderasync5113';File='render-async-5113.pdf';Summary='RASYNC TOTAL'},
 @{Task='grouptranslation5113';File='group-meta-5113.pdf';Summary='GROUPMETA TOTAL'},
 @{Task='clipboardgeometry5113';File='group-meta-5113.pdf';Summary='CLIPBOARDGEOM TOTAL'},
 @{Task='textzoom5113';File='zoom-annotation-5112.pdf';Summary='TEXTZOOM TOTAL'},
 @{Task='arrows5110';File='blank.pdf';Summary='ARROW TOTAL'},
 @{Task='focus5109';File='blank.pdf';Summary='FOCUS TOTAL'},
 @{Task='wheel5112';File='blank.pdf';Summary='WHEEL TOTAL'},
 @{Task='shellclean5112';File=$null;Summary='SHELL CLEAN TOTAL'},
 @{Task='rendertail5112';File='tool-through-control-5111.pdf';Summary='RTAIL TOTAL'},
 @{Task='zoomannotations5112';File='zoom-annotation-5112.pdf';Summary='ZOOMANN TOTAL'},
 @{Task='zoomanchor5112';File='anchor-fixture-3.pdf';Folder='qa-anchor-integrated';PerfScript='anchor-native-regression.js';Pattern='^ANCHOR COMPLETE (\d+) checks, 0 failures\r?$'},
 @{Task='adjacentanchor5113';File='anchor-fixture-3.pdf';Folder='qa-adjacent-integrated';PerfScript='adjacent-anchor-probe.js';Pattern='^ADJACENT COMPLETE (\d+) pass 0 fail; runtime errors=0\r?$'},
 @{Task='fileticket5112';File=$null;Summary='FILE TICKET TOTAL'},
 @{Task='versionprune5112';File=$null;Summary='VERSION PRUNE TOTAL'},
 @{Task='languageack5112';File=$null;Summary='LANGUAGE ACK TOTAL'},
 @{Task='updaterlease5112';File=$null;Summary='UPDATER LEASE TOTAL'},
 @{Task='richoverride5112';File='rich-override-5112.pdf';Summary='RICHOVERRIDE TOTAL'},
 @{Task='printcancel5112';File='print-cancel-5112.pdf';Summary='PRINTCANCEL TOTAL'},
 @{Task='clipboard5104';File='rich-override-5112.pdf';Summary='CLIPBOARD TOTAL'},
 @{Task='language5106';File=$null;Summary='LANG TOTAL'},
 @{Task='updatelifecycle5108';File=$null;Summary='UPDATE LIFECYCLE TOTAL'},
 @{Task='dialogs5107';File=$null;Summary='DIALOG TOTAL'},
 @{Task='wheel5112';File='blank.pdf';Folder='qa-malformed-palette';Summary='WHEEL TOTAL';MalformedPalette=$true},
 @{Task='rasterowner5112';File='tool-through-control-5111.pdf';Summary='RASTEROWNER TOTAL'},
 @{Task='copyall5112';File='copy-all-old-5112.pdf';ExtraFile='copy-all-new-5112.pdf';Summary='COPYALL TOTAL'},
 @{Task='atomicstorage5112';File=$null;Summary='ATOMIC STORAGE TOTAL'},
 @{Task='storage5111';File='storage-5111.pdf';Summary='TOTAL STORAGE'},
 @{Task='storagebounty5113';File='storage-5113.pdf';Summary='BOUNTY STORAGE TOTAL'},
 @{Task='updaterfocus5112';File=$null;Summary='UPDATER FOCUS TOTAL'},
 @{Task='filehashcancel5112';File=$null;Summary='FILE HASH CANCEL TOTAL'},
 @{Task='thumblifecycle5112';File='thumb-lifecycle-fixture.pdf';Folder='qa-thumb-integrated';PerfScript='thumb-lifecycle-native.js';Summary='THUMB LIFECYCLE TOTAL'},
 @{Task='previewcache5112';File='print-cancel-5112.pdf';Summary='PREVIEWCACHE TOTAL'},
 @{Task='editintegrity5112';File='edit-integrity-5112.pdf';Summary='EDITINTEGRITY TOTAL'},
 @{Task='documentowner5112';File=$null;Summary='DOC OWNER NATIVE TOTAL'},
 @{Task='reactivate5112';File=$null;ExtraFile='two-blank-pages.pdf';Folder='qa-reactivate-integrated';ReactivationMarker=$true;Summary='REACTIVATE TOTAL'},
 @{Task='modalkeys5112';File=$null;Summary='MODAL KEYS TOTAL'},
 @{Task='session5112';File=$null;Summary='SESSION TOTAL'},
 @{Task='gesture5112';File='gesture-settlement-5112.pdf';Summary='GESTURE TOTAL';Visible=$true},
 @{Task='activepointer5112';File='active-pointer-5112.pdf';Summary='ACTIVEPOINTER TOTAL'},
 @{Task='inkunchanged5112';File='ink-unchanged-5112.pdf';Summary='INKFAST TOTAL'},
 @{Task='layoutnoop5112';File='print-cancel-5112.pdf';Summary='LAYOUTNOOP TOTAL'},
 @{Task='imageidentity5112';File='save-serialize-5112.pdf';Summary='IMAGEIDENTITY TOTAL'},
 @{Task='backupread5112';File=$null;Summary='BACKUP READ TOTAL'},
 @{Task='crossactivation5112';File=$null;Summary='CROSS ACTIVATION TOTAL';Visible=$true},
 @{Task='imeguard5112';File='ime-save-5112.pdf';Summary='IMEGUARD TOTAL'},
 @{Task='unicodenfd5112';File='unicode-nfd-5112.pdf';Summary='UNICODENFD TOTAL'},
 @{Task='rotatededge5112';File='anchor-fixture-3.pdf';Summary='ROTATED EDGE TOTAL';Folder='qa-edge-integrated';PerfScript='rotated-edge-native.js'},
 @{Task='sparebudget5112';File=$null;Summary='SPARE TOTAL';Folder='qa-spare-integrated';SpareBudget=$true;Pattern='^SPARE TOTAL (\d+) pass 0 fail; synthetic memory-status values, actual WebView/process samples\r?$'},
 @{Task='historyowner5112';File='history-owner-5112.pdf';Summary='HISTORYOWNER TOTAL'},
 @{Task='saveerror5112';File=$null;Summary='SAVE ERROR DETAIL TOTAL'},
 @{Task='saveowner5112';File=$null;Summary='SAVE OWNER NATIVE TOTAL'},
 @{Task='historypages5112';File=$null;Summary='HISTORY PAGES TOTAL'},
 @{Task='restoreowner5112';File=$null;Summary='RESTORE OWNER TOTAL'},
 @{Task='localelabels5112';File=$null;Summary='LOCALE LABELS TOTAL'},
 @{Task='sharedusage5112';File=$null;Summary='SHARED USAGE TOTAL'},
 @{Task='transportmap5112';File='anchor-fixture-3.pdf';Summary='TRANSPORT MAP TOTAL';Folder='qa-transport-integrated';PerfScript='transport-page-map-native.js'},
 @{Task='searchpriority5112';File='search-1000.pdf';Summary='SEARCH PRIORITY TOTAL';Folder='qa-search-integrated';PerfScript='search-priority-native.js'},
 @{Task='historyclock5112';File=$null;Summary='HISTORY CLOCK TOTAL'},
 @{Task='savebytes5112';File=$null;Summary='SAVE BYTES TOTAL'},
 @{Task='skippref5112';File=$null;Summary='SKIP PREF TOTAL'},
 @{Task='nativepromptaccess5112';File=$null;Summary='NATIVE PROMPT ACCESS TOTAL'},
 @{Task='dialogsource5112';File=$null;Summary='DIALOG SOURCE TOTAL'},
 @{Task='passwordowner5112';File=$null;Summary='PASSWORD OWNER TOTAL'},
 @{Task='mixedstamp5112';File='mixed-stamp-5112.pdf';Summary='MIXEDSTAMP TOTAL'},
 @{Task='failedattach5112';File='failed-batch-attach-5112.pdf';Summary='FAILEDATTACH TOTAL'},
 @{Task='pendingimage5112';File='save-serialize-5112.pdf';Summary='PENDINGIMAGE TOTAL'},
 @{Task='stampbitmap5112';File='save-serialize-5112.pdf';Summary='STAMPBITMAP TOTAL'},
 @{Task='stampdimensions5112';File='save-serialize-5112.pdf';Summary='STAMPDIM TOTAL'},
 @{Task='stampdecodeowner5112';File='save-serialize-5112.pdf';Summary='STAMPDECODE TOTAL'},
 @{Task='printowner5112';File='print-cancel-5112.pdf';Summary='PRINTOWNER TOTAL'},
 @{Task='viewowner5112';File='anchor-fixture-3.pdf';Summary='VIEW OWNER TOTAL';Folder='qa-view-owner-integrated';PerfScript='view-owner-native.js'},
 @{Task='modalclipboard5112';File='modal-clipboard-5112.pdf';Summary='MODALCLIP TOTAL'},
 @{Task='imageshareddecode5112';File='save-serialize-5112.pdf';Summary='IMAGESHARED TOTAL'},
 @{Task='cutowner5112';File=$null;Summary='CUT OWNER NATIVE TOTAL'},
 @{Task='opengeneration5112';File=$null;Summary='OPEN GENERATION NATIVE TOTAL'},
 @{Task='imagesvgsettle5112';File='save-serialize-5112.pdf';Summary='SVGSETTLE TOTAL'},
 @{Task='fileassociation5112';File=$null;Summary='FILE ASSOCIATION TOTAL'},
 @{Task='eagerstructural5112';File='anchor-fixture-3.pdf';Summary='EAGER STRUCTURAL NATIVE TOTAL';Folder='qa-eager-integrated';PerfScript='eager-structural-native.js'},
 @{Task='coldpageclone5112';File='anchor-fixture-3.pdf';Summary='COLD PAGE CLONE NATIVE TOTAL';Folder='qa-cold-page-integrated';PerfScript='cold-page-clone-native.js'},
 @{Task='mixedpage5112';File='mixed-crosspage-5112.pdf';Summary='MIXEDPAGE TOTAL';Visible=$true},
 @{Task='saveserial5112';File='save-serialize-5112.pdf';Summary='SAVESERIAL TOTAL'}
)
$expected=@{mixedpage5112=31;coldpageclone5112=8;eagerstructural5112=11;fileassociation5112=19;imagesvgsettle5112=6;opengeneration5112=11;cutowner5112=18;imageshareddecode5112=10;modalclipboard5112=14;viewowner5112=6;printowner5112=7;stampdecodeowner5112=16;stampdimensions5112=8;stampbitmap5112=9;pendingimage5112=14;failedattach5112=13;mixedstamp5112=31;textshape5111=98;toolthrough5111=73;access5111=26;startup5113=32;clipboard5104=20;language5106=9;updatelifecycle5108=15;dialogs5107=45;passwordowner5112=9;dialogsource5112=17;nativepromptaccess5112=12;skippref5112=12;savebytes5112=11;historyclock5112=8;searchpriority5112=11;transportmap5112=16;sharedusage5112=9;localelabels5112=7;restoreowner5112=12;historypages5112=20;saveowner5112=8;saveerror5112=20;historyowner5112=33;sparebudget5112=22;rotatededge5112=37;unicodenfd5112=15;imeguard5112=11;crossactivation5112=15;backupread5112=9;imageidentity5112=10;layoutnoop5112=13;inkunchanged5112=12;selectionux5111=23;modeintent5111=16;batchopen5111=21;tabsource5113=8;renderasync5113=18;grouptranslation5113=15;clipboardgeometry5113=18;textzoom5113=64;arrows5110=24;focus5109=11;wheel5112=18;shellclean5112=18;rendertail5112=24;zoomannotations5112=118;zoomanchor5112=54;adjacentanchor5113=6;fileticket5112=19;versionprune5112=10;languageack5112=16;updaterlease5112=11;richoverride5112=26;printcancel5112=16;rasterowner5112=14;copyall5112=9;atomicstorage5112=12;storage5111=22;storagebounty5113=24;updaterfocus5112=21;filehashcancel5112=11;thumblifecycle5112=20;previewcache5112=14;editintegrity5112=25;documentowner5112=9;reactivate5112=15;modalkeys5112=14;session5112=17;gesture5112=25;activepointer5112=8;saveserial5112=18}
if($OnlyTasks.Count){$unknown=@($OnlyTasks|Where-Object {$_ -notin $cases.Task});if($unknown.Count){throw "Unknown test tasks $unknown"};$cases=@($cases|Where-Object {$_.Task -in $OnlyTasks})}
$results=@()
foreach($case in $cases){
 $name=$case.Task; $folder=if($case.Folder){$case.Folder}else{"qa-$name"}; $q=Join-Path $root $folder
 New-Item -ItemType Directory -Path $q | Out-Null
 Set-Content -LiteralPath (Join-Path $q 'step32') -Value $name -Encoding ascii
 if($case.Script){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $case.Script) -Destination $q}
 if($case.MalformedPalette){Set-Content -LiteralPath (Join-Path $q 'zoom-preload.js') -Encoding utf8 -Value "try{localStorage.federPens='{'}catch{}"}
 if($name -eq 'searchpriority5112'){New-Item -ItemType File -Path (Join-Path $q 'require-fast-search') | Out-Null}
 if($case.PerfScript){Copy-Item -LiteralPath (Join-Path $repo "tests/performance/$($case.PerfScript)") -Destination $q}
 if($case.ExtraFile){Copy-Item -LiteralPath (Join-Path $fixtures $case.ExtraFile) -Destination $q}
 if($case.SpareBudget){
   Set-Content -LiteralPath (Join-Path $q 'sparebudget.allow') -Value 'FEDER-SYNTHETIC-ONLY' -Encoding ascii
   foreach($f in @('spare-a.pdf','spare-b.pdf','spare-c.pdf')){Copy-Item -LiteralPath (Join-Path $fixtures 'two-blank-pages.pdf') -Destination (Join-Path $q $f)}
 }
 if($case.ReactivationMarker){Set-Content -LiteralPath (Join-Path $q 'reactivate.allow') -Value 'FEDER-SYNTHETIC-ONLY' -Encoding ascii}
 $arg=$null
 if($case.File){$arg=Join-Path $q $case.File;Copy-Item -LiteralPath (Join-Path $fixtures $case.File) -Destination $arg}
 Write-Host "=== $name ==="
 $windowStyle=if($case.Visible){'Normal'}else{'Hidden'}
 $p=if($arg){Start-Process -FilePath $exe -WorkingDirectory $q -ArgumentList ('"'+$arg+'"') -WindowStyle $windowStyle -PassThru}else{Start-Process -FilePath $exe -WorkingDirectory $q -WindowStyle $windowStyle -PassThru}
 $timedOut=!$p.WaitForExit(150000)
 if($timedOut){$p.Kill();$p.WaitForExit()}
 $log=Join-Path $q 'qa32.log'
 $body=if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Raw}else{''}
 Write-Host $body
 # Exit status alone is not proof: TEST catches exceptions. Require summary,
 # no explicit failure, and actual zero final JS errors.
 $pattern=if($case.Pattern){'(?m)'+$case.Pattern}else{'(?m)^'+[regex]::Escape($case.Summary)+'\s+(\d+) pass 0 fail(?:; errors=\[\])?\r?$'}
 $matches=[regex]::Matches($body,$pattern)
 $n=if($matches.Count -eq 1){[int]$matches[0].Groups[1].Value}else{0}
 $lines=@($body -split '\r?\n' | Where-Object {$_.Trim().Length -gt 0})
 $countOk=$n -gt 0 -and (!$expected.ContainsKey($name) -or $n -eq $expected[$name])
 $ok=!$timedOut -and $p.ExitCode -eq 0 -and $countOk -and $body -notmatch '(?m)^(?:FAIL\b|System\.\w+Exception\b|Unhandled exception\b|\s+at\s)' -and $lines.Count -gt 0 -and $lines[-1].Trim() -eq '[]'
 $results+= [pscustomobject]@{Task=$name;Passed=$ok;Assertions=$n;Timeout=$timedOut}
 $results|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $root 'summary.json') -Encoding utf8
 Write-Host "$name passed=$ok assertions=$n timedOut=$timedOut"
}
$results|Format-Table -AutoSize
if(@($results|Where-Object {!$_.Passed}).Count){throw 'One or more native test scenarios failed; inspect logs.'}
