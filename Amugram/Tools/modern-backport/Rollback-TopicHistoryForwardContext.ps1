$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$source = $source.Replace('            public string Context { get; set; }' + "`r`n", '')
$source = $source.Replace('            public Visibility ContextVisibility { get; set; }' + "`r`n", '')
$source = $source.Replace("<TextBlock Text='{Binding Context}' Visibility='{Binding ContextVisibility}' FontSize='12' Foreground='{ThemeResource SystemControlHighlightAccentBrush}' TextTrimming='CharacterEllipsis' Margin='0,0,0,3'/>", '')
$source = $source.Replace('                var context = CreateContextText(Service, message);' + "`r`n", '')
$source = $source.Replace('Context = context, ContextVisibility = string.IsNullOrEmpty(context) ? Visibility.Collapsed : Visibility.Visible, ', '')
$start = $source.IndexOf('        private static string CreateContextText(')
if ($start -lt 0) { throw 'Forward context helper not found; source was not modified.' }
$next = $source.IndexOf('        private ImageSource GetCachedMediaThumbnail(', $start)
if ($next -lt 0) { throw 'Helper boundary not found; source was not modified.' }
$source = $source.Remove($start, $next - $start)
if ($source -match '\bContextVisibility\b|\bCreateContextText\b|Binding Context') { throw 'Rollback precondition failed; no write performed.' }
[IO.File]::WriteAllText((Resolve-Path $path), $source, [Text.UTF8Encoding]::new($true))
foreach ($lang in @('en','ru')) {
    $resourcePath = Join-Path $PSScriptRoot ("../../Amugram/Strings/{0}/Additional.resw" -f $lang)
    $resource = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
    $resource = [regex]::Replace($resource, '\s*<data name="TopicHistoryForwardContext".*?</data>', '')
    [IO.File]::WriteAllText((Resolve-Path $resourcePath), $resource, [Text.UTF8Encoding]::new($true))
}
'Forward context rolled back; committed captions and thumbnails remain.'