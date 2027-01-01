param(
    [Parameter(Mandatory)][string]$ControlScript,
    [Parameter(Mandatory)][string]$HomeReference,
    [Parameter(Mandatory)][string]$ChatReference,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][int]$TargetX,
    [Parameter(Mandatory)][int]$TargetY,
    [ValidateRange(1,10)][int]$Runs = 3
)

# Run only from the chat list, targeting a previously read chat. Reference
# screenshots must show the same device, theme, chat and viewport. Timings
# include capture and input latency. Pixel matching estimates visual readiness.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$homeImage = [Drawing.Bitmap]::new((Resolve-Path $HomeReference).Path)
$chatImage = [Drawing.Bitmap]::new((Resolve-Path $ChatReference).Path)

function Get-RegionDifference($first, $second, $x1, $y1, $x2, $y2) {
    $sum = 0.0
    $count = 0
    for ($y = $y1; $y -lt $y2; $y += 5) {
        for ($x = $x1; $x -lt $x2; $x += 5) {
            $a = $first.GetPixel($x, $y)
            $b = $second.GetPixel($x, $y)
            $sum += ([Math]::Abs([int]$a.R - [int]$b.R) +
                [Math]::Abs([int]$a.G - [int]$b.G) +
                [Math]::Abs([int]$a.B - [int]$b.B)) / 3.0
            $count++
        }
    }
    return $sum / $count
}

$results = @()
try {
    if ($homeImage.Width -ne 450 -or $homeImage.Height -ne 800 -or
        $chatImage.Width -ne 450 -or $chatImage.Height -ne 800) {
        throw 'Expected 450x800 WpMirror reference frames.'
    }
    foreach ($run in 1..$Runs) {
        $frame = Join-Path $OutputDirectory "chat-$run.png"
        $homeFrame = Join-Path $OutputDirectory 'home-check.png'
        & $ControlScript -Action Screenshot -OutputPath $homeFrame | Out-Null
        $current = [Drawing.Bitmap]::new((Resolve-Path $homeFrame).Path)
        try {
            if ((Get-RegionDifference $current $homeImage 10 32 190 58) -gt 20) {
                throw 'Chat list not confirmed. No tap performed.'
            }
        } finally { $current.Dispose() }
        $timer = [Diagnostics.Stopwatch]::StartNew()
        & $ControlScript -Action Touch -X1 $TargetX -Y1 $TargetY | Out-Null
        $header = $null
        $content = $null
        while ($timer.Elapsed.TotalSeconds -lt 25) {
            & $ControlScript -Action Screenshot -OutputPath $frame | Out-Null
            $current = [Drawing.Bitmap]::new((Resolve-Path $frame).Path)
            try {
                if ((Get-RegionDifference $current $chatImage 80 28 260 55) -lt 15 -and
                    (Get-RegionDifference $current $chatImage 10 703 440 748) -lt 35) {
                    if ($null -eq $header) { $header = $timer.Elapsed.TotalSeconds }
                    if ((Get-RegionDifference $current $chatImage 20 85 430 680) -lt 45) {
                        $content = $timer.Elapsed.TotalSeconds
                        break
                    }
                }
            } finally { $current.Dispose() }
        }
        $results += [pscustomobject]@{
            Run = $run
            HeaderSeconds = if ($null -ne $header) { [math]::Round($header, 2) } else { $null }
            ContentSeconds = if ($null -ne $content) { [math]::Round($content, 2) } else { $null }
        }
        if ($null -eq $header) { throw 'Target chat not confirmed. Navigation stopped.' }
        & $ControlScript -Action Key -KeyName Back | Out-Null
        Start-Sleep 2
    }
    $results | ConvertTo-Json | Set-Content (Join-Path $OutputDirectory 'times.json') -Encoding utf8
    $results
} finally {
    $homeImage.Dispose()
    $chatImage.Dispose()
}
