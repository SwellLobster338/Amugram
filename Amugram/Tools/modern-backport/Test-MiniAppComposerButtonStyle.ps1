$ErrorActionPreference = 'Stop'
$xaml = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml') -Raw
$start = $xaml.IndexOf('<controls:SimpleButton x:Name="ButtonOpenBotMainApp"')
$end = $xaml.IndexOf('</controls:SimpleButton>', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Mini App composer button is missing.' }
$button = $xaml.Substring($start, $end - $start)
foreach ($token in @('Click="OpenBotMainApp_Click"', 'Height="32" CornerRadius="16"',
    'Background="{ThemeResource TelegramBackgroundAccentBrush}"',
    'Foreground="White"', 'Stroke="White"', 'ButtonOpenBotMainAppText')) {
    if (!$button.Contains($token)) { throw "Missing composer button style contract: $token" }
}
Write-Output 'PASS: Mini App composer button uses a filled accent pill and contrasting labels.'
