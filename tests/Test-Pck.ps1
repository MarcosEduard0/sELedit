param(
    [string]$BuildDirectory = "$PSScriptRoot\..\sELedit\bin\Debug",
    [string]$DataDirectory = "$PSScriptRoot\..\entradas\dados"
)
$ErrorActionPreference = 'Stop'
$buildPath = (Resolve-Path -LiteralPath $BuildDirectory).Path
$repoPath = (Resolve-Path "$PSScriptRoot\..").Path
$testPath = Join-Path $PSScriptRoot ('bin\pck-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testPath -Force | Out-Null
Copy-Item -LiteralPath "$buildPath\zlib.net.dll" -Destination $testPath
$testExe = Join-Path $testPath 'PckProbe.exe'
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\csc.exe' /nologo /target:exe /platform:x86 /langversion:latest "/out:$testExe" /r:System.Core.dll "/r:$testPath\zlib.net.dll" "$repoPath\sELedit\configs\PCKs.cs" "$PSScriptRoot\PckProbe.cs"
if ($LASTEXITCODE -ne 0) { throw 'PCK test compilation failed.' }
& $testExe "$DataDirectory\surfaces.pck" "$DataDirectory\configs.pck"
if ($LASTEXITCODE -ne 0) { throw 'PCK validation failed.' }
