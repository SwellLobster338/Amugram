$ErrorActionPreference = 'Stop'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-MethodBody([string]$source, [string]$signature, [string]$label) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    Require ($start -ge 0) "Missing $label method signature."
    $open = $source.IndexOf('{', $start)
    Require ($open -ge 0) "Missing opening brace for $label."
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($open, $i - $open + 1) }
        }
    }
    throw "Unclosed method body for $label."
}

$cursor = (Get-Item -LiteralPath $PSScriptRoot).FullName
$appRoot = $null
for ($depth = 0; $depth -lt 8 -and $null -eq $appRoot; $depth++) {
    if (Test-Path -LiteralPath (Join-Path $cursor 'Amugram.csproj')) { $appRoot = $cursor }
    elseif (Test-Path -LiteralPath (Join-Path $cursor 'Amugram/Amugram.csproj')) { $appRoot = Join-Path $cursor 'Amugram' }
    else {
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
}
Require ($null -ne $appRoot) 'Could not find the Amugram app project from this test directory.'

$pinnedXamlPath = Join-Path $appRoot 'Views/ChatPinnedPage.xaml'
$pinnedCodePath = Join-Path $appRoot 'Views/ChatPinnedPage.xaml.cs'
$chatXamlPath = Join-Path $appRoot 'Views/ChatView.xaml'
$chatCodePath = Join-Path $appRoot 'Views/ChatView.xaml.cs'
$dialogCodePath = Join-Path $appRoot 'ViewModels/DialogViewModel.cs'
$pinnedViewModelPath = Join-Path $appRoot 'ViewModels/DialogPinnedViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$enResourcePath = Join-Path $appRoot 'Strings/en/Resources.resw'
$ruResourcePath = Join-Path $appRoot 'Strings/ru/Resources.resw'
$requiredPaths = @($pinnedXamlPath, $pinnedCodePath, $chatXamlPath, $chatCodePath, $dialogCodePath, $pinnedViewModelPath, $projectPath, $enResourcePath, $ruResourcePath)
foreach ($path in $requiredPaths) { Require (Test-Path -LiteralPath $path) "Missing pinned-message source: $path" }

$pinnedXamlText = [IO.File]::ReadAllText((Resolve-Path $pinnedXamlPath))
$pinnedCodeText = [IO.File]::ReadAllText((Resolve-Path $pinnedCodePath))
$chatXamlText = [IO.File]::ReadAllText((Resolve-Path $chatXamlPath))
$chatCodeText = [IO.File]::ReadAllText((Resolve-Path $chatCodePath))
$dialogCodeText = [IO.File]::ReadAllText((Resolve-Path $dialogCodePath))
$pinnedViewModelText = [IO.File]::ReadAllText((Resolve-Path $pinnedViewModelPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))

try { [xml]$pinnedXaml = $pinnedXamlText } catch { throw "ChatPinnedPage XAML is invalid: $_" }
try { [xml]$chatXaml = $chatXamlText } catch { throw "ChatView XAML is invalid: $_" }
try { [xml]$enResources = [IO.File]::ReadAllText((Resolve-Path $enResourcePath)) } catch { throw "English resources are invalid: $_" }
try { [xml]$ruResources = [IO.File]::ReadAllText((Resolve-Path $ruResourcePath)) } catch { throw "Russian resources are invalid: $_" }

$xNs = New-Object Xml.XmlNamespaceManager($chatXaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$pinNs = New-Object Xml.XmlNamespaceManager($pinnedXaml.NameTable)
$pinNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Get-ChatNode([string]$name) {
    $node = $chatXaml.SelectSingleNode("//*[@x:Name='$name']", $xNs)
    Require ($null -ne $node) "ChatView control '$name' is missing."
    return $node
}

function Get-ReswValue([xml]$document, [string]$key) {
    $node = $document.SelectSingleNode("//*[local-name()='data' and @name='$key']/*[local-name()='value']")
    Require ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.InnerText)) "Resource '$key' is missing or empty."
    return $node.InnerText.Trim()
}

# The routed wrapper is intentionally only a host: its code-behind supplies ChatView,
# so no declarative content here may pretend to be the runtime pinned-message list.
$root = $pinnedXaml.SelectSingleNode("/*[local-name()='HostedPage']")
Require ($null -ne $root -and
    $root.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.ChatPinnedPage' -and
    $root.GetAttribute('AutomationProperties.Name') -eq '{CustomResource PinnedMessages}') 'ChatPinnedPage wrapper identity/accessibility label changed.'
$transition = $pinnedXaml.SelectSingleNode("//*[local-name()='SlideNavigationTransitionInfo']")
Require ($null -ne $transition -and -not $transition.HasAttribute('Effect')) 'Pinned-list navigation must keep the phone forward transition using the API-15063 default effect.'
Require (-not $pinnedXaml.SelectSingleNode("//*[local-name()='ChatListView']")) 'A duplicate, non-runtime pinned list was added to the wrapper.'

Require ($pinnedCodeText.Contains('public sealed partial class ChatPinnedPage : HostedPage, INavigablePage, ISearchablePage, IActivablePage') -and
    $pinnedCodeText.Contains('Content = new ChatView(deleg => (DataContext = TLContainer.Current.Resolve<DialogPinnedViewModel, IDialogDelegate>(deleg)) as DialogPinnedViewModel);') -and
    $pinnedCodeText.Contains('Header = View.Header;')) 'The runtime ChatView host/data-context/header route changed.'
Require ($pinnedCodeText.Contains('View.OnBackRequested(args);') -and
    $pinnedCodeText.Contains('View.Search();') -and
    $pinnedCodeText.Contains('View.Activate();') -and
    $pinnedCodeText.Contains('View.Dispose();')) 'Pinned wrapper Back, search, activation or disposal delegation changed.'
Require ($pinnedViewModelText.Contains('public override DialogType Type => DialogType.Pinned;')) 'ChatPinnedPage is no longer identified as the pinned-message mode.'
$messagesName = 'ConvertMessagesAutomationName(ViewModel.Type)'
Require ($chatCodeText.Contains('private string ConvertMessagesAutomationName(DialogType type)') -and
    $chatCodeText.Contains('type == DialogType.Pinned ? Strings.Resources.PinnedMessages : Strings.Resources.ChatHistory')) 'The live chat-list accessibility name helper no longer distinguishes pinned mode from regular history.'
$pinnedRoute = Get-MethodBody $dialogCodeText 'private void PinnedListExecute()' 'pinned list route'
Require ($pinnedRoute.Contains('NavigationService.Navigate(typeof(ChatPinnedPage), chat.Id);')) 'The pinned-list action no longer routes the selected chat to ChatPinnedPage.'

# Validate the actual live virtualized list in ChatView, not the empty wrapper XAML.
$messages = Get-ChatNode 'Messages'
Require ($messages.LocalName -eq 'ChatListView' -and
    $messages.GetAttribute('ItemsSource') -eq '{x:Bind ViewModel.Items}' -and
    $messages.GetAttribute('AutomationProperties.Name') -eq "{x:Bind $messagesName, Mode=OneWay}") 'Pinned/normal message-list accessibility naming or its live Items binding changed.'
foreach ($pair in @(
    @('ItemClick', 'List_ItemClick'),
    @('SelectionChanged', 'List_SelectionChanged'),
    @('ChoosingItemContainer', 'OnChoosingItemContainer'),
    @('ContainerContentChanging', 'OnContainerContentChanging'))) {
    Require ($messages.GetAttribute($pair[0]) -eq $pair[1]) "Message-list ${pair[0]} behavior changed."
}
Require ($messages.GetAttribute('SelectionMode') -eq '{x:Bind ViewModel.SelectionMode, Mode=TwoWay}' -and
    $messages.GetAttribute('IsItemClickEnabled') -eq '{x:Bind ConvertClickEnabled(ViewModel.SelectionMode), Mode=OneWay}' -and
    $messages.GetAttribute('Style') -eq '{StaticResource BubbleListViewStyle}') 'Pinned message selection or normal chat list behavior changed.'
$itemsPanel = $messages.SelectSingleNode("./*[local-name()='ListView.ItemsPanel']/*[local-name()='ItemsPanelTemplate']/*[local-name()='ItemsStackPanel']", $xNs)
Require ($null -ne $itemsPanel -and
    $itemsPanel.GetAttribute('ItemsUpdatingScrollMode') -eq 'KeepItemsInView' -and
    $itemsPanel.GetAttribute('Loading') -eq 'ItemsStackPanel_Loading') 'Pinned message paging/virtualization scroll behavior changed.'
Require ($dialogCodeText.Contains('CreateLegacySearchChatMessages(chat.Id, string.Empty, null, maxId.Value, 0, 50, new SearchMessagesFilterPinned(), 0)') -and
    $dialogCodeText.Contains('CreateLegacySearchChatMessages(chat.Id, string.Empty, null, maxId.Value, -49, 50, new SearchMessagesFilterPinned(), 0)')) 'Pinned message previous/next slice queries changed.'

$heading = Get-ChatNode 'PinnedMessagesHeading'
Require ($heading.GetAttribute('Visibility') -eq '{x:Bind ConvertPinnedHeaderVisibility(ViewModel.Type), Mode=OneWay}' -and
    $heading.GetAttribute('MinHeight') -eq '44' -and
    $heading.GetAttribute('AutomationProperties.Name') -eq '{CustomResource PinnedMessages}') 'Pinned-only heading visibility, touch height or accessible name changed.'
$headerVisibility = Get-MethodBody $chatCodeText 'private Visibility ConvertPinnedHeaderVisibility(DialogType type)' 'pinned header visibility'
Require ($headerVisibility.Contains('type == DialogType.Pinned ? Visibility.Visible : Visibility.Collapsed')) 'Pinned header is visible outside pinned mode.'
$headingText = $heading.SelectSingleNode(".//*[local-name()='TextBlock' and @Text='{CustomResource PinnedMessages}']")
Require ($null -ne $headingText -and $headingText.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and
    $headingText.GetAttribute('TextWrapping') -eq 'NoWrap' -and $headingText.GetAttribute('MaxLines') -eq '1') 'Pinned list heading no longer handles narrow-phone widths.'

$profileTitle = Get-ChatNode 'Title'
Require ($profileTitle.GetAttribute('TextWrapping') -eq 'NoWrap' -and
    $profileTitle.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and
    $profileTitle.GetAttribute('MaxLines') -eq '1') 'Long chat titles no longer truncate cleanly in the phone header.'

$empty = Get-ChatNode 'PinnedEmptyState'
$emptyVisibility = Get-MethodBody $chatCodeText 'private Visibility ConvertPinnedEmptyVisibility(DialogType type, int itemCount, bool isLoading)' 'pinned empty visibility'
Require ($empty.GetAttribute('Visibility') -eq '{x:Bind ConvertPinnedEmptyVisibility(ViewModel.Type, ViewModel.Items.Count, ViewModel.IsLoading), Mode=OneWay}' -and
    $emptyVisibility.Contains('type == DialogType.Pinned && itemCount == 0 && !isLoading') -and
    $empty.GetAttribute('IsHitTestVisible') -eq 'False') 'Pinned empty state is not gated by loaded-empty state or could intercept message input.'
$emptyTitle = $empty.SelectSingleNode(".//*[local-name()='TextBlock' and @Text='{CustomResource PinnedMessagesEmptyTitle}']")
$emptyDescription = $empty.SelectSingleNode(".//*[local-name()='TextBlock' and @Text='{CustomResource PinnedMessagesEmptyDescription}']")
Require ($null -ne $emptyTitle -and $null -ne $emptyDescription) 'Localized empty-state title/description is incomplete.'

$loading = Get-ChatNode 'PinnedLoadingState'
$loadingVisibility = Get-MethodBody $chatCodeText 'private Visibility ConvertPinnedLoadingVisibility(DialogType type, int itemCount, bool isLoading)' 'pinned loading visibility'
Require ($loading.GetAttribute('Visibility') -eq '{x:Bind ConvertPinnedLoadingVisibility(ViewModel.Type, ViewModel.Items.Count, ViewModel.IsLoading), Mode=OneWay}' -and
    $loadingVisibility.Contains('type == DialogType.Pinned && itemCount == 0 && isLoading') -and
    $loading.GetAttribute('IsHitTestVisible') -eq 'False' -and
    $loading.GetAttribute('AutomationProperties.LiveSetting') -eq 'Polite') 'Pinned loading state is not isolated to the initial empty page or accessible.'
$progress = $loading.SelectSingleNode(".//*[local-name()='ProgressRing' and @IsActive='True' and @AutomationProperties.Name='{CustomResource PinnedMessagesLoading}']")
Require ($null -ne $progress) 'Pinned loading progress indicator or localized accessible name is missing.'

$translations = @{
    PinnedMessagesEmptyTitle = @{ en = 'No pinned messages yet'; ru = 'Закреплённых сообщений пока нет' }
    PinnedMessagesEmptyDescription = @{ en = 'Pinned messages from this chat will appear here.'; ru = 'Закреплённые сообщения этого чата появятся здесь.' }
    PinnedMessagesLoading = @{ en = 'Loading pinned messages…'; ru = 'Загрузка закреплённых сообщений…' }
}
foreach ($key in $translations.Keys) {
    Require ((Get-ReswValue $enResources $key) -eq $translations[$key].en) "English copy for '$key' changed or is missing."
    Require ((Get-ReswValue $ruResources $key) -eq $translations[$key].ru) "Russian copy for '$key' changed or is missing."
}
Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>') -or
    $projectText.Contains('<TargetPlatformMinVersion>10.0.15063</TargetPlatformMinVersion>')) 'The API 15063 compatibility floor changed.'

Write-Output 'PASS: routed pinned ChatView, 44px phone heading, dynamic list label, localized empty/loading states, paging/selection/recycling, Back and API 15063 source contracts validated. Source-only; no build/install/account writes.'
