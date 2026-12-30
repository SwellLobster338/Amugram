$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $appRoot 'Views/MainPage.xaml'
$codePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
try { [xml]$xaml = $xamlText }
catch { throw "MainPage.xaml is not valid XML: $_" }

$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$keyHandler = $xaml.SelectSingleNode("//*[@KeyDown='Search_KeyDown']", $ns)
$results = $xaml.SelectSingleNode("//*[@x:Name='DialogsSearchListView']", $ns)
if ($null -eq $keyHandler) { throw 'The global search keyboard handler is not wired.' }
if ($null -eq $results) { throw 'The global search result list was removed.' }
if ($results.GetAttribute('ItemsSource') -ne '{x:Bind ChatsResults.View, Mode=OneWay}') {
    throw 'The global search result list no longer uses the grouped chat search collection.'
}
foreach ($handler in @('ChoosingItemContainer', 'ContainerContentChanging', 'Loaded', 'Unloaded', 'SizeChanged')) {
    $name = $results.GetAttribute($handler)
    if ([string]::IsNullOrWhiteSpace($name) -or !$code.Contains($name)) {
        throw "The global search result list lost its production $handler lifecycle handler."
    }
}

$method = [regex]::Match($code, 'private async void Search_KeyDown\(object sender, KeyRoutedEventArgs e\)(?<body>[\s\S]*?)\n        }')
if (!$method.Success) { throw 'Search_KeyDown implementation is missing.' }
$body = $method.Groups['body'].Value
foreach ($contract in @('DialogsSearchListView', 'ChatsResults', 'ContainerFromIndex(index)', 'ListViewItemAutomationPeer(container)', 'invokeProv.Invoke()', 'e.Handled = true')) {
    if (!$body.Contains($contract)) { throw "Global search result keyboard navigation lost '$contract'." }
}
if (!$body.Contains('selectedItem = activeList.Items[index]') -or
    !$body.Contains('if (!invoked && selectedItem != null)') -or
    !$body.Contains('Navigate(selectedItem)')) {
    throw 'Enter must route a selected result directly when virtualization has not realized its ListViewItem container.'
}
if ($body.IndexOf('if (container != null)') -lt 0 -or $body.IndexOf('invokeProv.Invoke()') -lt $body.IndexOf('if (container != null)')) {
    throw 'Keyboard Enter must invoke only a realized result container.'
}

$contentMethod = [regex]::Match($code, 'private void DialogsSearchListView_ContainerContentChanging\(ListViewBase sender, ContainerContentChangingEventArgs args\)(?<body>[\s\S]*?)\n        }')
if (!$contentMethod.Success) { throw 'Global search result row hydration handler is missing.' }
$contentBody = $contentMethod.Groups['body'].Value
foreach ($contract in @('args.Phase == 0', 'args.Phase == 1', 'args.Phase == 2', 'title.Text = ViewModel.ProtoService.GetTitle(result.Chat)', 'result.User.GetFullName()', 'subtitle.TextHighlighters.Clear()')) {
    if (!$contentBody.Contains($contract)) { throw "Search result row recycling/hydration lost '$contract'." }
}

$collectionPath = Join-Path $appRoot 'Collections/SearchChatsCollection.cs'
$collection = [IO.File]::ReadAllText((Resolve-Path $collectionPath))
foreach ($contract in @(
    'private readonly HashSet<long> _chats = new HashSet<long>();',
    'private readonly HashSet<long> _remoteChats = new HashSet<long>();',
    'if (!_chats.Add(id)',
    'if (_chats.Contains(id) || !_remoteChats.Add(id))'
)) {
    if (!$collection.Contains($contract)) { throw "Global search must suppress duplicate local/remote chat rows: missing '$contract'." }
}

Write-Output 'PASS: global search binding, row lifecycle, Enter routing, and local/remote result deduplication.'
Write-Output 'SOURCE-ONLY: device checks do not prove complete remote result ordering or Up/Down input; screenshots and runtime checks are tracked separately.'
