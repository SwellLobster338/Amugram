$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs')
$xaml = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml')
foreach ($fragment in @('class ChatSharedMediaTab : INotifyPropertyChanged', 'PropertyChangedEventHandler PropertyChanged', 'nameof(Subtitle)', '_dispatcher.HasThreadAccess')) {
    if (-not $source.Contains($fragment)) { throw "Missing shared media tab notification: $fragment" }
}
if ($xaml -notmatch 'Subtitle, Mode=OneWay') { throw 'Tab subtitle must use a live binding.' }
Write-Output 'Shared media tab notification checks passed.'
