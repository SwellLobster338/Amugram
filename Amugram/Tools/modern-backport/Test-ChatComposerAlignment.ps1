$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
[xml]$view = Get-Content -Raw $path
$field = $view.SelectSingleNode('//*[@*[local-name()="Name"]="TextField"]')
if (!$field -or $field.GetAttribute('VerticalContentAlignment') -ne 'Top' -or $field.GetAttribute('TextWrapping') -ne 'Wrap') {
    throw 'The multiline composer must align text to the top and wrap.'
}
if ($field.GetAttribute('ScrollViewer.VerticalScrollMode') -ne 'Enabled' -or
    $field.GetAttribute('ScrollViewer.VerticalScrollBarVisibility') -ne 'Auto' -or
    $field.GetAttribute('ScrollViewer.HorizontalScrollMode') -ne 'Disabled') {
    throw 'Long drafts must scroll vertically without horizontal scrolling.'
}
Write-Output 'Chat composer alignment OK'
