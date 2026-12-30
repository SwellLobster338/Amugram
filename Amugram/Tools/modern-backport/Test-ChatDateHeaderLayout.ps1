$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
[xml]$source | Out-Null
foreach ($control in @(@('PinnedMessage','0'), @('CallbackQueryAnswerPanel','0'), @('ActionBar','1'), @('DateHeaderRelative','2'))) {
    $tag = [regex]::Match($source, '<[^>]*x:Name="' + [regex]::Escape($control[0]) + '"[^>]*>')
    if (-not $tag.Success -or $tag.Value -notmatch ('Grid.Row="' + [regex]::Escape($control[1]) + '"')) { throw "Unexpected overlay row for $($control[0])" }
}
if ($source -notmatch 'x:Name="DateHeader"[\s\S]{0,450}Background="\{ThemeResource PageHeaderBackgroundBrush\}"[\s\S]{0,180}BorderBrush="\{ThemeResource PageHeaderBackgroundBrush\}"') { throw 'Date chip needs an opaque theme-matched surface.' }
if ($source -notmatch 'x:Name="DateHeaderLabel"[^>]*Foreground="\{ThemeResource PageHeaderForegroundBrush\}"') { throw 'Date chip foreground must follow the active theme.' }
'PASS: pinned/callback/action/date layers have explicit row order and the date chip uses opaque theme-matched colors; ChatView XAML parses.'
