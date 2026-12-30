$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewPath = Join-Path $app 'Views/MainPage.xaml'
$codePath = Join-Path $app 'Views/MainPage.xaml.cs'
$mobileTokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'
$viewText = [IO.File]::ReadAllText((Resolve-Path $viewPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$mobileTokensText = [IO.File]::ReadAllText((Resolve-Path $mobileTokensPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function ExtractMethod([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method not found: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Method body not found: $signature" }

    $depth = 1
    $index = $open + 1
    while ($index -lt $source.Length -and $depth -gt 0) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
    }

    if ($depth -ne 0) { throw "Unbalanced method body: $signature" }
    return $source.Substring($start, $index - $start)
}

try { [xml]$view = $viewText }
catch { throw "MainPage XAML is invalid: $_" }
$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Get-UsedRow([string]$listName) {
    $list = $view.SelectSingleNode("//*[@x:Name='$listName' and local-name()='ListView']", $ns)
    Require ($null -ne $list) "The live '$listName' ListView is missing."

    $template = $list.SelectSingleNode("./*[local-name()='ListView.ItemTemplate']/*[local-name()='DataTemplate']", $ns)
    Require ($null -ne $template) "The live '$listName' DataTemplate is missing."
    $row = $template.SelectSingleNode("./*[local-name()='Grid']", $ns)
    Require ($null -ne $row) "The live '$listName' row root is no longer a Grid."

    $visual = @($row.ChildNodes | Where-Object {
        $_.NodeType -eq [Xml.XmlNodeType]::Element -and
        $_.LocalName -in @('ProfilePicture', 'TextBlock', 'Border')
    })
    Require ($visual.Count -eq 4 -and
        $visual[0].LocalName -eq 'ProfilePicture' -and
        $visual[1].LocalName -eq 'TextBlock' -and
        $visual[2].LocalName -eq 'TextBlock' -and
        $visual[3].LocalName -eq 'Border') `
        "'$listName' direct visual child order no longer matches MainPage.xaml.cs index-based recycling."

    return @{ List = $list; Row = $row; Avatar = $visual[0]; Title = $visual[1]; Subtitle = $visual[2]; Separator = $visual[3] }
}

# Prove these two templates are connected to the active collections and the existing phased handlers.
$contactsSource = $view.SelectSingleNode("//*[local-name()='CollectionViewSource' and @x:Name='ContactsResults']", $ns)
Require ($null -ne $contactsSource -and
    $contactsSource.GetAttribute('Source') -eq '{x:Bind ViewModel.Contacts.Search, Mode=OneWay}' -and
    $contactsSource.GetAttribute('IsSourceGrouped') -eq 'True') `
    'ContactsResults is no longer bound to the grouped contacts-search collection.'

$users = Get-UsedRow 'UsersListView'
Require ($users.List.GetAttribute('ItemsSource') -eq '{x:Bind ViewModel.Contacts.Items, Mode=OneWay}') `
    'The redesigned contacts row is not connected to ViewModel.Contacts.Items.'
Require ($users.List.GetAttribute('ItemClick') -eq 'ListView_ItemClick' -and
    $users.List.GetAttribute('ChoosingItemContainer') -eq 'UsersListView_ChoosingItemContainer' -and
    $users.List.GetAttribute('ContainerContentChanging') -eq 'UsersListView_ContainerContentChanging' -and
    $users.List.GetAttribute('IsItemClickEnabled') -eq 'True' -and
    $users.List.GetAttribute('SelectionMode') -eq 'None') `
    'Contacts click, prepared-container, phased-recycling or selection behavior changed.'

$search = Get-UsedRow 'ContactsSearchListView'
Require ($search.List.GetAttribute('ItemsSource') -eq '{x:Bind ContactsResults.View, Mode=OneWay}') `
    'The redesigned search row is not connected to ContactsResults.View.'
Require ($search.List.GetAttribute('ItemClick') -eq 'ListView_ItemClick' -and
    $search.List.GetAttribute('SelectionChanged') -eq 'ListView_SelectionChanged' -and
    $search.List.GetAttribute('ContainerContentChanging') -eq 'ContactsSearchListView_ContainerContentChanging' -and
    $search.List.GetAttribute('IsItemClickEnabled') -eq 'True' -and
    $search.List.GetAttribute('SelectionMode') -eq 'None') `
    'Contact-search click, selection or phased-recycling behavior changed.'

foreach ($row in @($users, $search)) {
    Require ($row.Row.GetAttribute('MinHeight') -eq '72') 'A live contact row lost its 72px mobile touch target.'
    Require ($row.Avatar.GetAttribute('Width') -eq '48' -and
        $row.Avatar.GetAttribute('Height') -eq '48' -and
        $row.Avatar.GetAttribute('Grid.RowSpan') -eq '2') `
        'The mobile contact avatar geometry changed.'
    Require ($row.Title.GetAttribute('Grid.Column') -eq '1' -and
        $row.Title.GetAttribute('Grid.Row') -eq '0' -and
        $row.Title.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and
        $row.Title.GetAttribute('TextWrapping') -eq 'NoWrap' -and
        $row.Title.GetAttribute('FontSize') -eq '{StaticResource AmugramMobileTypeBody}' -and
        $row.Title.GetAttribute('FontWeight') -eq 'SemiBold') `
        'The emphasized, tokenized, bounded peer-name line changed.'
    Require ($row.Subtitle.GetAttribute('Grid.Column') -eq '1' -and
        $row.Subtitle.GetAttribute('Grid.Row') -eq '1' -and
        $row.Subtitle.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and
        $row.Subtitle.GetAttribute('TextWrapping') -eq 'NoWrap' -and
        $row.Subtitle.GetAttribute('MaxLines') -eq '1' -and
        $row.Subtitle.GetAttribute('FontSize') -eq '{StaticResource AmugramMobileTypeSecondary}') `
        'The one-line status/username treatment changed.'
    Require ($row.Separator.GetAttribute('Grid.Column') -eq '1' -and
        $row.Separator.GetAttribute('Height') -eq '1' -and
        $row.Separator.GetAttribute('IsHitTestVisible') -eq 'False' -and
        $row.Separator.GetAttribute('Background') -eq '{StaticResource AmugramMobileSeparatorBrush}') `
        'The inset, theme-aware separator changed or can intercept row input.'
}
Require ($users.Avatar.GetAttribute('IsEnabled') -eq 'False' -and -not $search.Avatar.HasAttribute('IsEnabled')) `
    'The contacts and contact-search avatar hit-testing contracts changed.'

# MainPage code uses child indexes, then phase callbacks; preserve exact visible controls and API gates.
$usersChanging = ExtractMethod $codeText 'private void UsersListView_ContainerContentChanging('
$searchChanging = ExtractMethod $codeText 'private void ContactsSearchListView_ContainerContentChanging('
$listClick = ExtractMethod $codeText 'private void ListView_ItemClick('
$navigate = ExtractMethod $codeText 'public async void Navigate(object item)'
Require ($usersChanging.Contains('args.InRecycleQueue') -and
    $usersChanging.Contains('content.Children[0] as ProfilePicture') -and
    $usersChanging.Contains('content.Children[1] as TextBlock') -and
    $usersChanging.Contains('content.Children[2] as TextBlock') -and
    $usersChanging.Contains('args.RegisterUpdateCallback(UsersListView_ContainerContentChanging)') -and
    $usersChanging.Contains('LastSeenConverter.GetLabel(user, false)') -and
    $usersChanging.Contains('UserStatusOnline') -and
    $usersChanging.Contains('args.Handled = true;')) `
    'Contacts list no longer preserves recycled child indexes, phased data, online state and callback completion.'
Require ($searchChanging.Contains('args.InRecycleQueue') -and
    $searchChanging.Contains('content.Children[0] as ProfilePicture') -and
    $searchChanging.Contains('content.Children[1] as TextBlock') -and
    $searchChanging.Contains('content.Children[2] as TextBlock') -and
    $searchChanging.Contains('ApiInfo.CanUseTextHighlighters') -and
    $searchChanging.Contains('subtitle.TextHighlighters.Add(highligher)') -and
    $searchChanging.Contains('subtitle.TextHighlighters.Clear()') -and
    $searchChanging.Contains('args.RegisterUpdateCallback(ContactsSearchListView_ContainerContentChanging)') -and
    $searchChanging.Contains('args.Handled = true;')) `
    'Search results no longer keep their highlight, recycle or phased-callback behavior.'
Require ($listClick.Contains('Navigate(e.ClickedItem);') -and
    $navigate.Contains('item is SearchResult result') -and
    $navigate.Contains('item = result.User;') -and
    $navigate.Contains('CreatePrivateChat(user.Id, false)') -and
    $navigate.Contains('NavigateToChat(chat, force: false)')) `
    'Contact/search item clicks no longer reach the existing private-chat route.'

foreach ($key in @('AmugramMobileTextPrimaryBrush', 'AmugramMobileTextSecondaryBrush', 'AmugramMobileSeparatorBrush')) {
    Require ($mobileTokensText.Contains("x:Key=`"$key`"")) "Mobile token dictionary is missing '$key'."
}
Require ($viewText.Contains('AmugramMobileTextPrimaryBrush') -and
    $viewText.Contains('AmugramMobileTextSecondaryBrush') -and
    -not [regex]::IsMatch(($users.Row.OuterXml + $search.Row.OuterXml), '(?i)(Foreground|Background|Fill|Stroke)="\s*#[0-9A-F]{6,8}')) `
    'The contact name/status colors no longer adapt to the selected theme.'
Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) `
    'The project no longer targets Windows 10 Mobile API 15063.'

Write-Output 'PASS: both live MainPage contact templates are bound to their real item collections; direct child order, item actions, selection, phased recycling, online/status display, search highlighting, localized text sources, light/dark brushes and API 15063 validated.'
