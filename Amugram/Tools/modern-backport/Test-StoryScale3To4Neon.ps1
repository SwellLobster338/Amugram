$ErrorActionPreference = 'Stop'

$mismatches = 0
foreach ($weight in @(1, 3, 5)) {
    for ($a = 0; $a -le 255; $a++) {
        for ($b = 0; $b -le 255; $b++) {
            $sum = (6 - $weight) * $a + $weight * $b
            $expected = [int][Math]::Floor(($sum + 3) / 6.0)
            # VQRDMULH_S16(input, 5462) as used by the ARM32 NEON helper.
            $actual = [int][Math]::Floor(($sum * 5462 + 16384) / 32768.0)
            if ($actual -ne $expected) {
                $mismatches++
                if ($mismatches -le 5) {
                    Write-Error "NEON reciprocal mismatch weight=$weight a=$a b=$b expected=$expected actual=$actual"
                }
            }
        }
    }
}
if ($mismatches -ne 0) { throw "Found $mismatches rounded-division mismatches." }

# Center positions for each destination phase are 1/6, 3/2 and 17/6
# source pixels. Verify pair base and fractional weights plus byte bounds.
$phaseWeights = @(1, 3, 5)
foreach ($sourceWidth in @(4, 8, 360, 720)) {
    $destinationWidth = [int](($sourceWidth / 4) * 3)
    if ($destinationWidth * 4 -ne $sourceWidth * 3) {
        throw "Width ratio failed for $sourceWidth."
    }
    for ($x = 0; $x -lt $destinationWidth; $x++) {
        $phase = $x % 3
        $sourceBase = [int][Math]::Floor($x / 3.0) * 4 + $phase
        if ($sourceBase -lt 0 -or $sourceBase + 1 -ge $sourceWidth) {
            throw "Horizontal source bounds failed width=$sourceWidth x=$x base=$sourceBase."
        }
        $centerSixths = 8 * $x + 1
        $centerFloor = [int][Math]::Floor($centerSixths / 6.0)
        $fractionSixths = $centerSixths - 6 * $centerFloor
        if ($sourceBase -ne $centerFloor -or $fractionSixths -ne $phaseWeights[$phase]) {
            throw "Horizontal center mapping failed width=$sourceWidth x=$x base=$sourceBase fraction=$fractionSixths."
        }
    }
}

foreach ($sourceHeight in @(4, 8, 640, 1280)) {
    $destinationHeight = [int](($sourceHeight / 4) * 3)
    for ($y = 0; $y -lt $destinationHeight; $y++) {
        $phase = $y % 3
        $sourceBase = [int][Math]::Floor($y / 3.0) * 4 + $phase
        if ($sourceBase -lt 0 -or $sourceBase + 1 -ge $sourceHeight) {
            throw "Vertical source bounds failed height=$sourceHeight y=$y base=$sourceBase."
        }
        $centerSixths = 8 * $y + 1
        $centerFloor = [int][Math]::Floor($centerSixths / 6.0)
        $fractionSixths = $centerSixths - 6 * $centerFloor
        if ($sourceBase -ne $centerFloor -or $fractionSixths -ne $phaseWeights[$phase]) {
            throw "Vertical center mapping failed height=$sourceHeight y=$y base=$sourceBase fraction=$fractionSixths."
        }
    }
}

Write-Output 'PASS: all NEON divide-by-six byte pairs and 4:3 plane coordinates are exact and in bounds.'
