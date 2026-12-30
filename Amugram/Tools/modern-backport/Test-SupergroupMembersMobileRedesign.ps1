$ErrorActionPreference = 'Stop'

$appRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$xamlPath = Join-Path $appRoot 'Views/Supergroups/SupergroupMembersView.xaml'
$codePath = Join-Path $appRoot 'Views/Supergroups/SupergroupMembersView.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Supergroups/SupergroupMembersViewModel.cs'
$profilePath = Join-Path $appRoot 'Views/ProfilePage.xaml.cs'
$collectionPath = Join-Path $appRoot 'ViewModels/ProfileViewModel.cs'
$incrementalPath = Join-Path $appRoot 'Collections/IncrementalCollection.cs'
$tableListPath = Join-Path $appRoot 'Controls/TableListView.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

$xamlText = [IO.File]::ReadAllText($xamlPath)
$xaml = [xml]$xamlText
$code = [IO.File]::ReadAllText($codePath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$profile = [IO.File]::ReadAllText($profilePath)
$collection = [IO.File]::ReadAllText($collectionPath)
$incremental = [IO.File]::ReadAllText($incrementalPath)
$tableList = [IO.File]::ReadAllText($tableListPath)

function Find-NamedElement([System.Xml.XmlDocument]$document, [string]$name) {
    $ns = [System.Xml.XmlNamespaceManager]::new($document.NameTable)
    $ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
    $node = $document.SelectSingleNode("//*[@x:Name='$name']", $ns)
    if ($null -eq $node) { throw "Missing XAML element: $name" }
    return $node
}

function Require([bool]$condition, [string]$message) {
    if (!$condition) { throw $message }
}

function Require-Contains([string]$source, [string]$text, [string]$message) {
    Require $source.Contains($text) $message
}

function Read-Method([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method is missing: $signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 0
    for ($index = $open; $index -lt $source.Length; $index++) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $index - $start + 1) }
        }
    }
    throw "Unbalanced method: $signature"
}

Require ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Supergroups.SupergroupMembersView') 'Members view XAML class changed.'

# Preserve the named controls/events relied on by the view, its profile host,
# and the recycled-row callbacks.
foreach ($name in @('Header','MainHeader','Title','SearchField','ContentPanel','ScrollingHost','ListHeader','AddNewPanel','AddNew','Footer')) {
    $null = Find-NamedElement $xaml $name
}
foreach ($contract in @(
    'Click="Search_Click"',
    'LostFocus="Search_LostFocus"',
    'TextChanged="Search_TextChanged"',
    'ItemClick="ListView_ItemClick"',
    'ChoosingItemContainer="OnChoosingItemContainer"',
    'ContainerContentChanging="OnContainerContentChanging"'
)) {
    Require-Contains $xamlText $contract "XAML interaction hook was removed: $contract"
}
foreach ($contract in @(
    'ItemsSource="{x:Bind ViewModel.Search, Mode=OneWay}"',
    'ItemsSource="{x:Bind ViewModel.Members}"',
    'Command="{x:Bind ViewModel.AddCommand}"',
    'ItemTemplate="{StaticResource MemberTemplate}"',
    'SelectionMode="None"',
    'IsItemClickEnabled="True"'
)) {
    Require-Contains $xamlText $contract "Existing list binding/behavior changed: $contract"
}

# The first four visual children of MemberTemplate are intentionally kept in
# the order consumed by OnContainerContentChanging; the separator is appended.
$template = $xaml.SelectSingleNode("//*[local-name()='DataTemplate' and @*[local-name()='Key']='MemberTemplate']")
Require ($null -ne $template) 'Virtualized member template missing.'
$templateGrid = $template.SelectSingleNode("./*[local-name()='Grid']")
Require ($null -ne $templateGrid) 'Member template must keep a Grid root for the recycling callback.'
$visualChildren = @($templateGrid.ChildNodes | Where-Object {
    $_.NodeType -eq [System.Xml.XmlNodeType]::Element -and $_.LocalName -notin @('Grid.RowDefinitions','Grid.ColumnDefinitions')
})
$expectedChildren = @('ProfilePicture','RichTextBlock','TextBlock','TextBlock','Rectangle')
Require ($visualChildren.Count -eq $expectedChildren.Count) 'Member template child count changed; review the recycled-row callback indices.'
for ($index = 0; $index -lt $expectedChildren.Count; $index++) {
    Require ($visualChildren[$index].LocalName -eq $expectedChildren[$index]) "Member template child $index must remain $($expectedChildren[$index])."
}
Require-Contains $code 'content.Children[0] as ProfilePicture' 'Recycle callback must still bind the first child as the avatar.'
Require-Contains $code 'content.Children[1] as RichTextBlock' 'Recycle callback must still bind the second child as the member name.'
Require-Contains $code 'content.Children[2] as TextBlock' 'Recycle callback must still bind the third child as the member state.'
Require-Contains $code 'content.Children[3] as TextBlock' 'Recycle callback must still bind the fourth child as the role/tag.'
$photo = $visualChildren[0]
Require ($photo.GetAttribute('Width') -ge 44 -and $photo.GetAttribute('Height') -ge 44) 'Member avatar must keep a 44px+ touch/visual target.'
Require ($photo.GetAttribute('AutomationProperties.Name') -eq '{CustomResource AccDescrProfilePicture}') 'Member avatar accessibility label changed.'
Require ($templateGrid.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}') 'Member row must use the shared 56px minimum-height token.'

# Verify shared mobile resources are defined and the row/header controls remain
# touch-sized. No new layout APIs beyond the Windows 10 Mobile 15063 floor.
$tokenNames = @('AmugramMobileRowMinimum','AmugramMobileListRowPadding','AmugramMobileSecondaryTextStyle','AmugramMobileSeparatorBrush','AmugramMobileRadiusCard','AmugramMobileTouchPreferred')
$tokenDoc = [xml][IO.File]::ReadAllText($tokensPath)
$tokenNs = [System.Xml.XmlNamespaceManager]::new($tokenDoc.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
foreach ($token in $tokenNames) {
    Require-Contains $xamlText $token "Mobile token not used: $token"
    Require ($null -ne $tokenDoc.SelectSingleNode("//*[@x:Key='$token']", $tokenNs)) "Referenced mobile token is undefined: $token"
}
$searchButton = $xaml.SelectSingleNode("//*[local-name()='GlyphButton' and @Click='Search_Click']")
Require ($searchButton.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Search}') 'Search action needs an accessible localized name.'
Require ($searchButton.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileTouchPreferred}') 'Search action must retain a phone-sized target.'
$searchField = Find-NamedElement $xaml 'SearchField'
Require ($searchField.GetAttribute('InputScope') -eq 'Search') 'Member search must keep the system search keyboard.'
Require ($searchField.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Search}') 'Search field needs an accessible localized name.'
Require ($searchField.GetAttribute('Visibility') -eq 'Collapsed') 'Search overlay must remain collapsed until explicitly opened.'
$addPanel = Find-NamedElement $xaml 'AddNewPanel'
Require ($addPanel.GetAttribute('Visibility') -eq 'Collapsed') 'Invite/add panel must remain hidden until member permissions are loaded.'
Require ((Find-NamedElement $xaml 'AddNew').GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}') 'Invite/add action must use the mobile row target.'
Require-Contains $xamlText 'Text="{CustomResource ChannelMembersInfo}"' 'Existing localized members footer/empty-list information must remain.'
Require-Contains $xamlText 'AutomationProperties.Name="{Binding ElementName=Title, Path=Text}"' 'Main member list must expose its live member/subscriber title to accessibility.'

# Preserve the two-list search swap, group/title logic, invite permission gate,
# role labels, context menu, and normal profile navigation.
$searchOpen = Read-Method $code 'private void Search_Click('
Require-Contains $searchOpen 'MainHeader.Visibility = Visibility.Collapsed' 'Opening member search must hide the normal header.'
Require-Contains $searchOpen 'SearchField.Focus(FocusState.Keyboard)' 'Opening member search must focus the search field.'
$searchLost = Read-Method $code 'private void Search_LostFocus('
Require-Contains $searchLost 'string.IsNullOrEmpty(SearchField.Text)' 'Search header must stay open while a query remains.'
$searchChanged = Read-Method $code 'private void Search_TextChanged('
Require-Contains $searchChanged 'ContentPanel.Visibility = Visibility.Collapsed' 'A nonempty query must show search results instead of the member list.'
Require-Contains $searchChanged 'ContentPanel.Visibility = Visibility.Visible' 'Clearing search must restore the grouped member list.'
Require-Contains $code 'ViewModel.Find(SearchField.Text)' 'Throttled member search must continue using the view model.'
Require-Contains $code 'observable.Throttle(TimeSpan.FromMilliseconds(Constants.TypingTimeout))' 'Search keystrokes must remain throttled.'
$back = Read-Method $code 'public void OnBackRequested('
Require-Contains $back 'SearchField.Text = string.Empty' 'Back from the search overlay must clear its query.'
Require-Contains $back 'Search_LostFocus(null, null)' 'Back from search must restore the standard member header.'

$updateSupergroup = Read-Method $code 'public void UpdateSupergroup(Chat chat, Supergroup group)'
Require-Contains $updateSupergroup 'group.IsChannel ? Strings.Resources.ChannelSubscribers : Strings.Resources.ChannelMembers' 'Group/channel title selection changed.'
Require-Contains $updateSupergroup 'group.CanInviteUsers()' 'Add-subscriber visibility must remain permission-gated.'
Require-Contains $updateSupergroup 'group.IsChannel ? Visibility.Visible : Visibility.Collapsed' 'Channel-only members footer visibility changed.'
$updateBasic = Read-Method $code 'public void UpdateBasicGroup(Chat chat, BasicGroup group)'
Require-Contains $updateBasic 'Strings.Resources.ChannelMembers' 'Basic-group title must remain localized as members.'
Require-Contains $updateBasic 'group.CanInviteUsers()' 'Add-member visibility must remain permission-gated.'
Require-Contains $updateBasic 'Footer.Visibility = Visibility.Collapsed' 'Basic groups must keep their existing footer state.'
$embeddedUpdate = Read-Method $code 'public void Update(bool embedded, bool locked)'
Require-Contains $embeddedUpdate 'Header.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible' 'Embedded profile mode must keep the host header.'
Require-Contains $embeddedUpdate 'ListHeader.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible' 'Embedded profile mode must keep duplicate add/search header content hidden.'
Require-Contains $embeddedUpdate 'Footer.Visibility = Visibility.Collapsed' 'Embedded profile mode must keep the standalone footer hidden.'

$chooseContainer = Read-Method $code 'private void OnChoosingItemContainer('
Require-Contains $chooseContainer 'args.ItemContainer.ContextRequested += Member_ContextRequested' 'Recycled member rows must retain their context menu.'
Require-Contains $code 'ViewModel.MemberPromoteCommand' 'Admin-management route disappeared from the member context menu.'
Require-Contains $code 'ViewModel.MemberRestrictCommand' 'Permissions/restriction route disappeared from the member context menu.'
Require-Contains $code 'ViewModel.MemberRemoveCommand' 'Existing member-removal context command disappeared.'
Require-Contains $code 'ViewModel.NavigationService.NavigateToSender(member.MemberId)' 'Member taps must keep opening the member profile.'
Require-Contains $code 'MemberPromoteCommand' 'Promote route must remain declared in the production view model.'
Require-Contains $viewModel 'typeof(SupergroupEditAdministratorPage)' 'Promote command must keep its administrator editor route.'
Require-Contains $viewModel 'typeof(SupergroupEditRestrictedPage)' 'Restrict command must keep its permissions editor route.'
Require-Contains $viewModel 'new AddChatMember' 'Invite command must keep the existing TDLib add-member request path.'
$tagPermission = Read-Method $code 'private bool CanEditMemberTag('
Require-Contains $tagPermission 'user.UserId == ViewModel.CacheService.Options.MyId' 'The self member-tag exception must remain.'
Require-Contains $tagPermission 'myStatus is ChatMemberStatusCreator' 'Creator tag permission must remain.'
Require-Contains $tagPermission 'administrator.Rights.CanManageTags' 'Administrator tag permission must remain rights-gated.'
$rowUpdate = Read-Method $code 'private void OnContainerContentChanging('
Require-Contains $rowUpdate 'user.GetFullName()' 'Member title must continue to be sourced from the user model.'
Require-Contains $rowUpdate 'member.Tag' 'Custom member tags must remain displayed.'
Require-Contains $rowUpdate 'Strings.Resources.ChannelCreator' 'Creator title fallback must remain localized.'
Require-Contains $rowUpdate 'Strings.Resources.ChannelAdmin' 'Admin title fallback must remain localized.'
Require-Contains $rowUpdate 'member.Status is ChatMemberStatusAdministrator' 'Admin rows must retain their role state.'
Require-Contains $rowUpdate 'member.Status is ChatMemberStatusCreator' 'Creator rows must retain their role state.'

# Confirm the actual profile tab host, incremental loading and the unchanged
# ListView-based virtualization path.
Require-Contains $profile 'new SupergroupMembersView { DataContext = ViewModel.SupergroupMembers, IsEmbedded = true }' 'Profile must continue hosting this view as the embedded members tab.'
Require-Contains $code 'Header.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible' 'Embedded profile mode must continue using the host navigation header.'
Require-Contains $code 'ScrollingHost.EdgeToEdge = embedded' 'Embedded profile width behavior changed.'
Require-Contains $code 'Footer.Visibility = Visibility.Collapsed' 'Embedded profile mode must keep its existing footer state.'
Require-Contains $collection 'class ChatMemberGroupedCollection : IncrementalCollection<object>' 'Grouped members must remain incrementally loaded.'
Require-Contains $incremental 'IGroupSupportIncrementalLoading : ISupportIncrementalLoading' 'The shared collection must retain UWP incremental-loading support.'
Require-Contains $tableList 'class TableListView : ListView' 'The member host must retain the virtualized ListView control.'
Require-Contains $tableList 'if (root == null || !ApiInfo.CanCreateGeometricClip)' 'Rounded clipping must remain guarded for older Windows API levels.'
Require (!$xamlText.Contains('<ItemsPanelTemplate>')) 'Do not replace the default virtualizing list panel with a nonvirtualizing stack panel.'

$project = [xml][IO.File]::ReadAllText($projectPath)
$minVersionNode = $project.SelectSingleNode("//*[local-name()='TargetPlatformMinVersion']")
Require ($null -ne $minVersionNode -and [version]$minVersionNode.InnerText -ge [version]'10.0.15063.0') 'Project must retain the Windows 10 Mobile 15063 API floor.'

Write-Output 'PASS: members XAML, 56px virtualized rows, recycled child indices, self/group/channel titles, search/back, add/admin/permissions/profile routes, permissions visibility, accessibility, shared resources and API 15063.'
Write-Output 'SOURCE-ONLY: no member, invite, admin or permission action was invoked; no build/install/Lumia verification was performed.'
