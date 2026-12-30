$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $app 'Views/Settings/SettingsStickersPage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsStickersPage.xaml.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
try { [xml]$xaml = $xamlText } catch { throw "SettingsStickersPage.xaml is invalid: $_" }

$masks = $xaml.SelectSingleNode("//*[local-name()='BadgeButton' and @Click='Masks_Click']")
if ($null -eq $masks) { throw 'Masks navigation tile is missing.' }
$masksGlyph = $masks.SelectSingleNode(".//*[local-name()='FontIcon']")
if ($null -eq $masksGlyph -or $masksGlyph.GetAttribute('Glyph') -ne [string][char]0xE76E) {
    throw 'Masks tile must use the Emoji glyph supported by the Windows 10 Mobile 15063 symbol font; E997 renders as a missing-glyph box on Lumia 640.'
}
$card = $masks.ParentNode
if ($card.GetAttribute('Grid.Column') -ne '{x:Bind MasksColumn(ViewModel.ArchivedStickersCount), Mode=OneWay}' -or
    $card.GetAttribute('Grid.ColumnSpan') -ne '{x:Bind MasksColumnSpan(ViewModel.ArchivedStickersCount), Mode=OneWay}' -or
    $card.GetAttribute('Margin') -ne '{x:Bind MasksCardMargin(ViewModel.ArchivedStickersCount), Mode=OneWay}') {
    throw 'Masks tile must reflow into the free full-width row when there are no archived sticker sets.'
}
foreach ($contract in @(
    'public int MasksColumn(int archivedStickerCount)',
    'return archivedStickerCount > 0 ? 1 : 0;',
    'public int MasksColumnSpan(int archivedStickerCount)',
    'return archivedStickerCount > 0 ? 1 : 2;',
    'public Thickness MasksCardMargin(int archivedStickerCount)',
    'archivedStickerCount > 0 ? new Thickness(4, 0, 0, 0) : new Thickness(0)')) {
    if (-not $code.Contains($contract)) { throw "Dynamic masks tile layout contract missing: $contract" }
}

$archived = Join-Path $app 'Views/Settings/SettingsStickersArchivedPage.xaml'
try { [xml]([IO.File]::ReadAllText((Resolve-Path $archived))) | Out-Null } catch { throw "Archived stickers page XAML is invalid: $_" }

'PASS: Masks tile fills the available row with zero archived sets and returns to a two-tile row when archives exist.'
