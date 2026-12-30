$ErrorActionPreference = 'Stop'
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/Folders/FoldersPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/Folders/FoldersPage.xaml.cs'
[xml]$xaml = Get-Content -Raw $xamlPath
$code = Get-Content -Raw $codePath
$buttons = @($xaml.SelectNodes("//*[local-name()='ItemsRepeater' and @ItemsSource='{x:Bind ViewModel.Items}']/*[local-name()='ItemsRepeater.ItemTemplate']//*[local-name()='Button' and @Click='MoveFolder_Click']"))
if ($buttons.Count -ne 2) { throw "Expected two inline reorder buttons, found $($buttons.Count)" }
if ($buttons[0].GetAttribute('Tag') -ne 'Up' -or $buttons[1].GetAttribute('Tag') -ne 'Down') { throw 'Inline reorder directions are missing or out of order' }
foreach ($fragment in @('var border = args.Element as Border', 'var row = border?.Child as Grid',
    'moveUp.IsEnabled = index > 0', 'moveDown.IsEnabled = index >= 0 && index < ViewModel.Items.Count - 1',
    'await ViewModel.MoveFolderAsync(folder, direction)')) {
    if (!$code.Contains($fragment)) { throw "Missing inline reorder boundary or action $fragment" }
}
Write-Output 'Folders inline reorder checks passed'
