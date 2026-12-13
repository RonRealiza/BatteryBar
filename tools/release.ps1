# Собирает файлы релиза в папку dist:
#   BatteryBar-<версия>-Setup.exe     — установщик (Inno Setup)
#   BatteryBar-<версия>-Portable.zip  — портативная версия: один exe + метка portable (данные хранятся рядом)
#   SHA256SUMS.txt                    — контрольные суммы обоих файлов, их тоже прикладываем к релизу
# Обе сборки включают .NET 10. Для сборки нужен SDK 10.
# Запуск: powershell -ExecutionPolicy Bypass -File tools\release.ps1
param([switch]$NoRestore)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'BatteryBar.csproj'
$dist = Join-Path $root 'dist'
$version = ([xml](Get-Content $project)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw 'Не найдена <Version> в BatteryBar.csproj' }

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "$env:USERPROFILE\AppData\Local\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Не найден Inno Setup 6 (winget install JRSoftware.InnoSetup)' }

if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
$dist = Join-Path $dist $version
New-Item -ItemType Directory -Force $dist | Out-Null
$stage = Join-Path $root ("obj\release-" + [Guid]::NewGuid().ToString('N'))
$app = Join-Path $stage 'app'
$options = @('-c','Release','-r','win-x64','--self-contained','true','-p:DebugType=none','-nologo','-v','q')
if ($env:BATTERYBAR_REVISION) { $options += "-p:SourceRevisionId=$env:BATTERYBAR_REVISION" }
if ($NoRestore) { $options += '--no-restore' }

# Файлы для установщика: обычная сборка без отладочных символов.
dotnet publish $project @options -o $app
if ($LASTEXITCODE -ne 0) { throw 'Сборка для установщика не удалась' }

# Портативная версия: всё в одном exe.
$portableBuild = Join-Path $stage 'portable-build'
dotnet publish $project @options -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $portableBuild
if ($LASTEXITCODE -ne 0) { throw 'Портативная сборка не удалась' }

$portable = Join-Path $stage 'BatteryBar'
New-Item -ItemType Directory $portable | Out-Null
Copy-Item (Join-Path $portableBuild 'BatteryBar.exe') $portable
Copy-Item (Join-Path $root 'LICENSE') $portable
Copy-Item (Join-Path $root 'docs\BatteryTray-LICENSE.txt') $portable
# Метка: с ней настройки и журнал хранятся в папке data рядом с программой.
Set-Content (Join-Path $portable 'portable') 'BatteryBar portable mode: settings and log are stored in the data folder next to the program.'
Compress-Archive -Path $portable -DestinationPath (Join-Path $stage "BatteryBar-$version-Portable.zip")

& $iscc /Q "/O$stage" "/DAppSource=$app" "/DAppVersion=$version" (Join-Path $root 'installer\BatteryBar.iss')
if ($LASTEXITCODE -ne 0) { throw 'Сборка установщика не удалась' }

Copy-Item -Path "$stage\BatteryBar-$version-*" -Destination $dist -Force

# Контрольные суммы: по ним обновление сверяет файл, когда API GitHub недоступно. Файл нужно приложить к релизу.
$sums = Get-ChildItem "$dist\BatteryBar-$version-Portable.zip","$dist\BatteryBar-$version-Setup.exe" -File | Sort-Object Name | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.Name }
[IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'), ($sums -join "`n") + "`n")

Get-ChildItem $dist -File | ForEach-Object { '{0}  {1:N1} МБ' -f $_.Name, ($_.Length / 1MB) }
if ((Resolve-Path -LiteralPath $stage).Path -eq $stage -and
    (Split-Path $stage -Parent) -eq (Join-Path $root 'obj') -and
    (Split-Path $stage -Leaf) -match '^release-[a-f0-9]{32}$') {
    Remove-Item -LiteralPath $stage -Recurse -Force
}
