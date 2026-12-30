$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$popupPath = Join-Path $app 'Views/Popups/WelcomeMessagesPopup.cs'
$pagePath = Join-Path $app 'Views/Supergroups/SupergroupEditPage.xaml'
$pageCodePath = Join-Path $app 'Views/Supergroups/SupergroupEditPage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/Supergroups/SupergroupEditViewModel.cs'
$protoPath = Join-Path $app 'Services/ProtoService.cs'
$projectPath = Join-Path $app 'Amugram.csproj'

foreach ($path in @($popupPath, $pagePath, $pageCodePath, $viewModelPath, $protoPath, $projectPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Required welcome-message file is missing: $path" }
}

$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$pageCode = [IO.File]::ReadAllText((Resolve-Path $pageCodePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$proto = [IO.File]::ReadAllText((Resolve-Path $protoPath))
$project = [xml](Get-Content -LiteralPath $projectPath -Raw)

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Read-ResourceMap([string]$path) {
    [xml]$document = Get-Content -LiteralPath $path -Raw
    $result = @{}
    foreach ($entry in $document.root.data) {
        $result[[string]$entry.name] = [string]$entry.value
    }
    return ,$result
}

# The editor must be reachable only to a supergroup creator or an administrator
# with the dedicated Telegram permission, and it repeats the guard on invocation.
Require ($viewModel.Contains('public bool CanManageWelcomeMessages')) 'The view model has no explicit welcome-message permission predicate.'
Require ($viewModel.Contains('ChatMemberStatusCreator') -and $viewModel.Contains('CanSendWelcomeMessages')) 'Creators and administrators with CanSendWelcomeMessages are not both checked.'
Require ($pageCode.Contains('WelcomeMessagesPanel.Visibility = ViewModel.CanManageWelcomeMessages')) 'The welcome-message section is not hidden without permission.'
Require ($viewModel.Contains('chat == null || !CanManageWelcomeMessages')) 'The command itself does not guard against missing chat or permission.'
Require ($page.Contains('ViewModel.WelcomeMessagesCommand')) 'The mobile page is not wired to the welcome-message command.'

# Check that the popup uses the TDLib load/update/add/edit/delete flow and
# rejects stale/closed updates, reports API failures, and uploads through the app factory.
foreach ($apiName in @('LoadChatWelcomeMessages', 'UpdateChatWelcomeMessages', 'AddChatWelcomeMessage', 'EditChatWelcomeMessage', 'DeleteChatWelcomeMessage')) {
    Require ($popup.Contains($apiName)) "Welcome editor is missing TDLib flow $apiName."
}
Require ($popup.Contains('update.ChatId != _chat.Id')) 'Updates for another chat are not ignored.'
Require ($popup.Contains('Dispatcher.HasThreadAccess') -and $popup.Contains('Dispatcher.RunAsync')) 'Off-UI welcome updates are not dispatched to the UI thread.'
Require ($popup.Contains('if (IsClosed)')) 'The popup does not guard async continuations after close.'
Require ($popup.Contains('response is Error error')) 'TDLib Error results are not handled.'
Require ($popup.Contains('catch (Exception exception)')) 'Upload/request exceptions are not surfaced.'
Require ($popup.Contains('TLContainer.Current.Resolve<IMessageFactory>')) 'Attachments do not use the shared message factory.'
Require ($popup.Contains('CreatePhotoAsync') -and $popup.Contains('CreateVideoAsync') -and $popup.Contains('CreateDocumentAsync')) 'Photo, video and document attachments are not all routed through existing factories.'
Require ($popup.Contains('CanSendWelcomeMessages') -or $viewModel.Contains('CanSendWelcomeMessages')) 'The supported permission is absent from both popup and view model.'
Require ($popup.Contains('string.IsNullOrWhiteSpace(text?.Text)')) 'Empty text-only welcome messages are not rejected.'
Require ($popup.Contains('DeleteChatWelcomeMessage') -and $popup.Contains('DeleteConfirm')) 'Deletion does not have a confirmation flow.'
Require ($popup.Contains('_aggregator.Unsubscribe(this)')) 'The popup does not unsubscribe from updates on close.'
Require ($popup.Contains('_attachmentRow.Visibility = Visibility.Collapsed')) 'Media attachment controls are not hidden while editing an existing text message.'
Require ($popup.Contains('_attachmentRow.Visibility = Visibility.Visible')) 'Media attachment controls are not restored for create/cancel flows.'
Require ($popup.Contains('_editingId > 0 && _attachment != null')) 'Editing an existing text message can accidentally attach replacement media.'
Require ($popup.Contains('SetStatus(LocaleService.Current.GetString("WelcomeMessagesTextOnly"))')) 'The media-edit restriction does not show its localized explanation.'
Require ($popup.Contains('if (_editingId != 0)') -and $popup.Contains('CancelEditor();')) 'Starting a delete confirmation does not clear an active editor draft.'

# Ensure every UI key used by the new editor exists in both shipped languages.
$ruPath = Join-Path $app 'Strings/ru/Resources.resw'
$enPath = Join-Path $app 'Strings/en/Resources.resw'
$ru = Read-ResourceMap $ruPath
$en = Read-ResourceMap $enPath
$keyValues = @(
    [regex]::Matches($popup + $pageCode, 'GetString\("(?<key>WelcomeMessages[A-Za-z0-9]+)"\)') |
        ForEach-Object { $_.Groups['key'].Value }
)
$keyValues += @(
    [regex]::Matches($page, '\{CustomResource\s+(?<key>WelcomeMessages[A-Za-z0-9]+)\}') |
        ForEach-Object { $_.Groups['key'].Value }
)
$keys = @($keyValues | Sort-Object -Unique)
Require ($keys.Count -gt 0) 'No localized welcome-message UI keys were discovered.'
foreach ($key in $keys) {
    Require ($ru.ContainsKey($key) -and -not [string]::IsNullOrWhiteSpace($ru[$key])) "Russian resource $key is missing or empty."
    Require ($en.ContainsKey($key) -and -not [string]::IsNullOrWhiteSpace($en[$key])) "English resource $key is missing or empty."
}

# XAML, resource catalogs, and the explicit legacy project file list must parse
# and compile the code-only popup exactly once.
[xml](Get-Content -LiteralPath $pagePath -Raw) | Out-Null
foreach ($resourcePath in @($ruPath, $enPath)) { [xml](Get-Content -LiteralPath $resourcePath -Raw) | Out-Null }
$includes = @($project.SelectNodes("//*[local-name()='Compile']") | Where-Object { $_.Include -eq 'Views\Popups\WelcomeMessagesPopup.cs' })
Require ($includes.Count -eq 1) 'WelcomeMessagesPopup.cs must appear exactly once in the explicit Compile list.'
Require ($proto.Contains('UpdateChatHasWelcomeMessages') -and $proto.Contains('value.HasWelcomeMessages')) 'The chat cache does not consume UpdateChatHasWelcomeMessages.'

'PASS: Welcome Messages rights gating, TDLib flow, UI-thread/closed-popup guards, attachment factories, error/delete handling, RU/EN keys, XAML and explicit project inclusion.'
