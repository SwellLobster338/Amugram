$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Chats'
$xaml = Get-Content (Join-Path $root 'ChatSharedMediaView.xaml') -Raw
[xml]$xml = $xaml
$fields = [regex]::Matches($xaml, '<controls:SearchTextBox\s+x:Name="Search(?:Files|Links|Music|Voice|Polls)"[\s\S]*?/>')
if ($fields.Count -ne 5) { throw 'Expected five search fields' }
$style = [regex]::Match($xaml, '<Style x:Key="SharedMediaSearchStyle"[\s\S]*?</Style>').Value
if ($style -notmatch 'MinHeight" Value="{StaticResource AmugramMobileTouchPreferred}' -or
    $style -notmatch 'Margin" Value="8,8,8,8"' -or
    $style -notmatch 'Padding" Value="0,0,8,0"' -or
    $style -notmatch 'VerticalContentAlignment" Value="Center"') {
    throw 'All shared-media search fields must use symmetric spacing and vertically centered text/placeholder content.'
}
foreach ($field in $fields) {
    if ($field.Value -notmatch 'Style="{StaticResource SharedMediaSearchStyle}"' -or $field.Value -match '\sMargin=') { throw 'Inconsistent search layout' }
}
if ($xaml -match 'x:Name="LoadMedia"' -or $xaml -match 'Load all media') {
    throw 'Shared media must load automatically without the removed manual load-all action.'
}
$code = Get-Content (Join-Path $root 'ChatSharedMediaView.xaml.cs') -Raw
if ($code -notmatch 'HeaderFiles\.Padding = HeaderLinks\.Padding = HeaderMusic\.Padding = HeaderVoice\.Padding = HeaderPolls\.Padding = new Thickness\(0\)') { throw 'All tab search hosts must use the same zero-padding baseline' }
if ($code -notmatch 'ReferenceEquals\(sender, ScrollingMedia\).*?MessageHeaderDate' -or
    $code -notmatch 'args\.ItemContainer\.Width = Math\.Max\(0, width - 24\)' -or
    $code -notmatch 'args\.ItemContainer\.Height = 32' -or
    $code -notmatch 'args\.ItemContainer\.Width = double\.NaN') {
    throw 'Month headings must span the media grid, while recycled thumbnail cells return to automatic sizing.'
}
Write-Output 'PASS: shared media search layout and XML'
