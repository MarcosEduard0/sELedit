param(
    [string]$BuildDirectory = "$PSScriptRoot\..\sELedit\bin\Release",
    [string]$ElementsPath = "$PSScriptRoot\..\entradas\dados\elements.data",
    [switch]$ConfiguredResources
)
$ErrorActionPreference = 'Stop'
$buildPath = (Resolve-Path -LiteralPath $BuildDirectory).Path
$testPath = Join-Path $PSScriptRoot ('bin\ui-elements-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path "$testPath\configs" -Force | Out-Null
Get-ChildItem -LiteralPath $buildPath -File | Where-Object { $_.Extension -in '.dll', '.exe', '.config' } |
    Copy-Item -Destination $testPath
Copy-Item -LiteralPath "$buildPath\configs\PW_1.8.9_v604.cfg" -Destination "$testPath\configs"
$testExe = Join-Path $testPath 'ElementsUiSmoke.exe'
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\csc.exe' /nologo /target:exe /platform:x86 "/out:$testExe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll "/r:$testPath\sELedit NanoTech.exe" "$PSScriptRoot\ElementsUiSmoke.cs"
if ($LASTEXITCODE -ne 0) { throw 'UI test compilation failed.' }
$inputPath = (Resolve-Path -LiteralPath $ElementsPath).Path
if ($ConfiguredResources) {
    $dataFolder = Split-Path $inputPath
    $writer = [Xml.XmlWriter]::Create((Join-Path $testPath 'Settings.xml'))
    try {
        $writer.WriteStartElement('Settings')
        foreach ($pair in @(
            @('ElementsDataPath', $inputPath),
            @('TasksDataPath', (Join-Path $dataFolder 'tasks.data')),
            @('GshopDataPath', (Join-Path $dataFolder 'gshop.data')),
            @('Gshop1DataPath', (Join-Path $dataFolder 'gshop1.data')),
            @('SurfacesPckPath', (Join-Path $dataFolder 'surfaces.pck')),
            @('ConfigsPckPath', (Join-Path $dataFolder 'configs.pck'))
        )) { $writer.WriteElementString($pair[0], $pair[1]) }
        $writer.WriteEndElement()
    } finally { $writer.Dispose() }
}
$scenario = if ($ConfiguredResources) { 'configured' } else { 'elements-only' }
$testProcess = Start-Process -FilePath $testExe -ArgumentList ('"' + $inputPath + '" ' + $scenario) -WindowStyle Hidden -PassThru -RedirectStandardOutput "$testPath\stdout.log" -RedirectStandardError "$testPath\stderr.log"
$null = $testProcess.Handle
if (-not $testProcess.WaitForExit(45000)) {
    Stop-Process -Id $testProcess.Id
    throw 'Editor UI timed out (possibly an unexpected dialog).'
}
Get-Content "$testPath\stdout.log"
Get-Content "$testPath\stderr.log"
if ($testProcess.ExitCode -ne 0) { throw 'Editor UI validation failed.' }
