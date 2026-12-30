$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent | Split-Path -Parent
$viewModelPath = Join-Path $root 'Amugram\ViewModels\StickerSetViewModel.cs'
$popupPath = Join-Path $root 'Amugram\Views\Popups\StickerSetPopup.xaml'
$popupCodePath = Join-Path $root 'Amugram\Views\Popups\StickerSetPopup.xaml.cs'
$installedPagePath = Join-Path $root 'Amugram\Views\Settings\SettingsStickersPage.xaml'
$installedPageCodePath = Join-Path $root 'Amugram\Views\Settings\SettingsStickersPage.xaml.cs'
$featuredPagePath = Join-Path $root 'Amugram\Views\Settings\SettingsStickersFeaturedPage.xaml'
$featuredPageCodePath = Join-Path $root 'Amugram\Views\Settings\SettingsStickersFeaturedPage.xaml.cs'
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$popupCode = [IO.File]::ReadAllText((Resolve-Path $popupCodePath))
$installedPage = [IO.File]::ReadAllText((Resolve-Path $installedPagePath))
$installedPageCode = [IO.File]::ReadAllText((Resolve-Path $installedPageCodePath))
$featuredPage = [IO.File]::ReadAllText((Resolve-Path $featuredPagePath))
$featuredPageCode = [IO.File]::ReadAllText((Resolve-Path $featuredPageCodePath))

$xml = [Xml.XmlDocument]::new()
$xml.Load((Resolve-Path $popupPath))
if ($popup -match 'HorizontalTextAlignment=') {
    throw 'The target Windows 10 Mobile XAML runtime does not support TextBlock.HorizontalTextAlignment; use TextAlignment.'
}

foreach ($required in @(
    'IsLoadingStickerSet = true;',
    'private void ApplyStickerSet(StickerSet stickerSet)',
    'IsLoadingStickerSet = false;',
    'private void ApplyNotFound()',
    'HasError = true;',
    'HasError = false;',
    'catch (System.Exception ex)',
    'ApplyNotFound();',
    'stickerSet.request.exception type=',
    'Title = LocaleService.Current.GetString("ChooseStickerSetNotFound")',
    'public void ResetRequestState()'
)) {
    if (-not $viewModel.Contains($required)) { throw "Sticker set ViewModel lacks loading-state contract: $required" }
}

if (($popupCode.Split('ViewModel.ResetRequestState()').Count - 1) -ne 2) {
    throw 'Both sticker-set popup entry points must reset loading/error state.'
}
if ($popup -notmatch 'IsLoadingStickerSet, Mode=OneWay' -or $popup -notmatch 'ViewModel.HasError, Mode=OneWay') {
    throw 'Sticker popup must show distinct loading and error states.'
}
if ($popup -notmatch 'ChooseStickerSetNotFoundInfo' -or $popup -notmatch 'ChooseStickerSetNotFound') {
    throw 'Sticker popup error state must use localized not-found strings.'
}
if ($popup -match 'Visibility="\{x:Bind ViewModel\.IsLoading,') {
    throw 'Sticker fetch indicator must not reuse the Add Sticker action loading state.'
}
if ($installedPage -notmatch 'IsItemClickEnabled="True"' -or $installedPageCode -notmatch 'StickerSetOpenCommand\.Execute\(e\.ClickedItem\)') {
    throw 'Installed sticker rows must route item clicks to the sticker-set opener.'
}
if ($featuredPage -notmatch 'IsItemClickEnabled="True"' -or $featuredPageCode -notmatch 'ShowAsync\(stickerSet\.Id\)' -or $featuredPageCode -notmatch 'stickers\.featured\.itemClick') {
    throw 'Featured sticker rows must route item clicks to the sticker popup and trace the event boundary.'
}
foreach ($required in @('stickerPopup.show.request source=id','stickerPopup.load.begin source=id','stickerPopup.dialog.await source=','stickerPopup.dialog.completed source=')) {
    if (-not $popupCode.Contains($required)) { throw "Sticker popup diagnostics lack route marker: $required" }
}

foreach ($language in @('ru', 'en')) {
    $resourcePath = Join-Path $root "Amugram\Strings\$language\Resources.resw"
    $resource = [Xml.XmlDocument]::new()
    $resource.Load((Resolve-Path $resourcePath))
    foreach ($key in @('ChooseStickerSetNotFound', 'ChooseStickerSetNotFoundInfo', 'Loading')) {
        if (-not $resource.SelectSingleNode("/root/data[@name='$key']")) {
            throw "Missing $key in $language resources."
        }
    }
}

Write-Output 'Sticker set popup loading/error state checks passed.'
