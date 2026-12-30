$ErrorActionPreference = 'Stop'

$main = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$mainXaml = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'))
$list = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/ChatsListView.cs'))
$chatsViewModel = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/ChatsViewModel.cs'))

foreach ($required in @(
    'private bool _startupFirstChatModelLogged;',
    'private bool _startupFirstChatContainerLogged;',
    'private bool _startupFirstMainPositionLogged;',
    'Main.chatlist.firstMainPosition.update',
    'Main.chatlist.firstModel.available count=',
    'Main.chatlist.firstContainer.phase0 count=',
    'Main.navigatedTo.initialize.begin',
    'Main.navigatedTo.initialize.done',
    'Main.navigatedTo.folderPager.begin',
    'Main.navigatedTo.folderPager.done',
    'Main.initialize.archiveUpdate.begin',
    'Main.initialize.archiveUpdate.done',
    'Main.folderPager.homeItems.resolve.begin',
    'Main.folderPager.homeItems.resolve.done count=',
    'Main.folderPager.homeItemsSource.begin count=',
    'Main.folderPager.homeItemsSource.done count=',
    'Main.list.attach.items.resolve.begin',
    'Main.list.attach.items.resolve.done count=',
    'Main.list.attach.itemsSource.begin count=',
    'Main.list.attach.itemsSource.done count=',
    'chatlist.phase0.first.begin',
    'chatlist.phase0.first.end',
    'chatlist.firstRow.rendering'
)) {
    if (-not ($main + $list).Contains($required)) {
        throw "Missing bounded startup hydration marker: $required"
    }
}

$reconnectStart = $main.IndexOf('private void ReconnectChatList()', [StringComparison]::Ordinal)
$reconnectEnd = $main.IndexOf('private void Chats_PropertyChanged(', $reconnectStart, [StringComparison]::Ordinal)
$reconnect = $main.Substring($reconnectStart, $reconnectEnd - $reconnectStart)
if ($reconnect -notmatch 'if \(!_startupFirstChatModelLogged && items\.Count > 0\)' -or
    $reconnect -notmatch '_startupFirstChatModelLogged = true;') {
    throw 'The first bindable chat model marker must be emitted once, only after data is present.'
}

$rebuildStart = $main.IndexOf('private void RebuildFolderPager()', [StringComparison]::Ordinal)
$rebuildEnd = $main.IndexOf('private void FolderPager_SelectionChanged(', $rebuildStart, [StringComparison]::Ordinal)
$rebuild = $main.Substring($rebuildStart, $rebuildEnd - $rebuildStart)
if ($rebuild -notmatch 'if \(!Equals\(_homeChatsList\.DisplayedChatList, first\)\)[\s\S]*?_homeChatsList\.DisplayedChatList = first;' -or
    $rebuild -notmatch 'var firstItems = ViewModel\.Chats\.GetFolderItems\(first\);[\s\S]*?if \(!ReferenceEquals\(_homeChatsList\.ItemsSource, firstItems\)\)[\s\S]*?_homeChatsList\.ItemsSource = firstItems;') {
    throw 'Rebuilding the initial folder pager must not reset its existing chat-list source.'
}

$positionStart = $main.IndexOf('public void Handle(UpdateChatPosition update)', [StringComparison]::Ordinal)
$positionEnd = $main.IndexOf('public void Handle(UpdateChatIsMarkedAsUnread update)', $positionStart, [StringComparison]::Ordinal)
$positionHandler = $main.Substring($positionStart, $positionEnd - $positionStart)
if ($positionHandler -notmatch 'if \(!_startupFirstMainPositionLogged && update\?\.Position\?\.List is ChatListMain\)' -or
    $positionHandler -notmatch '_startupFirstMainPositionLogged = true;') {
    throw 'The first main-list position update marker must be emitted once.'
}

$containerStart = $main.IndexOf('private void HomeChatsList_StartupFirstChatRowPopulating(', [StringComparison]::Ordinal)
$containerEnd = $main.IndexOf('private void StartupChats_FirstRowRendering(', $containerStart, [StringComparison]::Ordinal)
$container = $main.Substring($containerStart, $containerEnd - $containerStart)
if ($container -notmatch 'if \(!_startupFirstChatContainerLogged\)' -or
    $container -notmatch '_startupFirstChatContainerLogged = true;' -or
    $container -notmatch 'Main\.chatlist\.firstContainer\.phase0 count=') {
    throw 'The first container phase-0 marker must be one-shot and remain on the existing gate callback.'
}

if ($main -notmatch 'if \(\+\+_startupChatsRenderingPasses < 2\) return;' -or
    $main -notmatch 'public double StartupChatsMaxHeight => _startupChatsGateActive' -or
    $mainXaml -notmatch 'MaxHeight="\{x:Bind StartupChatsMaxHeight, Mode=OneWay\}"') {
    throw 'Hydration tracing must keep the first-row gate and apply its viewport cap before XAML realization.'
}

$navigatedToStart = $main.IndexOf('protected override void OnNavigatedTo(NavigationEventArgs e)', [StringComparison]::Ordinal)
$activateStart = $main.IndexOf('public async void Activate(string parameter)', $navigatedToStart, [StringComparison]::Ordinal)
$navigatedTo = $main.Substring($navigatedToStart, $activateStart - $navigatedToStart)
if ($navigatedTo.IndexOf('Main.navigatedTo.initialize.begin', [StringComparison]::Ordinal) -gt
        $navigatedTo.IndexOf('Initialize();', [StringComparison]::Ordinal) -or
    $navigatedTo.IndexOf('Initialize();', [StringComparison]::Ordinal) -gt
        $navigatedTo.IndexOf('Main.navigatedTo.initialize.done', [StringComparison]::Ordinal) -or
    $navigatedTo.IndexOf('Main.navigatedTo.folderPager.begin', [StringComparison]::Ordinal) -gt
        $navigatedTo.IndexOf('RebuildFolderPager();', [StringComparison]::Ordinal) -or
    $navigatedTo.IndexOf('RebuildFolderPager();', [StringComparison]::Ordinal) -gt
        $navigatedTo.IndexOf('Main.navigatedTo.folderPager.done', [StringComparison]::Ordinal)) {
    throw 'Navigation timing markers must bracket, without reordering, Initialize and RebuildFolderPager.'
}

if ($main -notmatch 'private bool _startupInitialListAttachTraceCompleted;' -or
    $main -notmatch 'var traceStartupAttach = !_startupInitialListAttachTraceCompleted;' -or
    $main -notmatch '_startupInitialListAttachTraceCompleted = true;') {
    throw 'The additional list-attach markers must stop after the first bindable chat model to avoid hot-path trace overhead.'
}

if ($chatsViewModel -notmatch 'Items = new ItemsCollection\(protoService, aggregator, this, chatList, chatList is ChatListMain\);' -or
    $chatsViewModel -notmatch 'if \(showCached && _protoService is ProtoService cached\)' -or
    $chatsViewModel -notmatch 'cached\.PeekChatList\(chatList, 20\)') {
    throw 'The authorized main list must seed its first viewport from the same canonical cached prefix used by folder switching.'
}

'PASS: chat model availability and first container phase-0 are logged once; the initial main-list prefix is cached synchronously; gate and compositor markers remain intact.'
