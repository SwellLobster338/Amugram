$ErrorActionPreference = 'Stop'

$viewPath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs'
$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $viewPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

$monthTemplate = $xaml.SelectSingleNode('//*[local-name()="GridView.ItemTemplateSelector"]/*[local-name()="MessageContentTemplateSelector"]/*[local-name()="MessageContentTemplateSelector.HeaderDateTemplate"]/*[local-name()="DataTemplate"]/*[local-name()="Border"]')
if ($monthTemplate -eq $null -or
    $monthTemplate.GetAttribute('HorizontalAlignment') -ne 'Stretch' -or
    $monthTemplate.GetAttribute('MinHeight') -ne '36' -or
    $monthTemplate.GetAttribute('Background') -ne '{StaticResource AmugramMobileSurfaceBrush}') {
    throw 'Month label must be a themed section header that stretches across the media grid.'
}

if ($null -eq $xaml.SelectSingleNode('//*[local-name()="GridView.GroupStyle"]/*[local-name()="GroupStyle"]/*[local-name()="GroupStyle.HeaderTemplate"]') -or
    $code -notmatch 'IsSourceGrouped = true' -or
    $code -notmatch 'IGroupSupportIncrementalLoading' -or
    $code -notmatch '_source.LoadMoreItemsAsync\(count\)' -or
    $code -notmatch 'message.Content is MessageHeaderDate\) return' -or
    $code -notmatch 'source.CollectionChanged \+= SourceChanged' -or
    $code -notmatch 'CreateMediaGroups' -or
    $viewPath -eq $null -or
    $xaml.OuterXml -match 'VariableSizedWrapGrid' -or
    $code -notmatch 'args\.ItemContainer\.Width\s*=\s*double\.NaN' -or
    $code -notmatch 'args\.ItemContainer\.Margin\s*=\s*new Thickness\(4\)') {
    throw 'Date items must span a grid row, while recycled photo/video containers must restore thumbnail sizing.'
}

Write-Output 'PASS: month header uses a full-width themed row; recycled image/video containers return to normal tile layout.'
