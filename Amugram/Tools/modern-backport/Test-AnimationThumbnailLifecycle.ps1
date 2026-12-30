$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/AnimationContent.xaml.cs')
foreach ($fragment in @('_thumbnailGeneration++', 'generation == _thumbnailGeneration', 'ReferenceEquals(message, _message)', 'GetContent(message.Content)?.Thumbnail?.File?.Id == file.Id', 'message.IsSecret()', 'new BitmapImage(UriEx.GetLocal(file.Local.Path))')) {
    if (-not $source.Contains($fragment)) { throw "Missing animation thumbnail contract $fragment" }
}
'Animation thumbnail lifecycle contracts passed.'
