$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Common/LatexReadableFormatter.cs'
Add-Type -TypeDefinition ([IO.File]::ReadAllText($sourcePath)) -Language CSharp

function Assert-Formatted([string]$Source, [string]$Expected) {
    $result = ''
    if (-not [Amugram.Common.LatexReadableFormatter]::TryFormat($Source, [ref]$result)) {
        throw "Expected supported LaTeX expression: $Source"
    }
    if ($result -cne $Expected) { throw "Unexpected rendering for '$Source'. Got '$result', expected '$Expected'." }
}

Assert-Formatted '\frac{a}{b}' 'a⁄b'
Assert-Formatted '\frac{a+b}{2}' '(a+b)⁄2'
Assert-Formatted '\sqrt{x^2+1}' '√(x²+1)'
Assert-Formatted 'x_1^2' 'x₁²'
$integral = '\int_0^{\infty} e^{-x^2}\,dx = \frac{\sqrt{\pi}}{2}'
Assert-Formatted $integral '∫₀⁽∞⁾ e⁽−x²⁾ dx = √(π)⁄2'
$integralResult = ''
[void][Amugram.Common.LatexReadableFormatter]::TryFormat($integral, [ref]$integralResult)
if ($integralResult.Contains('^') -or $integralResult.Contains('_')) {
    throw 'Supported inline and block math must not leak LaTeX script markers.'
}
Assert-Formatted '\alpha \leq \beta \to \gamma' 'α ≤ β → γ'

$unsupported = '\begin{matrix}a&b\\c&d\end{matrix}'
$fallback = ''
if ([Amugram.Common.LatexReadableFormatter]::TryFormat($unsupported, [ref]$fallback) -or $fallback -cne $unsupported) {
    throw 'Unsupported matrix syntax must request exact-source fallback.'
}
$malformed = '\frac{a}{b'
if ([Amugram.Common.LatexReadableFormatter]::TryFormat($malformed, [ref]$fallback) -or $fallback -cne $malformed) {
    throw 'Malformed syntax must request exact-source fallback.'
}
if ([Amugram.Common.LatexReadableFormatter]::TryFormat(('x' * 4097), [ref]$fallback)) {
    throw 'Oversized input must be rejected before formatting.'
}
'PASS: fractions, roots, scripts, Greek symbols, bounds, and exact fallback for unsupported/malformed input.'
