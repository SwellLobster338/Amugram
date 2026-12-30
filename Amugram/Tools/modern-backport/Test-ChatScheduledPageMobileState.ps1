$ErrorActionPreference = 'Stop'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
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

$script:checks = 0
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

$chatXamlPath = Join-Path $appRoot 'Views/ChatView.xaml'
$chatCodePath = Join-Path $appRoot 'Views/ChatView.xaml.cs'
$scheduledPagePath = Join-Path $appRoot 'Views/ChatScheduledPage.xaml'
$scheduledCodePath = Join-Path $appRoot 'Views/ChatScheduledPage.xaml.cs'
$scheduledViewModelPath = Join-Path $appRoot 'ViewModels/DialogScheduledViewModel.cs'
$dialogMessagesPath = Join-Path $appRoot 'ViewModels/DialogViewModel.Messages.cs'
$dialogViewModelPath = Join-Path $appRoot 'ViewModels/DialogViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$enResourcePath = Join-Path $appRoot 'Strings/en/Resources.resw'
$ruResourcePath = Join-Path $appRoot 'Strings/ru/Resources.resw'
$requiredPaths = @($chatXamlPath, $chatCodePath, $scheduledPagePath, $scheduledCodePath, $scheduledViewModelPath, $dialogMessagesPath, $dialogViewModelPath, $projectPath, $enResourcePath, $ruResourcePath)
foreach ($path in $requiredPaths) { Require (Test-Path -LiteralPath $path) "Missing scheduled-message source: $path" }

$chatXamlText = [IO.File]::ReadAllText((Resolve-Path $chatXamlPath))
$chatCodeText = [IO.File]::ReadAllText((Resolve-Path $chatCodePath))
$scheduledPageText = [IO.File]::ReadAllText((Resolve-Path $scheduledPagePath))
$scheduledCodeText = [IO.File]::ReadAllText((Resolve-Path $scheduledCodePath))
$scheduledViewModelText = [IO.File]::ReadAllText((Resolve-Path $scheduledViewModelPath))
$dialogMessagesText = [IO.File]::ReadAllText((Resolve-Path $dialogMessagesPath))
$dialogViewModelText = [IO.File]::ReadAllText((Resolve-Path $dialogViewModelPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))
try { [xml]$chatXaml = $chatXamlText } catch { throw "ChatView XAML is invalid: $_" }
try { [xml]$scheduledPageXaml = [IO.File]::ReadAllText((Resolve-Path $scheduledPagePath)) } catch { throw "ChatScheduledPage XAML is invalid: $_" }
try { [xml]$enResources = [IO.File]::ReadAllText((Resolve-Path $enResourcePath)) } catch { throw "English resources are invalid: $_" }
try { [xml]$ruResources = [IO.File]::ReadAllText((Resolve-Path $ruResourcePath)) } catch { throw "Russian resources are invalid: $_" }

$xNs = New-Object Xml.XmlNamespaceManager($chatXaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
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

# The scheduled route is a wrapper around ChatView; the visible state belongs to this runtime host.
Require ($scheduledPageText -match 'x:Class="Amugram\.Views\.ChatScheduledPage"') 'The scheduled route page identity changed.'
Require ($scheduledPageText -notmatch '<[^>]*ChatListView') 'A duplicate non-runtime message list was added to ChatScheduledPage.xaml.'
Require ($scheduledCodeText.Contains('Content = new ChatView(deleg => (DataContext = TLContainer.Current.Resolve<DialogScheduledViewModel, IDialogDelegate>(deleg)) as DialogScheduledViewModel);') -and $scheduledCodeText.Contains('Header = View.Header;')) 'The scheduled route no longer hosts the ChatView list/header.'
foreach ($delegation in @('View.OnBackRequested(args);', 'View.Search();', 'View.Activate();', 'View.Dispose();')) {
    Require ($scheduledCodeText.Contains($delegation)) "Scheduled-page wrapper delegation changed: $delegation"
}
Require ($scheduledViewModelText.Contains('public override DialogType Type => DialogType.ScheduledMessages;')) 'The scheduled mode no longer exposes its DialogType.'
Require ($projectText.Contains('Views\ChatView.xaml') -and $projectText.Contains('Views\ChatScheduledPage.xaml')) 'The runtime ChatView or scheduled route is not included in the app project.'

# The actual virtualized message list and normal composer remain the runtime surfaces.
$messages = Get-ChatNode 'Messages'
Require ($messages.LocalName -eq 'ChatListView' -and $messages.GetAttribute('ItemsSource') -eq '{x:Bind ViewModel.Items}') 'The live scheduled-message list binding changed.'
Require ($messages.GetAttribute('ContainerContentChanging') -eq 'OnContainerContentChanging' -and $messages.GetAttribute('SelectionChanged') -eq 'List_SelectionChanged') 'Message recycling or selection behavior changed.'
$textField = Get-ChatNode 'TextField'
Require ($textField.LocalName -eq 'ChatTextBox') 'The scheduled-mode composer was removed from the runtime host.'
Require ($chatCodeText.Contains('AutomationProperties.SetName(Messages, Strings.Resources.ScheduledMessages);')) 'The runtime scheduled list accessibility name is missing.'
Require ($chatCodeText.Contains('SetChatTitle(chat, ViewModel.CacheService.IsSavedMessages(chat) ? Strings.Resources.Reminders : Strings.Resources.ScheduledMessages);')) 'The scheduled header/reminder title selection changed.'

# Empty/loading overlays are mutually exclusive and only cover an unloaded/empty scheduled list.
$empty = Get-ChatNode 'ScheduledEmptyState'
$emptyVisibility = $empty.GetAttribute('Visibility')
$emptyMethod = Get-MethodBody $chatCodeText 'private Visibility ConvertScheduledEmptyVisibility(DialogType type, int itemCount, bool isLoading, bool? isLastSliceLoaded)' 'scheduled empty visibility'
Require ($emptyVisibility -eq '{x:Bind ConvertScheduledEmptyVisibility(ViewModel.Type, ViewModel.Items.Count, ViewModel.IsLoading, ViewModel.IsLastSliceLoaded), Mode=OneWay}' -and
    $emptyMethod.Contains('type == DialogType.ScheduledMessages && itemCount == 0 && !isLoading && isLastSliceLoaded == true')) 'The scheduled empty state is not gated on a successful loaded-empty result.'
Require ($empty.GetAttribute('IsHitTestVisible') -eq 'False' -and $empty.GetAttribute('Grid.ColumnSpan') -eq '2') 'The scheduled empty overlay must not intercept composer or list interaction.'
$emptyText = $empty.SelectSingleNode(".//*[local-name()='TextBlock' and @Text='{CustomResource NoScheduledMessages}']")
Require ($null -ne $emptyText -and $emptyText.GetAttribute('TextWrapping') -eq 'Wrap') 'The narrow-phone scheduled empty copy is missing or clipped.'
$loading = Get-ChatNode 'ScheduledLoadingState'
$loadingVisibility = $loading.GetAttribute('Visibility')
$loadingMethod = Get-MethodBody $chatCodeText 'private Visibility ConvertScheduledLoadingVisibility(DialogType type, int itemCount, bool isLoading)' 'scheduled loading visibility'
Require ($loadingVisibility -eq '{x:Bind ConvertScheduledLoadingVisibility(ViewModel.Type, ViewModel.Items.Count, ViewModel.IsLoading), Mode=OneWay}' -and
    $loadingMethod.Contains('type == DialogType.ScheduledMessages && itemCount == 0 && isLoading')) 'The scheduled loading state is not gated on an empty in-flight list.'
Require ($loading.GetAttribute('IsHitTestVisible') -eq 'False' -and $loading.GetAttribute('AutomationProperties.LiveSetting') -eq 'Polite') 'The loading surface must remain non-blocking and announce its state politely.'
$ring = $loading.SelectSingleNode(".//*[local-name()='ProgressRing' and @IsActive='True']")
$loadingText = $loading.SelectSingleNode(".//*[local-name()='TextBlock' and @Text='{CustomResource Loading}']")
Require ($null -ne $ring -and $null -ne $loadingText) 'Scheduled loading state lacks an active indicator and localized status.'

$scheduleEmptyValue = Get-ReswValue $enResources 'NoScheduledMessages'
$scheduleEmptyRuValue = Get-ReswValue $ruResources 'NoScheduledMessages'
$loadingEnValue = Get-ReswValue $enResources 'Loading'
$loadingRuValue = Get-ReswValue $ruResources 'Loading'
Require ($scheduleEmptyValue -match 'scheduled' -and $scheduleEmptyRuValue -match 'отлож') 'Scheduled empty-state resources are not localized in English and Russian.'
Require (-not [string]::IsNullOrWhiteSpace($loadingEnValue) -and -not [string]::IsNullOrWhiteSpace($loadingRuValue)) 'Loading state resources are not localized in English and Russian.'

# Exercise the same binding predicates with fake state combinations: loading, empty, failed/unknown, loaded, and non-scheduled.
foreach ($case in @(
    @{ Type = 'ScheduledMessages'; Count = 0; Loading = $true; Loaded = $false; Empty = $false; Spinner = $true },
    @{ Type = 'ScheduledMessages'; Count = 0; Loading = $false; Loaded = $true; Empty = $true; Spinner = $false },
    @{ Type = 'ScheduledMessages'; Count = 0; Loading = $false; Loaded = $false; Empty = $false; Spinner = $false },
    @{ Type = 'ScheduledMessages'; Count = 2; Loading = $false; Loaded = $true; Empty = $false; Spinner = $false },
    @{ Type = 'History'; Count = 0; Loading = $false; Loaded = $true; Empty = $false; Spinner = $false },
    @{ Type = 'History'; Count = 0; Loading = $true; Loaded = $false; Empty = $false; Spinner = $false }
)) {
    $isEmptyVisible = $case.Type -eq 'ScheduledMessages' -and $case.Count -eq 0 -and -not $case.Loading -and $case.Loaded
    $isLoadingVisible = $case.Type -eq 'ScheduledMessages' -and $case.Count -eq 0 -and $case.Loading
    Require ($isEmptyVisible -eq $case.Empty -and $isLoadingVisible -eq $case.Spinner -and -not ($isEmptyVisible -and $isLoadingVisible)) "Scheduled state transition failed for $($case | ConvertTo-Json -Compress)."
}
$scheduledLoad = Get-MethodBody $dialogViewModelText 'public async Task LoadScheduledSliceAsync()' 'scheduled load state'
Require ($scheduledLoad.Contains('IsLastSliceLoaded = null;') -and $scheduledLoad.Contains('new GetChatScheduledMessages(chat.Id)') -and $scheduledLoad.Contains('IsLastSliceLoaded = true;')) 'The empty state no longer follows successful GetChatScheduledMessages completion; an error must not look like a confirmed empty list.'

# Preserve scheduled-message authorization/commands, rescheduling, send-now, and native Back behavior.
$contextMenu = Get-MethodBody $chatCodeText 'private async void Message_ContextRequested' 'message context menu'
Require ($contextMenu.Contains('ViewModel.MessageSendNowCommand') -and $contextMenu.Contains('ViewModel.MessageRescheduleCommand')) 'Scheduled send-now and reschedule commands disappeared from the message menu.'
$sendNowGate = Get-MethodBody $chatCodeText 'private bool MessageSendNow_Loaded' 'send-now scheduling guard'
$rescheduleGate = Get-MethodBody $chatCodeText 'private bool MessageReschedule_Loaded' 'reschedule scheduling guard'
Require ($sendNowGate.Contains('message.SchedulingState != null') -and $rescheduleGate.Contains('message.SchedulingState != null')) 'Scheduled-only action visibility guards changed.'
$sendNow = Get-MethodBody $dialogMessagesText 'private void MessageSendNowExecute' 'send-now operation'
$reschedule = Get-MethodBody $dialogMessagesText 'private async void MessageRescheduleExecute' 'reschedule operation'
Require ($sendNow.Contains('new EditMessageSchedulingState(message.ChatId, message.Id, null)')) 'Send-now no longer clears scheduling through the existing TDLib operation.'
Require ($reschedule.Contains('PickMessageSendOptionsAsync(true)') -and $reschedule.Contains('if (options?.SchedulingState == null)') -and $reschedule.Contains('new EditMessageSchedulingState(message.ChatId, message.Id, options.SchedulingState)')) 'Rescheduling or its cancel guard changed.'
$back = Get-MethodBody $chatCodeText 'public void OnBackRequested(HandledRoutedEventArgs args)' 'ChatView Back handling'
foreach ($guard in @('SearchMask.OnBackRequested()', 'CollapseMarkup(false)', 'ViewModel.SelectionMode = ListViewSelectionMode.None', 'ViewModel.ClearReplyCommand.Execute(null)')) {
    Require ($back.Contains($guard)) "Existing Back handling changed: $guard"
}

'PASS: scheduled route host, mobile empty/loading states, simulated mode transitions, localized copy, message list/composer, send-now/reschedule guards and Back delegation ({0} assertions). Source/static check only; no TDLib operation or device interaction executed.' -f $script:checks
