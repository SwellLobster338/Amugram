$ErrorActionPreference = 'Stop'

$appRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$xamlPath = Join-Path $appRoot 'Views/ChatView.xaml'
$xaml = [xml][IO.File]::ReadAllText($xamlPath)
$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
}

function Require-Name([string]$elementName, [string]$resourceKey) {
    $node = $xaml.SelectSingleNode("//*[@x:Name='$elementName']", $ns)
    Assert-That ($null -ne $node) "Expected ChatView control '$elementName'."
    Assert-That ($node.GetAttribute('AutomationProperties.Name') -eq "{CustomResource $resourceKey}") `
        "'$elementName' must expose localized '$resourceKey' as its accessible name."
}

Require-Name 'ComposerHeaderCancel' 'AccDescrCancelReply'
Require-Name 'ButtonSilent' 'AccDescrChanSilentOn'
Require-Name 'ButtonTimer' 'SetTimer'
Require-Name 'ContextMenu' 'AccDescrOpenMenu'
Require-Name 'btnVoiceMessage' 'AccDescrVoiceMessage'
Require-Name 'ButtonAttach' 'AccDescrAttachButton'
Require-Name 'ButtonStickers' 'AccDescrEmojiButton'
Require-Name 'btnSendMessage' 'Send'

$messageActions = @($xaml.SelectNodes('//*[local-name()="GlyphButton" and @Click="Action_Click"]'))
Assert-That ($messageActions.Count -eq 2) 'Both private and group message action buttons must remain present.'
foreach ($action in $messageActions) {
    Assert-That ($action.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Forward}') `
        'Each message forward/share action must expose its localized action name.'
}

foreach ($culture in @('en', 'ru')) {
    $resourcePath = Join-Path $appRoot "Strings/$culture/Resources.resw"
    $resources = [xml][IO.File]::ReadAllText($resourcePath)
    foreach ($key in @('AccDescrCancelReply', 'AccDescrChanSilentOn', 'SetTimer', 'AccDescrOpenMenu', 'AccDescrVoiceMessage', 'AccDescrAttachButton', 'AccDescrEmojiButton', 'Send', 'Forward')) {
        Assert-That ($null -ne $resources.SelectSingleNode("/root/data[@name='$key']/value")) `
            "$culture Resources.resw is missing accessible-name resource '$key'."
    }
}

Write-Output 'PASS: composer cancel/silent/timer/menu/record/send/attach/emoji controls and both message action templates expose localized names; EN/RU resources resolve.'
