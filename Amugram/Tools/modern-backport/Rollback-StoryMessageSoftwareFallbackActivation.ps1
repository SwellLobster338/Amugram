[CmdletBinding(SupportsShouldProcess=$true)]
param([string]$ProjectRoot = (Join-Path $PSScriptRoot '../../Amugram'))

$ErrorActionPreference = 'Stop'
$path = Join-Path $ProjectRoot 'Controls/Messages/Content/StoryContent.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$fieldPattern = '(?m)^\s*private Image _storyPlaceholder;\r?\n'
$blockPattern = '(?ms)^\s*// Keep the already loaded card poster over the software surface until\r?\n.*?^\s*surface\.Children\.Add\(_storyPlaceholder\);\r?\n'
if ($source -notmatch $fieldPattern -or $source -notmatch $blockPattern) {
    throw 'Rollback stopped: expected placeholder field or UI block was changed.'
}
$source = [regex]::Replace($source, $fieldPattern, '', 1)
$source = [regex]::Replace($source, $blockPattern, '', 1)
$source = [regex]::Replace($source, '(?m)^\s*softwarePlayer\.Visibility = Visibility\.Visible;\r?\n', '', 1)
$source = [regex]::Replace($source, '(?m)^\s*if \(_storyPlaceholder != null\) _storyPlaceholder\.Visibility = Visibility\.Collapsed;\r?\n', '', 1)
$source = [regex]::Replace($source, '(?m)^\s*_storyPlaceholder = null;\r?\n', '', 1)
if ($source.Contains('_storyPlaceholder')) { throw 'Rollback stopped: placeholder references remain.' }
if ($PSCmdlet.ShouldProcess($path, 'Restore collapsed message story decoder fallback')) {
    [IO.File]::WriteAllText($path, $source, [Text.UTF8Encoding]::new($false))
}
'Rollback complete: restored the previous message story fallback behavior.'
