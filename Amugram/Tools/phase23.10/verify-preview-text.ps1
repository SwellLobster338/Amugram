$ErrorActionPreference = 'Stop'

# Exercise the actual pure method from the UWP source on the host. Minimal
# TDLib shape stubs let this check run without loading ARM32 WinRT binaries.
$helperPath = Join-Path $PSScriptRoot '../../Amugram/Controls/CustomEmojiInlineHelper.cs'
$helperSource = [IO.File]::ReadAllText($helperPath)
$methodStart = $helperSource.IndexOf('        public static string HideCustomEmojiFallbacks(')
$methodEnd = $helperSource.IndexOf('        public static void UpdateNameStatus(', $methodStart)
if ($methodStart -lt 0 -or $methodEnd -lt 0) { throw 'Preview method not found' }
$methodSource = $helperSource.Substring($methodStart, $methodEnd - $methodStart)
$typeSource = @'
using System;
using System.Collections.Generic;
public class FormattedText { public string Text; public List<TextEntity> Entities; }
public class TextEntity { public int Offset; public int Length; public object Type; }
public class TextEntityTypeCustomEmoji {}
public static class PreviewTextCheck {
'@ + $methodSource + '}'
Add-Type -TypeDefinition $typeSource

function Assert-Preview([string]$source, [string]$expected, [object[]]$ranges) {
    $formatted = [FormattedText]::new()
    $formatted.Text = $source
    $formatted.Entities = [Collections.Generic.List[TextEntity]]::new()
    foreach ($range in $ranges) {
        $entity = [TextEntity]::new()
        $entity.Offset = $range[0]
        $entity.Length = $range[1]
        $entity.Type = if ($range[2]) { [TextEntityTypeCustomEmoji]::new() } else { [object]::new() }
        $formatted.Entities.Add($entity)
    }
    $actual = [PreviewTextCheck]::HideCustomEmojiFallbacks($formatted)
    if ($actual -cne $expected) { throw "Preview mismatch: '$actual' != '$expected'" }
    if ($actual.Length -ne $source.Length) { throw 'UTF-16 length changed' }
}

$mixed = 'A🌷 B🙂 C👩‍💻D'
Assert-Preview $mixed 'A   B🙂 C     D' @(
    @($mixed.IndexOf('🌷'), 2, $true),
    @($mixed.IndexOf('👩‍💻'), 5, $true),
    @($mixed.IndexOf('🙂'), 2, $false)
)
Assert-Preview '😀X' '  X' (,@(0, 2, $true))
Assert-Preview 'abc🙂' 'abc🙂' @(@(-1, 2, $true), @(1, 2147483647, $true), @(99, 1, $true))
Assert-Preview 'ordinary 🙂 text' 'ordinary 🙂 text' @()
if ([PreviewTextCheck]::HideCustomEmojiFallbacks($null) -ne '') { throw 'Null text failed' }
Write-Output 'PASS: custom emoji masking, ordinary emoji, UTF-16 pairs/ZWJ, invalid ranges, null text'
