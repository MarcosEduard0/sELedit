param([string]$ElementsPath = "$PSScriptRoot\..\entradas\dados\elements.data")
$ErrorActionPreference = 'Stop'
$repoPath = (Resolve-Path "$PSScriptRoot\..").Path
$testPath = Join-Path $PSScriptRoot ('bin\elements-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path "$testPath\configs" -Force | Out-Null
Copy-Item -LiteralPath "$repoPath\sELedit\colorprogressbar.dll" -Destination $testPath
Copy-Item -LiteralPath "$repoPath\sELedit\configs\PW_1.8.9_v604.cfg" -Destination "$testPath\configs"
$compiler = 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\csc.exe'
$testExe = Join-Path $testPath 'ElementsRoundTrip.exe'
$sources = @('eList.cs', 'eListCollection.cs', 'eListConversation.cs', 'talk_proc.cs', 'window.cs', 'option.cs', 'CompressedElements.cs', 'MppcCodec.cs') |
    ForEach-Object { "$repoPath\sELedit\COMMON\$_" }
& $compiler /nologo /target:exe /platform:x86 "/out:$testExe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll "/r:$testPath\colorprogressbar.dll" "$PSScriptRoot\ElementsRoundTrip.cs" @sources
if ($LASTEXITCODE -ne 0) { throw 'Elements test compilation failed.' }
$inputPath = (Resolve-Path -LiteralPath $ElementsPath).Path
& $testExe $inputPath
if ($LASTEXITCODE -ne 0) { throw 'Elements validation failed.' }
