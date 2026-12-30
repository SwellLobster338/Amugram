$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..\Amugram\Views\Chats'
$xaml = [IO.File]::ReadAllText((Join-Path $root 'ChatSharedMediaView.xaml'))
$source = [IO.File]::ReadAllText((Join-Path $root 'ChatSharedMediaView.xaml.cs'))
$grid = [regex]::Match($xaml, '(?s)<controls:SelectGridView\s+x:Name="ScrollingMedia".*?</controls:SelectGridView>').Value
foreach ($token in @('CreateMediaGroups(ViewModel.Media)', '<GridView.GroupStyle>', '<GroupStyle.HeaderTemplate>', 'RowsOrColumns="4"', '<ItemsWrapGrid')) {
    if (-not $grid.Contains($token)) { throw "Missing media layout contract: $token" }
}
foreach ($token in @('IsSourceGrouped = true', 'message.Content is MessageHeaderDate', 'new MediaMonth', 'group.Insert(position, message)', 'args.InRecycleQueue')) {
    if (-not $source.Contains($token)) { throw "Missing media grouping contract: $token" }
}
Write-Output 'PASS: shared media uses month groups and four-column tiles'

$vm = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '..\..\Amugram\ViewModels\Chats\ChatSharedMediaViewModel.cs')))
foreach ($contract in @('var changed = _chat?.Id != value?.Id', 'Media = null;', 'Files = null;', 'Links = null;', 'Music = null;', 'Voice = null;', 'Polls = null;', 'if (value != null) Find(new SearchMessagesFilterPhotoAndVideo(), null);', 'StartMediaLoad(Media)')) {
    if (!$vm.Contains($contract)) { throw "Missing profile media lifecycle contract: $contract" }
}

[xml]$view = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '..\..\Amugram\Views\Chats\ChatSharedMediaView.xaml')))
$ns = [Xml.XmlNamespaceManager]::new($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$header = $view.SelectSingleNode('//x:GridView[@x:Name="ScrollingMedia"]', $ns)
if (!$header) {
    $header = $view.SelectSingleNode('//*[@*[local-name()="Name" and .="ScrollingMedia"]]')
}
$template = $header.SelectSingleNode('.//x:GroupStyle.HeaderTemplate/x:DataTemplate', $ns)
if (!$template -or $template.FirstChild.LocalName -ne 'TextBlock' -or $template.FirstChild.HasAttribute('Background')) {
    throw 'Month header must be plain themed text without a background.'
}
