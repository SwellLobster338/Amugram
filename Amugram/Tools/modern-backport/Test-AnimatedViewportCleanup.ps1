$ErrorActionPreference = 'Stop'
foreach ($name in @('AnimatedListHandler.cs', 'AnimatedRepeaterHandler.cs')) {
    $source = Get-Content -Raw (Join-Path $PSScriptRoot "../../Amugram/Common/$name")
    if (-not $source.Contains('Play(animations, !intermediate);') -or $source.Contains('if (animations.Count > 0)')) {
        throw "$name skips cleanup for an empty viewport."
    }
    if (-not $source.Contains('!ReferenceEquals(_old[key].Container, news[key].Container)')) {
        throw "$name does not retire players from recycled containers."
    }
}
'Animated viewport cleanup contracts passed.'
