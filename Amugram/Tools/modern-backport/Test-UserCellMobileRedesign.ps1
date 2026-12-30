$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$cellPath = Join-Path $app 'Controls/Cells/UserCell.xaml'
$cellCodePath = Join-Path $app 'Controls/Cells/UserCell.xaml.cs'
$mainViewPath = Join-Path $app 'Views/MainPage.xaml'
$mainCodePath = Join-Path $app 'Views/MainPage.xaml.cs'
$themePath = Join-Path $app 'Themes/ThemeSystem.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'
$cellText = [IO.File]::ReadAllText((Resolve-Path $cellPath))
$cellCode = [IO.File]::ReadAllText((Resolve-Path $cellCodePath))
$mainViewText = [IO.File]::ReadAllText((Resolve-Path $mainViewPath))
$mainCode = [IO.File]::ReadAllText((Resolve-Path $mainCodePath))
$themeText = [IO.File]::ReadAllText((Resolve-Path $themePath))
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

try { [xml]$cell = $cellText }
catch { throw "UserCell XAML is invalid: $_" }
try { [xml]$theme = $themeText }
catch { throw "ThemeSystem XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($cell.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$themeNs = New-Object Xml.XmlNamespaceManager($theme.NameTable)
$themeNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

Require ($cell.DocumentElement.LocalName -eq 'Grid' -and
    $cell.DocumentElement.GetAttribute('x:Class') -eq 'Amugram.Controls.Cells.UserCell') `
    'UserCell must remain the existing Grid-based partial class.'
Require ($cell.DocumentElement.GetAttribute('MinHeight') -eq '64') `
    'The row no longer reserves a compact, comfortable 64px mobile target.'
Require ($null -ne $cell.SelectSingleNode("//*[@x:Name='Photo' and @Width='40' and @Height='40']", $ns)) `
    'The contact avatar no longer has the intended compact 40px rendering size.'

foreach ($name in @('Photo', 'TitleLabel', 'SubtitleLabel', 'EmojiStatusIcon')) {
    Require ($null -ne $cell.SelectSingleNode("//*[@x:Name='$name']", $ns)) `
        "The existing phased-update element '$name' was removed or renamed."
}

$title = $cell.SelectSingleNode("//*[@x:Name='TitleLabel']", $ns)
$subtitle = $cell.SelectSingleNode("//*[@x:Name='SubtitleLabel']", $ns)
$emoji = $cell.SelectSingleNode("//*[@x:Name='EmojiStatusIcon']", $ns)
Require ($title.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and
    $title.GetAttribute('TextWrapping') -eq 'NoWrap' -and
    $title.GetAttribute('FontSize') -eq '16' -and
    $title.GetAttribute('FontWeight') -eq 'SemiBold') `
    'Long contact names no longer use a single clear, emphasized line.'
Require ($subtitle.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and
    $subtitle.GetAttribute('TextWrapping') -eq 'NoWrap' -and
    $subtitle.GetAttribute('MaxLines') -eq '1' -and
    $subtitle.GetAttribute('FontSize') -eq '13') `
    'The last-seen/status label no longer has a readable single-line secondary treatment.'
Require ($emoji.GetAttribute('Width') -eq '18' -and $emoji.GetAttribute('Height') -eq '18' -and
    $emoji.GetAttribute('Visibility') -eq 'Collapsed') `
    'The optional emoji status no longer retains its reserved, initially hidden slot.'
Require ($null -ne $cell.SelectSingleNode("//*[@x:Name='TitleLabel' and @Grid.Column='0']", $ns) -and
    $null -ne $cell.SelectSingleNode("//*[@x:Name='EmojiStatusIcon' and @Grid.Column='1']", $ns)) `
    'The flexible name / fixed emoji-status composition is missing.'
Require ($null -ne $cell.SelectSingleNode("//*[@x:Name='SubtitleLabel' and @Grid.Row='1']", $ns)) `
    'User status is no longer placed on its own second reading line.'
Require ($null -ne $cell.SelectSingleNode("//*[@x:Name='RowSeparator' and @Height='1']", $ns)) `
    'The inset row divider is missing.'

# This component is populated by the existing phased callback, not XAML binding or row-local click handlers.
Require (-not [regex]::IsMatch($cellText, '\{\s*(x:Bind|Binding)\b')) `
    'UserCell unexpectedly gained a binding that could conflict with phased recycling.'
Require (-not [regex]::IsMatch($cellText, '\b(Click|ContextRequested)\s*=')) `
    'A row-local click/context handler was introduced; parent list actions must remain the owner.'

$update = ExtractMethod $cellCode 'public void UpdateUser(IProtoService protoService, ContainerContentChangingEventArgs args, TypedEventHandler<ListViewBase, ContainerContentChangingEventArgs> callback)'
Require ($update.Contains('var user = args.Item as User;') -and $update.Contains('if (user == null)')) `
    'The phased row updater no longer handles User items safely.'
Require ($update.Contains('TitleLabel.Text = user.GetFullName();') -and
    $update.Contains('CustomEmojiInlineHelper.UpdateEmojiStatus(protoService, user, EmojiStatusIcon, 17);')) `
    'Name or emoji-status population changed.'
Require ($update.Contains('SubtitleLabel.Text = LastSeenConverter.GetLabel(user, false);')) `
    'Localized last-seen/status population changed.'
Require ($update.Contains('Photo.Source = PlaceholderHelper.GetUser(protoService, user, 36);')) `
    'The existing low-cost avatar/placeholder load path changed.'
Require ($update.Contains('if (args.Phase < 2)') -and
    $update.Contains('args.RegisterUpdateCallback(callback);') -and
    $update.Contains('args.Handled = true;')) `
    'Virtualized phase callbacks are no longer registered/handled through the existing recycle contract.'

# The visible contacts and search lists currently use their own parent-owned templates; keep their
# click routes, phased search highlight, status color and avatar refresh independent of this component.
$usersList = $mainViewText.Contains('x:Name="UsersListView"') -and
    $mainViewText.Contains('ItemsSource="{x:Bind ViewModel.Contacts.Items, Mode=OneWay}"') -and
    $mainViewText.Contains('ItemClick="ListView_ItemClick"') -and
    $mainViewText.Contains('ContainerContentChanging="UsersListView_ContainerContentChanging"')
Require ($usersList) 'The existing contacts list navigation/recycling hooks changed.'
$searchList = $mainViewText.Contains('x:Name="ContactsSearchListView"') -and
    $mainViewText.Contains('ItemsSource="{x:Bind ContactsResults.View, Mode=OneWay}"') -and
    $mainViewText.Contains('ItemClick="ListView_ItemClick"') -and
    $mainViewText.Contains('ContainerContentChanging="ContactsSearchListView_ContainerContentChanging"')
Require ($searchList) 'The existing contact-search list bindings/events changed.'
$usersChanging = ExtractMethod $mainCode 'private void UsersListView_ContainerContentChanging('
$searchChanging = ExtractMethod $mainCode 'private void ContactsSearchListView_ContainerContentChanging('
$listClick = ExtractMethod $mainCode 'private void ListView_ItemClick('
$navigate = ExtractMethod $mainCode 'public async void Navigate(object item)'
Require ($usersChanging.Contains('args.InRecycleQueue') -and
    $usersChanging.Contains('args.RegisterUpdateCallback(UsersListView_ContainerContentChanging)') -and
    $usersChanging.Contains('LastSeenConverter.GetLabel(user, false)') -and
    $usersChanging.Contains('UserStatusOnline')) `
    'The visible contact list no longer recycles rows or displays the online status color.'
Require ($searchChanging.Contains('ApiInfo.CanUseTextHighlighters') -and
    $searchChanging.Contains('subtitle.TextHighlighters.Add(highligher)') -and
    $searchChanging.Contains('subtitle.TextHighlighters.Clear()') -and
    $searchChanging.Contains('PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36)')) `
    'The visible search list no longer resets query highlights or rebinds avatars on recycled rows.'
Require ($listClick.Contains('Navigate(e.ClickedItem);') -and
    $navigate.Contains('item is SearchResult result') -and
    $navigate.Contains('item = result.User;') -and
    $navigate.Contains('CreatePrivateChat(user.Id, false)')) `
    'Contact/search item clicks no longer reach the existing private-chat route.'

$dictionary = $theme.SelectSingleNode("/*[local-name()='ResourceDictionary']/*[local-name()='ResourceDictionary.ThemeDictionaries']", $themeNs)
Require ($null -ne $dictionary) 'ThemeSystem no longer defines theme-specific resources.'
foreach ($themeName in @('Dark', 'Light')) {
    $variant = $dictionary.SelectSingleNode("*[local-name()='ResourceDictionary' and @x:Key='$themeName']", $themeNs)
    Require ($null -ne $variant) "The '$themeName' resource dictionary is missing."
    Require ($null -ne $variant.SelectSingleNode("*[@x:Key='TelegramSeparatorMediumBrush']", $themeNs)) `
        "The inset divider has no theme-aware brush in '$themeName'."
}
Require ($cellText.Contains('SystemControlForegroundBaseHighBrush') -and
    $cellText.Contains('SystemControlForegroundBaseMediumBrush') -and
    -not [regex]::IsMatch($cellText, '(?i)(Foreground|Background|Fill|Stroke)="\s*#[0-9A-F]{6,8}')) `
    'The peer/status hierarchy no longer uses theme-aware text colors.'
Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) `
    'The project no longer targets Windows 10 Mobile API 15063.'

Write-Output 'PASS: UserCell XML, named/phased updates, avatar/status and emoji paths, parent contact/search click and recycle contracts, query highlighting, theme brushes and API 15063 validated.'
