# Usability regression tests

Generated fixtures only. These checks never operate on an installed Feder instance or an existing PDF. Build a separate Windows TEST executable:

```powershell
dotnet publish Feder/Feder.csproj -c Release -r win-x64 --self-contained true -p:DefineConstants=TEST -p:PublishSingleFile=false -o dist-usability-test
.\tests\usability\run-windows.ps1 -Executable .\dist-usability-test\Feder.exe -RunRoot .\qa-usability-run
```

Run only one TEST process at a time. The runner checks native summaries and final runtime errors, not only process exit codes. The focus test uses a separate disposable window in the TEST process. The keyboard clipboard tests use synthetic payloads, and generated PDF metadata is checked after save and reopen.

The source-level tests exercise mode guards, annotation placement, paste geometry, history request sequencing and host callback ordering via deterministic mocks. They don't replace actual Windows WebView2 checks.

Verified on the GitHub Windows runner: 15 native scenarios, 458 assertions, zero final JavaScript runtime errors. External application focus events were replayed because the hosted runner did not deliver physical window blur; physical Alt-Tab remains unverified.
