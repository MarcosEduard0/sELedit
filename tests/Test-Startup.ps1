param([string]$BuildDirectory = "$PSScriptRoot\..\sELedit\bin\Debug")
$ErrorActionPreference = 'Stop'
$buildPath = (Resolve-Path -LiteralPath $BuildDirectory).Path
$testRoot = Join-Path $PSScriptRoot ('bin\startup-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
foreach ($scenario in @('missing', 'malformed', 'existing')) {
    $casePath = Join-Path $testRoot $scenario
    New-Item -ItemType Directory -Path $casePath -Force | Out-Null
    Get-ChildItem -LiteralPath $buildPath -File | Where-Object { $_.Extension -in '.dll', '.exe', '.config' } |
        Copy-Item -Destination $casePath
    $testExe = Join-Path $casePath 'StartupSmoke.exe'
    & "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:exe /platform:x86 "/out:$testExe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$casePath\sELedit NanoTech.exe" "$PSScriptRoot\StartupSmoke.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile startup smoke test.' }
    $outPath = Join-Path $casePath 'stdout.log'
    $errorPath = Join-Path $casePath 'stderr.log'
    $testProcess = Start-Process -FilePath $testExe -ArgumentList $scenario -WorkingDirectory $casePath -WindowStyle Hidden -PassThru -RedirectStandardOutput $outPath -RedirectStandardError $errorPath
    $null = $testProcess.Handle
    if (-not $testProcess.WaitForExit(15000)) {
        Stop-Process -Id $testProcess.Id
        throw "Startup timed out: $scenario (possibly an unexpected dialog)."
    }
    $testProcess.Refresh()
    Get-Content -LiteralPath $outPath
    Get-Content -LiteralPath $errorPath
    if ($testProcess.ExitCode -ne 0) { throw "Startup failed: $scenario" }
}
