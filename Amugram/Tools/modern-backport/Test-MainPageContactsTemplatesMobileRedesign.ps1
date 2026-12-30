$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/MainPage.xaml'
$codePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$appXamlPath = Join-Path $appRoot 'App.xaml'

$source = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
try { [xml]$xml = $source }
catch { throw "MainPage.xaml is not valid XML: $_" }

$xamlNs = 'http://schemas.microsoft.com/winfx/2006/xaml'
$ns = New-Object System.Xml.XmlNamespaceManager($xml.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$ns.AddNamespace('x', $xamlNs)

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-ListView([xml]$document, [System.Xml.XmlNamespaceManager]$namespaces, [string]$name) {
    foreach ($node in $document.SelectNodes('//p:ListView', $namespaces)) {
        if ($node.GetAttribute('Name', $xamlNs) -eq $name) { return $node }
    }
    throw "Runtime ListView '$name' was not found in MainPage.xaml."
}

function Test-ContactRow([System.Xml.XmlNode]$listView, [string]$name, [bool]$avatarDisabled, [System.Xml.XmlNamespaceManager]$namespaces) {
    $itemClick = $listView.GetAttribute('ItemClick')
    Require ($listView.GetAttribute('IsItemClickEnabled') -eq 'True') "$name must keep click navigation enabled."
    Require ($itemClick -eq 'ListView_ItemClick') "$name no longer uses the existing chat/profile navigation handler."
    Require ($listView.GetAttribute('SelectionMode') -eq 'None') "$name must not add an incompatible selection mode."
    Require ($listView.GetAttribute('HorizontalContentAlignment') -eq 'Stretch') "$name rows must use the available phone width."
    Require (-not [string]::IsNullOrWhiteSpace($listView.GetAttribute('AutomationProperties.Name'))) "$name must expose an accessible label to assistive technology."

    $templateHost = $listView.SelectSingleNode('./p:ListView.ItemTemplate', $namespaces)
    $template = if ($templateHost) { $templateHost.SelectSingleNode('./p:DataTemplate/p:Grid', $namespaces) } else { $null }
    Require ($null -ne $template) "$name must keep its actual inline Grid template."
    Require ($template.GetAttribute('MinHeight') -eq '72') "$name contact rows must meet the 72px mobile touch target."

    # ContainerContentChanging indexes visual children directly; preserve these
    # first four visual children in exactly the existing runtime order.
    $visualChildren = @($template.ChildNodes | Where-Object {
        $_.NodeType -eq [System.Xml.XmlNodeType]::Element -and
        $_.LocalName -ne 'Grid.RowDefinitions' -and $_.LocalName -ne 'Grid.ColumnDefinitions'
    })
    Require ($visualChildren.Count -eq 4) "$name template must retain four predictable direct visual children for recycling."
    Require ($visualChildren[0].LocalName -eq 'ProfilePicture' -and
        $visualChildren[1].LocalName -eq 'TextBlock' -and
        $visualChildren[2].LocalName -eq 'TextBlock' -and
        $visualChildren[3].LocalName -eq 'Border') "$name direct-child profile/title/status/separator order changed."

    $photo = $visualChildren[0]
    Require ($photo.GetAttribute('Width') -eq '48' -and $photo.GetAttribute('Height') -eq '48') "$name avatar must use the enlarged 48px size."
    if ($avatarDisabled) {
        Require ($photo.GetAttribute('IsEnabled') -eq 'False') "$name avatar must remain disabled as in the saved contacts interaction contract."
    }
    else {
        Require (-not $photo.HasAttribute('IsEnabled')) "$name avatar must retain its inherited search-result hit-testing behavior."
    }
    $title = $visualChildren[1]
    $subtitle = $visualChildren[2]
    Require ($title.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and $title.GetAttribute('MaxLines') -eq '1') "$name titles must remain single-line and safe for long localized names."
    Require ($subtitle.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and $subtitle.GetAttribute('MaxLines') -eq '1') "$name status/search metadata must remain one line."
    Require ($title.GetAttribute('FontSize') -eq '{StaticResource AmugramMobileTypeBody}') "$name title must use the shared mobile body token."
    Require ($subtitle.GetAttribute('FontSize') -eq '{StaticResource AmugramMobileTypeSecondary}') "$name subtitle must use the shared readable secondary token."

    $containerStyle = $listView.SelectSingleNode('./p:ListView.ItemContainerStyle/p:Style', $namespaces)
    Require ($null -ne $containerStyle) "$name must explicitly provide a predictable mobile item container."
    $setters = @($containerStyle.SelectNodes('./p:Setter', $namespaces))
    $setterMap = @{}
    foreach ($setter in $setters) { $setterMap[$setter.GetAttribute('Property')] = $setter.GetAttribute('Value') }
    Require ($setterMap['MinHeight'] -eq '72' -and $setterMap['HorizontalContentAlignment'] -eq 'Stretch' -and
        $setterMap['VerticalContentAlignment'] -eq 'Center' -and $setterMap['UseSystemFocusVisuals'] -eq 'True') "$name item container lost its touch, layout, or focus behavior."
}

$users = Get-ListView $xml $ns 'UsersListView'
$search = Get-ListView $xml $ns 'ContactsSearchListView'
foreach ($listView in $xml.SelectNodes('//p:ListView', $ns)) {
    Require ($listView.SelectNodes('./p:ListView.ItemContainerStyle', $ns).Count -le 1) "ListView '$($listView.GetAttribute('Name', $xamlNs))' assigns ItemContainerStyle more than once."
}
Test-ContactRow $users 'UsersListView' $true $ns
Test-ContactRow $search 'ContactsSearchListView' $false $ns

# Keep the two lines together around the row center beside the avatar.
$userText = @($users.SelectNodes('./p:ListView.ItemTemplate/p:DataTemplate/p:Grid/p:TextBlock', $ns))
Require ($userText.Count -eq 2 -and $userText[0].GetAttribute('VerticalAlignment') -eq 'Bottom' -and
    $userText[1].GetAttribute('VerticalAlignment') -eq 'Top' -and
    $userText[0].GetAttribute('Margin') -eq '0,0,16,1' -and
    $userText[1].GetAttribute('Margin') -eq '0,2,16,0') 'Contact status must sit directly below the name.'

Require ($users.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Contacts}') 'The saved contacts list lost its accessible name.'
Require ($search.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Search}') 'The contact search results lost their accessible name.'
Require ($users.GetAttribute('ChoosingItemContainer') -eq 'UsersListView_ChoosingItemContainer') 'UsersListView container reuse hook was removed.'
Require ($users.GetAttribute('ContainerContentChanging') -eq 'UsersListView_ContainerContentChanging') 'UsersListView phased/lazy row binding hook was removed.'
Require ($search.GetAttribute('ContainerContentChanging') -eq 'ContactsSearchListView_ContainerContentChanging') 'ContactsSearchListView phased/lazy row binding hook was removed.'
Require ($search.GetAttribute('SelectionChanged') -eq 'ListView_SelectionChanged') 'Contact search selection synchronization was removed.'
Require ($search.SelectSingleNode('./p:ListView.ItemContainerTransitions/p:TransitionCollection', $ns).ChildNodes.Count -eq 0) 'Search list transitions were enabled, increasing work on low-memory devices.'

foreach ($key in @('AmugramMobileTypeBody', 'AmugramMobileTypeSecondary', 'AmugramMobileTextPrimaryBrush', 'AmugramMobileTextSecondaryBrush', 'AmugramMobileSeparatorBrush')) {
    Require ($tokens.Contains("x:Key=`"$key`"")) "MainPage contact templates reference an undefined shared token '$key'."
}
Require ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'Shared mobile tokens are not merged into app resources.'

foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path $appRoot "Strings/$culture/Resources.resw"
    try { [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath)) }
    catch { throw "Could not parse $culture resource catalog: $_" }
    foreach ($key in @('Contacts', 'Search')) {
        $entry = $resources.SelectSingleNode("/root/data[@name='$key']/value")
        Require ($null -ne $entry -and -not [string]::IsNullOrWhiteSpace($entry.InnerText)) "$culture resources are missing '$key'."
    }
}

foreach ($handler in @('UsersListView_ChoosingItemContainer', 'UsersListView_ContainerContentChanging', 'ContactsSearchListView_ContainerContentChanging', 'ListView_ItemClick')) {
    Require ($code.Contains("$handler(")) "MainPage code-behind lost '$handler'."
}
Require ($code.Contains('args.RegisterUpdateCallback(UsersListView_ContainerContentChanging)') -and
    $code.Contains('args.RegisterUpdateCallback(ContactsSearchListView_ContainerContentChanging)')) 'Incremental virtualized row binding no longer resumes its later phases.'
Require ($code.Contains('content.Children[0] as ProfilePicture') -and
    $code.Contains('content.Children[1] as TextBlock') -and
    $code.Contains('content.Children[2] as TextBlock')) 'The redesigned templates no longer match the recycling code-behind child indexes.'
Require ($code.Contains('MasterDetail.NavigationService.NavigateToChat(chat, force: false)') -and
    $code.Contains('new CreatePrivateChat(user.Id, false)')) 'Contact/search profile-to-chat navigation was altered.'

Write-Output 'PASS: actual MainPage contact and contact-search inline templates use 72px mobile rows, 48px avatars, shared typography/colors, accessible list names, long-text handling, unchanged profile/chat navigation, and the original phased container recycling contract.'
