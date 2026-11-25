<#
.SYNOPSIS
  Собирает переносную папку: dist\ZI-technologist\ZI-technologist.exe (self-contained, win-x64, один файл,
  .NET внутри — на целевом компьютере ничего ставить не нужно) + README.txt
  + agent\zitagent.exe (помощник ИИ-агента, тоже один файл) и agent\skill\ (инструкция-скилл).
.EXAMPLE
  .\publish.ps1
  .\publish.ps1 -Output D:\usb\ZI-technologist
  .\publish.ps1 -Installer     # дополнительно собрать установщик dist\ZI-technologist-Setup-<версия>.exe (нужен Inno Setup 6)
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot 'dist\ZI-technologist'),
    [string]$Configuration = 'Release',
    [switch]$Installer
)

$ErrorActionPreference = 'Stop'
$root    = $PSScriptRoot
$project = Join-Path $root 'src\ZiTech.App\ZiTech.App.csproj'
$readme  = Join-Path $root 'installer\README-portable.txt'
$iss     = Join-Path $root 'installer\ZI-technologist.iss'

function Step($text) { Write-Host "==> $text" -ForegroundColor Cyan }
function Fail($text) { Write-Host "ОШИБКА: $text" -ForegroundColor Red; exit 1 }

Step 'Проверяю окружение'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Fail '.NET SDK не найден. Установите: winget install Microsoft.DotNet.SDK.8'
}
if (-not (Test-Path $readme)) { Fail "Нет файла $readme" }

Step "Собираю ZI-technologist.exe ($Configuration, win-x64, self-contained, один файл)"
if (Test-Path $Output) {
    # Удаляем только свою прежнюю сборку: пустую папку или папку с ZI-technologist.exe. Чужую — не трогаем.
    $item = Get-Item -LiteralPath $Output
    if (-not $item.PSIsContainer) { Fail "$Output — это файл, а не папка. Укажите другую папку -Output." }
    $isEmpty = -not (Get-ChildItem -LiteralPath $Output -Force | Select-Object -First 1)
    $isOurs  = Test-Path -LiteralPath (Join-Path $Output 'ZI-technologist.exe')
    if (-not ($isEmpty -or $isOurs)) {
        Fail "Папка $Output не пуста и в ней нет ZI-technologist.exe — не удаляю чужие файлы. Укажите пустую папку -Output."
    }
    Remove-Item -LiteralPath $Output -Recurse -Force
}
$publishArgs = @(
    'publish', $project, '-c', $Configuration, '-r', 'win-x64', '--self-contained', 'true',
    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:DebugType=none', '-p:EnableCompressionInSingleFile=true', '-p:GenerateDocumentationFile=false',
    '-o', $Output, '--nologo', '-v:minimal'
)
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { Fail "dotnet publish завершился с кодом $LASTEXITCODE" }

Step 'Собираю agent\zitagent.exe и копирую скилл для ИИ-агента'
$agentDir = Join-Path $Output 'agent'
$agentArgs = @(
    'publish', (Join-Path $root 'tools\ZitAgent\ZitAgent.csproj'), '-c', $Configuration, '-r', 'win-x64', '--self-contained', 'true',
    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:DebugType=none', '-p:EnableCompressionInSingleFile=true', '-p:GenerateDocumentationFile=false',
    '-o', $agentDir, '--nologo', '-v:minimal'
)
& dotnet @agentArgs
if ($LASTEXITCODE -ne 0) { Fail "dotnet publish zitagent завершился с кодом $LASTEXITCODE" }
if (-not (Test-Path (Join-Path $agentDir 'zitagent.exe'))) { Fail "После сборки нет $agentDir\zitagent.exe" }
Copy-Item (Join-Path $root '.claude\skills\zi-technologist') (Join-Path $agentDir 'skill') -Recurse -Force

Step 'Кладу README'
Copy-Item $readme (Join-Path $Output 'README.txt') -Force
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $Output 'LICENSE.txt') -Force

$exe = Join-Path $Output 'ZI-technologist.exe'
if (-not (Test-Path $exe)) { Fail "После сборки нет $exe" }

if ($Installer) {
    Step 'Собираю установщик (Inno Setup 6)'
    $iscc = @(
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $iscc) { Fail 'Inno Setup 6 не найден. Установите: winget install JRSoftware.InnoSetup' }
    $version = (Get-Item $exe).VersionInfo.ProductVersion
    if (-not $version) { $version = '0.2.3-alpha' }
    $version = ($version -split '\+')[0]   # метку сборки (+sha) отбрасываем, «-alpha» оставляем
    $distDir = Join-Path $root 'dist'
    & $iscc "/DAppVersion=$version" "/DSourceDir=$Output" "/O$distDir" $iss
    if ($LASTEXITCODE -ne 0) { Fail "ISCC завершился с кодом $LASTEXITCODE" }
}

Step 'Готово'
Get-ChildItem (Join-Path $root 'dist') -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object {
    '    {0,-70} {1,8:N1} МБ' -f $_.FullName.Substring($root.Length + 1), ($_.Length / 1MB)
}
