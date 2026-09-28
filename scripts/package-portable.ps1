[CmdletBinding()]
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version = '2.0.0',
    [string]$PublishedAppDirectory,
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$artifactsRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot 'artifacts'))
$publishDirectory = if ([string]::IsNullOrWhiteSpace($PublishedAppDirectory)) {
    [IO.Path]::GetFullPath((Join-Path $artifactsRoot "publish\v$Version\win-x64"))
} elseif ([IO.Path]::IsPathRooted($PublishedAppDirectory)) {
    [IO.Path]::GetFullPath($PublishedAppDirectory)
} else {
    [IO.Path]::GetFullPath((Join-Path $projectRoot $PublishedAppDirectory))
}
$packageDirectory = [IO.Path]::GetFullPath((Join-Path $artifactsRoot 'package'))
$packageName = "NightBloom-v$Version-win-x64"
$zipPath = [IO.Path]::GetFullPath((Join-Path $packageDirectory "$packageName.zip"))
$stageDirectory = [IO.Path]::GetFullPath((Join-Path $artifactsRoot "staging\$packageName-$([Guid]::NewGuid().ToString('N'))"))
$verificationDirectory = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) "NightBloom-package-check-$([Guid]::NewGuid().ToString('N'))"))

function Assert-ChildPath([string]$Candidate, [string]$Parent, [string]$Description) {
    $prefix = $Parent.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (-not $Candidate.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "$Description se trouve hors du dossier autorisé: $Candidate"
    }
}

Assert-ChildPath $publishDirectory $artifactsRoot 'Le dossier de publication'
Assert-ChildPath $packageDirectory $projectRoot 'Le dossier de paquet'
Assert-ChildPath $stageDirectory $projectRoot 'Le dossier de staging'
Assert-ChildPath $verificationDirectory ([IO.Path]::GetTempPath()) 'Le dossier temporaire de vérification'

if (-not $SkipPublish) {
    $installedSdks = @(dotnet --list-sdks 2>$null)
    if ($LASTEXITCODE -ne 0 -or $installedSdks.Count -eq 0) {
        throw 'Le SDK .NET 8 est requis. Installez-le avec: winget install Microsoft.DotNet.SDK.8'
    }

    dotnet publish (Join-Path $projectRoot 'src\NightBloom\NightBloom.csproj') `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:PublishReadyToRun=true `
        -o $publishDirectory
    if ($LASTEXITCODE -ne 0) { throw "La publication .NET a échoué avec le code $LASTEXITCODE." }
}

$publishedExecutable = Join-Path $publishDirectory 'NightBloom.exe'
if (-not (Test-Path -LiteralPath $publishedExecutable -PathType Leaf)) {
    throw "Exécutable autonome absent: $publishedExecutable"
}

New-Item -ItemType Directory -Path $stageDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $packageDirectory -Force | Out-Null

try {
    Copy-Item -LiteralPath $publishedExecutable -Destination (Join-Path $stageDirectory 'NightBloom.exe')
    Copy-Item -LiteralPath (Join-Path $projectRoot 'packaging\README-utilisateur.md') -Destination $stageDirectory
    Copy-Item -LiteralPath (Join-Path $projectRoot 'packaging\COMPATIBILITE.txt') -Destination $stageDirectory

    $payloadNames = @('NightBloom.exe', 'README-utilisateur.md', 'COMPATIBILITE.txt')
    $sumLines = foreach ($name in $payloadNames) {
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $stageDirectory $name)).Hash.ToLowerInvariant()
        "$hash *$name"
    }
    Set-Content -LiteralPath (Join-Path $stageDirectory 'SHA256SUMS.txt') -Value $sumLines -Encoding Ascii

    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    Compress-Archive -Path (Join-Path $stageDirectory '*') -DestinationPath $zipPath -CompressionLevel Optimal

    New-Item -ItemType Directory -Path $verificationDirectory -Force | Out-Null
    Expand-Archive -LiteralPath $zipPath -DestinationPath $verificationDirectory

    $expectedNames = @('COMPATIBILITE.txt', 'NightBloom.exe', 'README-utilisateur.md', 'SHA256SUMS.txt') | Sort-Object
    $actualFiles = @(Get-ChildItem -LiteralPath $verificationDirectory -File -Recurse)
    $actualNames = @($actualFiles | ForEach-Object { $_.Name } | Sort-Object)
    if (Compare-Object -ReferenceObject $expectedNames -DifferenceObject $actualNames) {
        throw "Le contenu extrait n’est pas exactement celui attendu: $($actualNames -join ', ')"
    }
    if (Get-ChildItem -LiteralPath $verificationDirectory -Directory -Recurse) {
        throw 'Le paquet contient un sous-dossier inattendu.'
    }

    $forbiddenExtensions = @('.cs', '.xaml', '.csproj', '.sln', '.props', '.targets', '.pdb', '.user')
    $forbidden = @($actualFiles | Where-Object { $forbiddenExtensions -contains $_.Extension.ToLowerInvariant() })
    if ($forbidden.Count -gt 0) {
        throw "Le paquet contient des fichiers de développement interdits: $($forbidden.Name -join ', ')"
    }

    $sumFile = Join-Path $verificationDirectory 'SHA256SUMS.txt'
    foreach ($line in Get-Content -LiteralPath $sumFile) {
        if ($line -notmatch '^([a-f0-9]{64}) \*(.+)$') { throw "Ligne SHA-256 invalide: $line" }
        $expectedHash = $Matches[1]
        $relativeName = $Matches[2]
        if ($relativeName -match '[\\/]') { throw "Chemin SHA-256 non autorisé: $relativeName" }
        $verifiedFile = Join-Path $verificationDirectory $relativeName
        if (-not (Test-Path -LiteralPath $verifiedFile -PathType Leaf)) { throw "Fichier référencé absent: $relativeName" }
        $actualHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $verifiedFile).Hash.ToLowerInvariant()
        if ($actualHash -ne $expectedHash) { throw "Somme SHA-256 incorrecte pour $relativeName" }
    }

    $isolatedExecutable = Join-Path $verificationDirectory 'NightBloom.exe'
    $diagnostic = Start-Process -FilePath $isolatedExecutable -ArgumentList '--diagnostic' -Wait -PassThru
    if ($diagnostic.ExitCode -ne 0) { throw "Le diagnostic isolé a retourné le code $($diagnostic.ExitCode)." }

    $zipHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zipPath).Hash.ToLowerInvariant()
    Write-Host "Paquet portable vérifié: $zipPath"
    Write-Host "SHA-256 du ZIP: $zipHash"
    Write-Host 'Contenu vérifié: exécutable autonome, documentation utilisateur, compatibilité et sommes; aucun fichier source ou de développement.'
}
finally {
    if (Test-Path -LiteralPath $stageDirectory) { Remove-Item -LiteralPath $stageDirectory -Recurse -Force }
    if (Test-Path -LiteralPath $verificationDirectory) { Remove-Item -LiteralPath $verificationDirectory -Recurse -Force }
}
