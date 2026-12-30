$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewPath = Join-Path $app 'Views/Settings/SettingsBlockedChatsPage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsBlockedChatsPage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/Settings/SettingsBlockedChatsViewModel.cs'
$tokenPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'
$viewText = [IO.File]::ReadAllText($viewPath)
$codeText = [IO.File]::ReadAllText($codePath)
$vmText = [IO.File]::ReadAllText($viewModelPath)
$tokenText = [IO.File]::ReadAllText($tokenPath)
$projectText = [IO.File]::ReadAllText($projectPath)

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

try { [xml]$view = $viewText }
catch { throw "Blocked chats XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('a', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')

Require ($view.DocumentElement.LocalName -eq 'HostedPage') 'HostedPage root and system navigation changed.'
Require ($null -ne $view.SelectSingleNode("//*[@x:Name='ScrollingHost']", $ns)) 'The named scrolling host is missing.'
Require ($null -ne $view.SelectSingleNode("//*[local-name()='TableListView' and @ItemsSource='{x:Bind ViewModel.Items}']", $ns)) 'The virtualized TableListView binding is missing.'
foreach ($hook in @('ChoosingItemContainer="OnChoosingItemContainer"', 'ContainerContentChanging="OnContainerContentChanging"')) {
    Require ($viewText.Contains($hook)) "Virtualized/recycled row hook '$hook' is missing."
}

$unblock = $view.SelectSingleNode("//*[local-name()='GlyphButton' and @Click='Unblock_Click']", $ns)
Require ($null -ne $unblock) 'Rows do not provide a visible one-handed Unblock action.'
Require ($unblock.GetAttribute('Width') -eq '44' -and $unblock.GetAttribute('Height') -eq '44') 'The visible Unblock control is below the preferred 44px touch target.'
Require ($unblock.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Unblock}') 'The action is missing its localized accessible name.'
Require ($unblock.GetAttribute('ToolTipService.ToolTip') -eq '{CustomResource Unblock}') 'The action is missing its localized tooltip.'
Require ($viewText.Contains('CommandParameter="{Binding}"') -or $codeText.Contains('button.DataContext is MessageSender')) 'The row action no longer receives the row sender.'

foreach ($handler in @('ListView_ItemClick', 'Unblock_Click', 'OnChoosingItemContainer', 'OnContainerContentChanging', 'User_ContextRequested')) {
    Require ($codeText.Contains("$handler(")) "Expected code-behind handler '$handler' is missing."
}
Require ($codeText.Contains('SettingsBlockedChatsPage : HostedPage, IFileDelegate')) 'The file/avatar delegate contract was removed.'
Require ($codeText.Contains('Resolve<SettingsBlockedChatsViewModel, IFileDelegate>(this)')) 'The ViewModel no longer receives the screen file delegate.'
Require ($codeText.Contains('public void UpdateFile(Telegram.Td.Api.File file)')) 'The screen file update callback is missing.'
Require ($codeText.Contains('TryGetUser(sender, out user)') -and $codeText.Contains('TryGetChat(sender, out chat)')) 'File updates no longer refresh cached user/chat avatars.'
Require ($codeText.Contains('ContainerFromItem(sender)') -and $codeText.Contains('UpdateMessageSender(ViewModel.ProtoService, sender)')) 'A recycled profile row is no longer refreshed after an avatar file update.'
Require ($codeText.Contains('CreatePrivateChat(user.Id, false)') -and $codeText.Contains('Navigate(typeof(ProfilePage), chat.Id)')) 'Tapping a blocked user no longer routes to its profile.'
Require ($codeText.Contains('Navigate(typeof(ProfilePage), chat.Id)')) 'Tapping a blocked chat no longer routes to its profile.'
Require ($codeText.Contains('ViewModel.UnblockCommand.Execute(messageSender)')) 'The visible action bypasses the existing confirmed Unblock command.'
Require (-not $codeText.Contains('new SetMessageSenderBlockList')) 'The page bypasses the ViewModel command and sends an account mutation directly.'
Require ($codeText.Contains('ContextRequested += User_ContextRequested')) 'The existing context-menu action was removed.'
Require ($codeText.Contains('args.Handled = true')) 'Recycled row content no longer marks the container update handled.'

$unblockMethodStart = $vmText.IndexOf('private async void UnblockExecute')
if ($unblockMethodStart -lt 0) { throw 'ViewModel UnblockExecute is missing.' }
$confirmIndex = $vmText.IndexOf('MessagePopup.ShowAsync(Strings.Resources.AreYouSureUnblockContact', $unblockMethodStart)
$removeIndex = $vmText.IndexOf('Items.Remove(sender)', $unblockMethodStart)
$sendIndex = $vmText.IndexOf('ProtoService.Send(new SetMessageSenderBlockList(sender, null))', $unblockMethodStart)
Require ($confirmIndex -ge 0 -and $removeIndex -gt $confirmIndex -and $sendIndex -gt $removeIndex) 'Unblock no longer waits for explicit confirmation before changing the list/server state.'

foreach ($match in [regex]::Matches($viewText, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}')) {
    $key = $match.Groups[1].Value
    Require ($tokenText.Contains("x:Key=`"$key`"")) "Mobile token '$key' is not defined."
}
Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'Minimum W10M API target changed.'

foreach ($language in @(
    @{ Name = 'RU'; Path = (Join-Path $app 'Strings/ru/Resources.resw') },
    @{ Name = 'EN'; Path = (Join-Path $app 'Strings/en/Resources.resw') }
)) {
    try { [xml]$resources = [IO.File]::ReadAllText($language.Path) }
    catch { throw "$($language.Name) resources are invalid XML: $_" }
    foreach ($key in @('Unblock', 'AreYouSureUnblockContact', 'BlockedUsersInfo', 'BlockUser')) {
        $node = $resources.SelectSingleNode("/root/data[@name='$key']/value")
        Require ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.InnerText)) "$($language.Name) resource '$key' is missing or empty."
    }
}

Write-Output 'PASS: blocked-chat rows retain virtualized sender, profile navigation, file/avatar delegate and context-menu contracts; visible Unblock has a localized 44px accessible target and delegates through the existing confirmation command; tokens, RU/EN resources and API 15063 validated.'
