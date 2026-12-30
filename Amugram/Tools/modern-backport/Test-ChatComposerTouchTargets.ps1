$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
[xml]$source | Out-Null
$names = @('ButtonScheduled', 'ButtonSilent', 'ButtonTimer', 'ButtonCommands', 'ButtonMarkup')
foreach ($name in $names) {
    $match = [regex]::Match($source, '<[^>]*x:Name="' + [regex]::Escape($name) + '"[^>]*>')
    if (-not $match.Success) { throw "Composer control missing: $name" }
    foreach ($dimension in @('MinWidth', 'MinHeight')) {
        if ($match.Value -notmatch [regex]::Escape($dimension + '="{StaticResource TelegramToolBarHeight}"')) {
            throw "$name needs a shared 48px $dimension touch target."
        }
    }
}
if ([IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Themes/Accent.xaml'))) -notmatch '<x:Double x:Key="TelegramToolBarHeight">48</x:Double>') { throw 'Expected composer touch target changed.' }
'PASS: composer secondary actions have 48x48 minimum touch targets; ChatView XAML parses.'
