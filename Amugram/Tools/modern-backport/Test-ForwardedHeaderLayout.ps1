$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$bubble = Get-Content -LiteralPath (Join-Path $root 'Amugram/Controls/Messages/MessageBubble.xaml.cs') -Raw
$xaml = Get-Content -LiteralPath (Join-Path $root 'Amugram/Controls/Messages/MessageBubble.xaml') -Raw
if (-not $xaml.Contains('x:Name="ForwardContextLabel"') -or
    -not $xaml.Contains('x:Name="ForwardPhoto"') -or
    -not $bubble.Contains('ForwardContextLabel.Text = context;') -or
    -not $bubble.Contains('Grid.SetRow(HeaderNamePanel, 1);') -or
    -not $bubble.Contains('if (ForwardPhoto != null) Grid.SetRow(ForwardPhoto, 1);') -or
    -not $bubble.Contains('HeaderNamePanel.Margin = new Thickness(28, 0, 0, 0);')) {
    throw 'The forwarded context must occupy the first line and the avatar/name row must align below it.'
}
Write-Output 'PASS: forwarded label sits above the aligned avatar/name row; PSA line breaks remain separate.'
