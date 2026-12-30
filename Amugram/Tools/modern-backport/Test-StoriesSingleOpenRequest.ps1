$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $appRoot 'Views/MainPage.xaml'
$codePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
[xml]$xaml = Get-Content -LiteralPath $xamlPath -Raw
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$stories = $xaml.SelectSingleNode('//*[@*[local-name()="Name"]="StoriesStrip"]')
if ($null -eq $stories -or $stories.GetAttribute('IsItemClickEnabled') -ne 'True' -or
    $stories.GetAttribute('ItemClick') -ne 'StoriesStrip_ItemClick') {
    throw 'The Stories ListView must use exactly one ItemClick open route.'
}

$cards = $stories.SelectNodes('.//*[local-name()="StackPanel" and @Width="72"]')
if ($cards.Count -ne 1 -or $cards[0].HasAttribute('Tapped')) {
    throw 'Story cards must not attach a second Tapped route alongside ListView.ItemClick.'
}
if ($code.Contains('StoriesStripCard_Tapped')) {
    throw 'The duplicate child tap handler must be removed from code-behind.'
}

$openRouteCount = [regex]::Matches($code, 'OpenActiveStorySequenceAsync\(active, storyInfo\.StoryId\)').Count
if ($openRouteCount -ne 1) {
    throw "Expected one active-story entry point; found $openRouteCount."
}

Write-Output 'PASS: one tap on a Stories card has a single ListView.ItemClick route and cannot dispatch duplicate GetStory requests.'
