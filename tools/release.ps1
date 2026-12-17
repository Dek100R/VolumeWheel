# Выпуск новой версии: сборка -> самопроверка -> dist\VolumeWheel.exe + .sha256 -> коммит, тег, GitHub Release.
# Пример: powershell -ExecutionPolicy Bypass -File tools\release.ps1 -Version 2.1.0 -NotesFile notes.md
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$NotesFile = '',
    [string]$Trailer = '',
    [switch]$NoPublish
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root 'src\VolumeWheel\VolumeWheel.csproj'
$enc = New-Object System.Text.UTF8Encoding $false

if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Версия должна быть вида 2.1.0" }
$text = [IO.File]::ReadAllText($proj)
[IO.File]::WriteAllText($proj, ($text -replace '<Version>[^<]+</Version>', "<Version>$Version</Version>"), $enc)

& dotnet build $proj -c Release -nologo -v q -p:NoWarn=CS0649
if ($LASTEXITCODE -ne 0) { throw 'Сборка не удалась' }
$exe = Join-Path $root 'src\VolumeWheel\bin\Release\net48\VolumeWheel.exe'

$report = Join-Path $env:TEMP 'volumewheel-release-selftest.txt'
$p = Start-Process $exe -ArgumentList '--selftest', '--out', $report -PassThru -Wait
Get-Content $report -Encoding UTF8 | Select-Object -Last 1
if ($p.ExitCode -ne 0) { Get-Content $report -Encoding UTF8; throw 'Самопроверка не прошла' }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
Copy-Item $exe (Join-Path $dist 'VolumeWheel.exe') -Force
$hash = (Get-FileHash (Join-Path $dist 'VolumeWheel.exe') -Algorithm SHA256).Hash.ToLower()
[IO.File]::WriteAllText((Join-Path $dist 'VolumeWheel.exe.sha256'), "$hash  VolumeWheel.exe", $enc)
$ver = (Get-Item (Join-Path $dist 'VolumeWheel.exe')).VersionInfo.ProductVersion
"Собрано: VolumeWheel.exe $ver, sha256 $hash"
if ($NoPublish) { return }

Push-Location $root
try {
    git add -A
    $msg = "Volume Wheel $Version"
    if ($Trailer) { $msg += "`n`n$Trailer" }
    git diff --cached --quiet
    if ($LASTEXITCODE -ne 0) { git commit -q -m $msg }
    git push -q origin HEAD
    $notes = if ($NotesFile -and (Test-Path $NotesFile)) { $NotesFile } else { $null }
    $ghArgs = @("v$Version", (Join-Path $dist 'VolumeWheel.exe'), (Join-Path $dist 'VolumeWheel.exe.sha256'), '--title', "Volume Wheel $Version")
    if ($notes) { $ghArgs += @('--notes-file', $notes) } else { $ghArgs += @('--notes', "Volume Wheel $Version") }
    gh release create @ghArgs
    if ($LASTEXITCODE -ne 0) { throw 'GitHub Release не создан' }
    "Выпущено: v$Version"
}
finally { Pop-Location }
