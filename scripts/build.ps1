[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$publishDirectory = Join-Path $projectRoot 'artifacts\publish\win-x64'

# La version du paquet suit celle du projet: une seule source de verite.
$projectFile = Join-Path $projectRoot 'src\NightBloom\NightBloom.csproj'
$version = ([xml](Get-Content $projectFile)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "Impossible de lire la version dans $projectFile." }
Write-Host "Version du projet: $version"

dotnet build (Join-Path $projectRoot 'NightBloom.sln') -c Debug
if ($LASTEXITCODE -ne 0) { throw "Le build Debug a échoué avec le code $LASTEXITCODE." }
dotnet run --project (Join-Path $projectRoot 'tests\NightBloom.Tests\NightBloom.Tests.csproj') -c Debug --no-restore
if ($LASTEXITCODE -ne 0) { throw "Les tests ont échoué avec le code $LASTEXITCODE." }
dotnet publish (Join-Path $projectRoot 'src\NightBloom\NightBloom.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=true -o $publishDirectory
if ($LASTEXITCODE -ne 0) { throw "La publication Release a échoué avec le code $LASTEXITCODE." }

& (Join-Path $PSScriptRoot 'package-portable.ps1') -Version $version -PublishedAppDirectory $publishDirectory -SkipPublish

Write-Host "Publication terminée: $publishDirectory"
Write-Host "Paquet portable: $(Join-Path $projectRoot "artifacts\package\NightBloom-v$version-win-x64.zip")"
