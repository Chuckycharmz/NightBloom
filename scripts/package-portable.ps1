[CmdletBinding()]
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,
    [switch]$SkipPublish
)

# Produit l'unique fichier distribué : artifacts\portable\NightBloom.exe.
# Le guide et les licences sont intégrés à l'EXE (NightBloom.exe --export-licenses <dossier>).

$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$artifactsRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot 'artifacts'))
$portableDirectory = [IO.Path]::GetFullPath((Join-Path $artifactsRoot 'portable'))
$projectFile = Join-Path $projectRoot 'src\NightBloom\NightBloom.csproj'
$executable = Join-Path $portableDirectory 'NightBloom.exe'
$verificationRoot = [IO.Path]::GetFullPath((Join-Path $artifactsRoot "verify-$([Guid]::NewGuid().ToString('N'))"))

function Assert-ChildPath([string]$Candidate, [string]$Parent, [string]$Description) {
    $prefix = $Parent.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (-not $Candidate.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "$Description se trouve hors du dossier autorisé : $Candidate"
    }
}

function Invoke-NightBloom([string[]]$Arguments) {
    $quoted = $Arguments | ForEach-Object { '"' + $_ + '"' }
    $process = Start-Process -FilePath $executable -ArgumentList $quoted -Wait -PassThru -WindowStyle Hidden
    return $process.ExitCode
}

Assert-ChildPath $portableDirectory $artifactsRoot 'Le dossier portable'
Assert-ChildPath $verificationRoot $artifactsRoot 'Le dossier de vérification'

if (-not $Version) {
    $Version = ([xml](Get-Content -LiteralPath $projectFile)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    if (-not $Version) { throw "Impossible de lire la version dans $projectFile." }
}

if (-not $SkipPublish) {
    $installedSdks = @(dotnet --list-sdks 2>$null)
    if ($LASTEXITCODE -ne 0 -or $installedSdks.Count -eq 0) {
        throw 'Le SDK .NET 8 est requis. Installez-le avec : winget install Microsoft.DotNet.SDK.8'
    }
    if (Test-Path -LiteralPath $portableDirectory) { Remove-Item -LiteralPath $portableDirectory -Recurse -Force }

    dotnet publish $projectFile `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:PublishReadyToRun=true `
        -p:PublishTrimmed=false `
        -p:DebugType=none `
        -o $portableDirectory
    if ($LASTEXITCODE -ne 0) { throw "La publication .NET a échoué avec le code $LASTEXITCODE." }
}

# Le dossier de sortie ne doit contenir que l'EXE : aucun .pdb, aucune DLL voisine, aucun sous-dossier.
$entries = @(Get-ChildItem -LiteralPath $portableDirectory -Force -Recurse)
if ($entries.Count -ne 1 -or $entries[0].Name -ne 'NightBloom.exe' -or $entries[0].PSIsContainer) {
    throw "Le dossier $portableDirectory doit contenir uniquement NightBloom.exe. Contenu : $(($entries | ForEach-Object { $_.FullName.Substring($portableDirectory.Length + 1) }) -join ', ')"
}

$productVersion = (Get-Item -LiteralPath $executable).VersionInfo.ProductVersion
if (-not $productVersion -or -not $productVersion.StartsWith($Version)) {
    throw "Version de l'EXE inattendue : '$productVersion' (attendu : $Version)."
}

try {
    # Le marqueur portable doit être présent dans l'EXE publié, sinon la réparation de l'entrée Run serait inactive.
    $marker = Join-Path $verificationRoot 'startup-diagnostics.txt'
    New-Item -ItemType Directory -Path $verificationRoot -Force | Out-Null
    $exitCode = Invoke-NightBloom @('--startup-diagnostics', $marker)
    if ($exitCode -ne 0) { throw "--startup-diagnostics a retourné le code $exitCode." }
    $markerText = (Get-Content -LiteralPath $marker -Raw).Trim()
    if ($markerText -ne 'portable=true') { throw "L'EXE publié ne se déclare pas portable : '$markerText'." }
    Write-Host "Marqueur de build : $markerText"

    $notices = Join-Path $verificationRoot 'notices'
    $exitCode = Invoke-NightBloom @('--export-licenses', $notices)
    if ($exitCode -ne 0) { throw "--export-licenses a retourné le code $exitCode." }
    $expected = @('COMPATIBILITY.txt', 'Lucide-LICENSE.txt', 'README-user.md', 'THIRD-PARTY-NOTICES.txt')
    $exported = @(Get-ChildItem -LiteralPath $notices -File | ForEach-Object { $_.Name } | Sort-Object)
    if (Compare-Object -ReferenceObject $expected -DifferenceObject $exported) {
        throw "Fichiers exportés inattendus : $($exported -join ', ')"
    }
    $before = (Get-FileHash -LiteralPath (Join-Path $notices 'README-user.md') -Algorithm SHA256).Hash
    $exitCode = Invoke-NightBloom @('--export-licenses', $notices)
    if ($exitCode -eq 0) { throw '--export-licenses aurait dû refuser d''écraser les fichiers existants.' }
    if ((Get-FileHash -LiteralPath (Join-Path $notices 'README-user.md') -Algorithm SHA256).Hash -ne $before) {
        throw '--export-licenses a modifié un fichier existant.'
    }

    $exitCode = Invoke-NightBloom @('--diagnostic')
    if ($exitCode -ne 0) { throw "Le diagnostic a retourné le code $exitCode." }
}
finally {
    if (Test-Path -LiteralPath $verificationRoot) { Remove-Item -LiteralPath $verificationRoot -Recurse -Force }
}

$size = [Math]::Round((Get-Item -LiteralPath $executable).Length / 1MB, 1)
$hash = (Get-FileHash -LiteralPath $executable -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "EXE portable vérifié : $executable ($size Mo, version $productVersion)"
Write-Host "SHA-256 : $hash  NightBloom.exe"
Write-Host 'Vérifié : fichier unique, marqueur portable, licences exportables, refus d''écrasement, diagnostic.'