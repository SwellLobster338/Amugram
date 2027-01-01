$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$xaml = Get-Content (Join-Path $root 'Amugram/Views/ChatView.xaml') -Raw
$code = Get-Content (Join-Path $root 'Amugram/Views/ChatView.xaml.cs') -Raw
$model = Get-Content (Join-Path $root 'Amugram/ViewModels/DialogViewModel.cs') -Raw

if ($xaml -notmatch '(?s)<ScrollViewer\s+x:Name="BotIntroScrollViewer"\s+x:Load="\{x:Bind IsBotIntroVisible\(ViewModel.BotIntroVisibility\), Mode=OneWay\}"') {
    throw 'Bot introduction scroll viewer must be deferred until visible.'
}
if ($code -notmatch 'bool IsBotIntroVisible\(Visibility visibility\)\s*=>\s*visibility == Visibility.Visible') {
    throw 'Deferred loading must follow the existing visibility state.'
}
if ($model -notmatch 'RaisePropertyChanged\(\(\) => BotIntroVisibility\)') {
    throw 'Bot introduction visibility must notify bindings.'
}
if ($xaml -notmatch 'common:TextBlockHelper.FormattedText="\{x:Bind ViewModel.BotIntroDescription, Mode=OneWay\}"' -or
    $xaml -notmatch 'ImageSource="\{x:Bind ViewModel.BotIntroImage, Mode=OneWay\}"') {
    throw 'Bot introduction text and image bindings must remain intact.'
}
Write-Output 'PASS: bot introduction is deferred and retains visibility, text and image bindings.'
