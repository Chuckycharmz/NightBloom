[CmdletBinding()]
param()

# Build Debug, tests, puis publication et vérification de l'unique NightBloom.exe portable.

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot

$projectFile = Join-Path $projectRoot 'src\NightBloom\NightBloom.csproj'
$version = ([xml](Get-Content -LiteralPath $projectFile)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "Impossible de lire la version dans $projectFile." }
Write-Host "Version du projet : $version"

dotnet build (Join-Path $projectRoot 'NightBloom.sln') -c Debug
if ($LASTEXITCODE -ne 0) { throw "Le build Debug a échoué avec le code $LASTEXITCODE." }
dotnet run --project (Join-Path $projectRoot 'tests\NightBloom.Tests\NightBloom.Tests.csproj') -c Debug --no-build
if ($LASTEXITCODE -ne 0) { throw "Les tests ont échoué avec le code $LASTEXITCODE." }

& (Join-Path $PSScriptRoot 'package-portable.ps1') -Version $version

Write-Host "Fichier à distribuer : $(Join-Path $projectRoot 'artifacts\portable\NightBloom.exe')"