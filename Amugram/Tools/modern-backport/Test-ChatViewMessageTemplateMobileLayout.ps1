$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
try { [xml]$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath)) }
catch { throw "ChatView.xaml is not valid XML: $_" }

$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-MessageTemplate([string]$key) {
    return $xaml.SelectSingleNode("//p:DataTemplate[@x:Key='$key']", $ns)
}

function Get-TemplateGrid([System.Xml.XmlNode]$template) {
    return $template.SelectSingleNode('p:Grid', $ns)
}

function Get-ColumnCount([System.Xml.XmlNode]$grid) {
    return $grid.SelectNodes('p:Grid.ColumnDefinitions/p:ColumnDefinition', $ns).Count
}

function Get-TemplateChild([System.Xml.XmlNode]$template, [string]$name) {
    return $template.SelectSingleNode(".//*[@x:Name='$name']", $ns)
}

$friendTemplate = Get-MessageTemplate 'FriendMessageTemplate'
$groupTemplate = Get-MessageTemplate 'ChatFriendMessageTemplate'
Require ($null -ne $friendTemplate) 'Incoming private-message template is missing.'
Require ($null -ne $groupTemplate) 'Incoming group-message template is missing.'

$friendGrid = Get-TemplateGrid $friendTemplate
$friendBubble = Get-TemplateChild $friendTemplate 'Bubble'
$friendAction = Get-TemplateChild $friendTemplate 'Action'
Require ((Get-ColumnCount $friendGrid) -eq 2) 'Incoming private messages should retain the bubble and trailing action columns.'
Require (($friendBubble.GetAttribute('Grid.Column') -eq '') -and
    ($friendAction.GetAttribute('Grid.Column') -eq '1')) 'Incoming private-message action must occupy its declared trailing Grid column.'
$friendActionButton = Get-TemplateChild $friendTemplate 'ActionButton'
Require ($null -ne $friendActionButton) 'Incoming private-message action button is missing.'
Require (($friendActionButton.GetAttribute('Width') -eq '40') -and
    ($friendActionButton.GetAttribute('Height') -eq '40')) 'Incoming private-message action target should be 40x40 DIP for reliable mobile tapping.'

$groupGrid = Get-TemplateGrid $groupTemplate
$groupBubble = Get-TemplateChild $groupTemplate 'Bubble'
$groupAction = Get-TemplateChild $groupTemplate 'Action'
Require ((Get-ColumnCount $groupGrid) -eq 3) 'Incoming group messages should retain avatar, bubble and trailing action columns.'
Require (($groupBubble.GetAttribute('Grid.Column') -eq '1') -and
    ($groupAction.GetAttribute('Grid.Column') -eq '2')) 'Incoming group-message bubble/action column mapping changed.'
$groupPhoto = Get-TemplateChild $groupTemplate 'Photo'
Require (($groupPhoto.GetAttribute('Width') -eq '32') -and
    ($groupPhoto.GetAttribute('Height') -eq '32')) 'Incoming group participant avatar should remain visually distinct while providing a larger tap target.'
$groupActionButton = Get-TemplateChild $groupTemplate 'ActionButton'
Require ($null -ne $groupActionButton) 'Incoming group-message action button is missing.'
Require (($groupActionButton.GetAttribute('Width') -eq '40') -and
    ($groupActionButton.GetAttribute('Height') -eq '40')) 'Incoming group-message action target should be 40x40 DIP for reliable mobile tapping.'

Write-Output 'PASS: incoming private/group action targets are 40x40 DIP; group participant avatar is 32x32 DIP and remains in its declared column. Source-only; no build/install/device verification.'
