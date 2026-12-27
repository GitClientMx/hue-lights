# Bouwt out\hue-lights-setup-<versie>.exe, met .NET erin en zonder handtekening.
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'src\hue-lights\hue-lights.csproj'
$publish = Join-Path $root 'out\publish'

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 ontbreekt. Installeer het met: winget install JRSoftware.InnoSetup' }

$version = dotnet msbuild $project -getProperty:Version
if ($LASTEXITCODE -ne 0) { throw 'De versie is niet te lezen uit het project.' }

# Een schone map, zodat er geen bestanden van een vorige versie meekomen.
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

dotnet publish $project -c Release -r win-x64 --self-contained -p:DebugType=none -o $publish
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish is mislukt.' }

& $iscc /Qp "/DAppVersion=$version" "/DPublishDir=$publish" (Join-Path $PSScriptRoot 'hue-lights.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup is mislukt.' }

Write-Host "Klaar: $(Join-Path $root "out\hue-lights-setup-$version.exe")"
