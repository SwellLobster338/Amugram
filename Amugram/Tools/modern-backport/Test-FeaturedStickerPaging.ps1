$ErrorActionPreference = 'Stop'
$app = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'Amugram'
$model = [IO.File]::ReadAllText((Join-Path $app 'ViewModels\Settings\SettingsStickersTrendingViewModel.cs'))
$page = [IO.File]::ReadAllText((Join-Path $app 'Views\Settings\SettingsStickersFeaturedPage.xaml.cs'))
$xml = [Xml.XmlDocument]::new()
$xml.Load((Join-Path $app 'Views\Settings\SettingsStickersFeaturedPage.xaml'))
foreach ($token in @('ISupportIncrementalLoading', 'new GetTrendingStickerSets(new StickerTypeRegular(), _offset, PageSize)', '_offset += page.Sets.Count', '_offset < page.TotalCount', 'this[i].Id == set.Id', 'generation != _generation', 'update.StickerType is StickerTypeRegular', 'ApplyPrefix', 'RetryAsync', 'ShowInitialError', 'ShowMoreError')) {
    if (-not $model.Contains($token)) { throw "Featured sticker paging lacks $token" }
}
foreach ($state in @('IsInitialLoading', 'IsLoadingMore', 'IsEmpty', 'ShowInitialError', 'ShowMoreError')) {
    if ($xml.OuterXml -notmatch [regex]::Escape("ViewModel.Items.$state")) { throw "Missing featured sticker state $state" }
}
$prefix = $model.Substring($model.IndexOf('public void ApplyPrefix('))
if ($prefix.Contains('Clear();') -or -not $prefix.Contains('if (unchanged)') -or -not $prefix.Contains('Move(index,')) {
    throw 'Updating the trending prefix must preserve existing containers and scroll position.'
}
if ($page -notmatch 'ViewModel.Items.RetryAsync\(\)') { throw 'Retry must request the failed page.' }
Write-Output 'Featured sticker paging checks passed.'
