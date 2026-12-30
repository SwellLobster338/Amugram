$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '../../Amugram'
foreach($name in @('Views/ChatsPage.xaml','Views/ChatsPage.xaml.cs','Views/SettingsPage.xaml')){
 $text=[IO.File]::ReadAllText((Join-Path $root $name))
 if($text -match 'TranslateX,System|ConfigureViewportGestures|CapturePointer'){throw "Competing touch owner in $name"}
}
$xaml=[IO.File]::ReadAllText((Join-Path $root 'Views/MainPage.xaml'))
if($xaml -notmatch 'x:Name="FolderPager"[^>]+HeaderlessPivotStyle'){throw 'Native pager missing'}
'PASS: native Pivot owns the full viewport; rows and blank area no longer have competing gesture handlers.'
