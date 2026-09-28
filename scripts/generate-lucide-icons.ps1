[CmdletBinding()]
param(
    [string]$LucideVersion = '1.48.0',
    [string]$Destination = (Join-Path $PSScriptRoot '..\src\NightBloom\Themes\Icons.xaml')
)

# Convertit les icônes Lucide (https://lucide.dev) en PathGeometry WPF sur leur grille 24x24 d'origine.
# Pour ajouter une icône: ajoutez une entrée « Clé XAML = nom Lucide » puis relancez ce script.

$ErrorActionPreference = 'Stop'

$icons = [ordered]@{
    IconMonitor       = 'monitor'
    IconMonitorCheck  = 'monitor-check'
    IconMonitorOff    = 'monitor-off'
    IconIdentify      = 'scan-eye'
    IconGamepad       = 'gamepad-2'
    IconSettings      = 'settings'
    IconRefresh       = 'refresh-cw'
    IconRevert        = 'rotate-ccw'
    IconRestore       = 'rotate-ccw-clock'
    IconPlus          = 'plus'
    IconEdit          = 'pencil'
    IconTrash         = 'trash'
    IconFolder        = 'folder-open'
    IconImport        = 'import'
    IconCheck         = 'check'
    IconCircleCheck   = 'circle-check'
    IconClose         = 'x'
    IconInfo          = 'info'
    IconAlert         = 'circle-alert'
    IconWarning       = 'triangle-alert'
    IconKeyboard      = 'keyboard'
    IconChevronDown   = 'chevron-down'
    IconChevronRight  = 'chevron-right'
    IconSun           = 'sun'
    IconMoon          = 'moon'
    IconMinus         = 'minus'
    IconSparkles      = 'sparkles'
    IconStar          = 'star'
    IconPlay          = 'play'
    IconFileQuestion  = 'file-question-mark'
    IconLock          = 'lock'
    IconLogs          = 'scroll-text'
    IconBell          = 'bell'
    IconPower         = 'power'
    IconTimer         = 'timer'
    IconCommand       = 'command'
    IconWrench        = 'wrench'
    IconPalette       = 'palette'
    IconZap           = 'zap'
    IconFlower        = 'flower-2'
    IconActivity      = 'activity'
    IconAppWindow     = 'app-window'
    IconEyeOff        = 'eye-off'
    IconGlobe         = 'globe'
}

$invariant = [Globalization.CultureInfo]::InvariantCulture
$numberPattern = [regex]'\G[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?'

function Format-Number([double]$Value) { $Value.ToString('0.####', $invariant) }
function Read-Number($Attributes, [string]$Name, [double]$Default = 0) {
    $raw = $Attributes.$Name
    if ($null -eq $raw -or $raw -eq '') { return $Default }
    [double]::Parse([string]$raw, $invariant)
}

# Réécrit un attribut SVG « d » avec des séparateurs explicites: les nombres compacts (« -.5.5 ») et
# les drapeaux d'arc accolés (« 011 ») sont ainsi lus correctement par l'analyseur WPF.
# Un « m » initial est absolu en SVG; il devient « M » pour rester juste une fois les tracés concaténés.
function Convert-PathData([string]$Data) {
    $builder = [Text.StringBuilder]::new()
    $command = ''
    $argument = 0
    $index = 0
    $leadingRelativeMove = $false
    while ($index -lt $Data.Length) {
        $character = [string]$Data[$index]
        if ($character -match '[\s,]') { $index++; continue }
        if ($character -cmatch '[MmLlHhVvCcSsQqTtAaZz]') {
            $leadingRelativeMove = $builder.Length -eq 0 -and $character -ceq 'm'
            $command = $character
            $argument = 0
            [void]$builder.Append($(if ($leadingRelativeMove) { ' M' } else { " $character" }))
            $index++
            continue
        }
        if ($command -in @('a', 'A') -and ($argument % 7) -in @(3, 4)) {
            [void]$builder.Append(" $character")
            $index++
            $argument++
            continue
        }
        if ($leadingRelativeMove -and $argument -eq 2) {
            # Les paires suivant le déplacement initial restent des tracés relatifs.
            [void]$builder.Append(' l')
            $leadingRelativeMove = $false
        }
        $match = $numberPattern.Match($Data, $index)
        if (-not $match.Success) { throw "Donnée de tracé illisible à la position $index : $Data" }
        [void]$builder.Append(' ' + (Format-Number ([double]::Parse($match.Value, $invariant))))
        $index += $match.Length
        $argument++
    }
    $builder.ToString().Trim()
}

function Convert-Points([string]$Points) {
    $values = @([regex]::Matches($Points, '[-+]?(?:\d+\.?\d*|\.\d+)') | ForEach-Object { [double]::Parse($_.Value, $invariant) })
    $parts = for ($i = 0; $i -lt $values.Count; $i += 2) { "$(Format-Number $values[$i]) $(Format-Number $values[$i + 1])" }
    'M ' + ($parts -join ' L ')
}

function Convert-Node([string]$Tag, $Attributes) {
    switch ($Tag) {
        'path' { return Convert-PathData $Attributes.d }
        'line' {
            return "M $(Format-Number (Read-Number $Attributes 'x1')) $(Format-Number (Read-Number $Attributes 'y1')) L $(Format-Number (Read-Number $Attributes 'x2')) $(Format-Number (Read-Number $Attributes 'y2'))"
        }
        { $_ -in 'circle', 'ellipse' } {
            $cx = Read-Number $Attributes 'cx'; $cy = Read-Number $Attributes 'cy'
            $rx = if ($Tag -eq 'circle') { Read-Number $Attributes 'r' } else { Read-Number $Attributes 'rx' }
            $ry = if ($Tag -eq 'circle') { $rx } else { Read-Number $Attributes 'ry' }
            $r = "$(Format-Number $rx) $(Format-Number $ry)"
            return "M $(Format-Number ($cx - $rx)) $(Format-Number $cy) A $r 0 1 0 $(Format-Number ($cx + $rx)) $(Format-Number $cy) A $r 0 1 0 $(Format-Number ($cx - $rx)) $(Format-Number $cy) Z"
        }
        'rect' {
            $x = Read-Number $Attributes 'x'; $y = Read-Number $Attributes 'y'
            $w = Read-Number $Attributes 'width'; $h = Read-Number $Attributes 'height'
            $rx = Read-Number $Attributes 'rx' (Read-Number $Attributes 'ry')
            $ry = Read-Number $Attributes 'ry' $rx
            if ($rx -le 0) { return "M $(Format-Number $x) $(Format-Number $y) H $(Format-Number ($x + $w)) V $(Format-Number ($y + $h)) H $(Format-Number $x) Z" }
            $r = "$(Format-Number $rx) $(Format-Number $ry)"
            return (@(
                "M $(Format-Number ($x + $rx)) $(Format-Number $y)",
                "H $(Format-Number ($x + $w - $rx))",
                "A $r 0 0 1 $(Format-Number ($x + $w)) $(Format-Number ($y + $ry))",
                "V $(Format-Number ($y + $h - $ry))",
                "A $r 0 0 1 $(Format-Number ($x + $w - $rx)) $(Format-Number ($y + $h))",
                "H $(Format-Number ($x + $rx))",
                "A $r 0 0 1 $(Format-Number $x) $(Format-Number ($y + $h - $ry))",
                "V $(Format-Number ($y + $ry))",
                "A $r 0 0 1 $(Format-Number ($x + $rx)) $(Format-Number $y) Z"
            ) -join ' ')
        }
        'polyline' { return Convert-Points $Attributes.points }
        'polygon' { return (Convert-Points $Attributes.points) + ' Z' }
        default { throw "Élément SVG non pris en charge: $Tag" }
    }
}

$source = "https://unpkg.com/lucide-static@$LucideVersion/icon-nodes.json"
Write-Host "Téléchargement de $source"
$nodes = (Invoke-WebRequest -Uri $source -UseBasicParsing).Content | ConvertFrom-Json

$lines = [Collections.Generic.List[string]]::new()
$lines.Add('<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"')
$lines.Add('                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">')
$lines.Add('')
$lines.Add('    <!--')
$lines.Add('        Generated by scripts/generate-lucide-icons.ps1 - do not edit by hand.')
$lines.Add("        Lucide icons v$LucideVersion (https://lucide.dev), ISC License.")
$lines.Add('        Copyright (c) Lucide Contributors 2022; portions Copyright (c) Cole Bemis 2013-2022 (Feather, MIT).')
$lines.Add('    -->')
$lines.Add('')

foreach ($entry in $icons.GetEnumerator()) {
    $icon = $nodes.($entry.Value)
    if ($null -eq $icon) { throw "Icône Lucide introuvable: $($entry.Value)" }
    $figures = foreach ($node in $icon) { Convert-Node $node[0] $node[1] }
    $lines.Add("    <!--  lucide:$($entry.Value)  -->")
    $lines.Add("    <PathGeometry x:Key=""$($entry.Key)"" Figures=""$($figures -join ' ')"" />")
}

$lines.Add('')
$lines.Add('</ResourceDictionary>')

$destinationPath = [IO.Path]::GetFullPath($Destination)
[IO.File]::WriteAllLines($destinationPath, $lines, [Text.UTF8Encoding]::new($true))
Write-Host "$($icons.Count) icônes Lucide écrites dans $destinationPath"
