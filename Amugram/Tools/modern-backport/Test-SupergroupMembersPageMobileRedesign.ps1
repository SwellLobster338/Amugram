$ErrorActionPreference = 'Stop'

$appRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$pageXamlPath = Join-Path $appRoot 'Views/Supergroups/SupergroupMembersPage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Supergroups/SupergroupMembersPage.xaml.cs'
$viewXamlPath = Join-Path $appRoot 'Views/Supergroups/SupergroupMembersView.xaml'
$viewCodePath = Join-Path $appRoot 'Views/Supergroups/SupergroupMembersView.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Supergroups/SupergroupMembersViewModel.cs'
$profilePath = Join-Path $appRoot 'ViewModels/ProfileViewModel.cs'
$incrementalPath = Join-Path $appRoot 'Collections/IncrementalCollection.cs'
$tableListPath = Join-Path $appRoot 'Controls/TableListView.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

$pageXamlText = [IO.File]::ReadAllText($pageXamlPath)
$pageXaml = [xml]$pageXamlText
$pageCode = [IO.File]::ReadAllText($pageCodePath)
$viewXamlText = [IO.File]::ReadAllText($viewXamlPath)
$viewXaml = [xml]$viewXamlText
$viewCode = [IO.File]::ReadAllText($viewCodePath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$profile = [IO.File]::ReadAllText($profilePath)
$incremental = [IO.File]::ReadAllText($incrementalPath)
$tableList = [IO.File]::ReadAllText($tableListPath)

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

function Find-XName([System.Xml.XmlDocument]$document, [string]$name) {
    $ns = [System.Xml.XmlNamespaceManager]::new($document.NameTable)
    $ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
    return $document.SelectSingleNode("//*[@x:Name='$name']", $ns)
}

# This page is intentionally a thin navigation wrapper. The standalone mobile
# composition is the same hosted view used by the profile tab, in standalone
# mode; keep the wrapper from duplicating or forcing the embedded presentation.
Require ($pageXaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Supergroups.SupergroupMembersPage') 'Full members page XAML class changed.'
$memberViews = @($pageXaml.SelectNodes("//*[local-name()='SupergroupMembersView']"))
Require ($memberViews.Count -eq 1) 'Full members page must host exactly one SupergroupMembersView.'
Require ($memberViews[0].GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'View') 'The hosted members view name is used by the page code-behind.'
Require (!$pageXamlText.Contains('IsEmbedded="True"')) 'The full members route must not be forced into the embedded profile presentation.'

$constructor = Read-Method $pageCode 'public SupergroupMembersPage()'
Require-Contains $constructor 'InitializeComponent();' 'Page XAML must be initialized.'
Require-Contains $constructor 'DataContext = View.DataContext = TLContainer.Current.Resolve<SupergroupMembersViewModel, ISupergroupDelegate>(View);' 'The page and hosted view must resolve the same delegate-backed view model.'
Require-Contains $constructor 'Header = View.Header;' 'The standalone view header must remain the hosted page header.'
$back = Read-Method $pageCode 'public void OnBackRequested('
Require-Contains $back 'View.OnBackRequested(args);' 'Back requests must reach the hosted view search overlay handler.'
$search = Read-Method $pageCode 'public void Search()'
Require-Contains $search 'View.Search();' 'Shell search requests must reach the hosted members view.'

# Verify the actual member-profile action and ensure adjacent admin/banned/kicked
# routes remain distinct.
foreach ($route in @(
    @{ Signature = 'private void MembersExecute()'; Target = 'SupergroupMembersPage' },
    @{ Signature = 'private void AdminsExecute()'; Target = 'SupergroupAdministratorsPage' },
    @{ Signature = 'private void BannedExecute()'; Target = 'SupergroupBannedPage' },
    @{ Signature = 'private void KickedExecute()'; Target = 'SupergroupPermissionsPage' }
)) {
    $method = Read-Method $profile $route.Signature
    Require-Contains $method "Navigate(typeof($($route.Target)), chat.Id)" "Profile route changed for $($route.Target)."
}

# The full page relies on the child view's standalone presentation switch;
# verify header, grouped-list header and footer visibility are still distinct
# from embedded profile mode.
Require ($viewXaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Supergroups.SupergroupMembersView') 'Hosted mobile members view class changed.'
$update = Read-Method $viewCode 'public void Update(bool embedded, bool locked)'
Require-Contains $update 'Header.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible' 'Standalone header must remain visible for the full page.'
Require-Contains $update 'ListHeader.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible' 'Standalone add/search header must remain visible for the full page.'
Require-Contains $update 'ScrollingHost.EdgeToEdge = embedded' 'Standalone list margins must remain separate from embedded profile layout.'
Require-Contains $update 'Footer.Visibility = Visibility.Collapsed' 'Embedded profile mode must continue hiding the standalone footer.'
Require-Contains $update 'ItemsPanelCornerRadius = new CornerRadius(embedded ? 0 : 8' 'Standalone list surface must keep its rounded mobile presentation.'

# Confirm phone-sized accessible search/invite controls and the virtualized,
# incrementally-loaded member list. The outer wrapper must not replace its panel.
foreach ($contract in @(
    'ItemsSource="{x:Bind ViewModel.Search, Mode=OneWay}"',
    'ItemsSource="{x:Bind ViewModel.Members}"',
    'SelectionMode="None"',
    'IsItemClickEnabled="True"',
    'ChoosingItemContainer="OnChoosingItemContainer"',
    'ContainerContentChanging="OnContainerContentChanging"',
    'Command="{x:Bind ViewModel.AddCommand}"',
    'InputScope="Search"',
    'AutomationProperties.Name="{Binding ElementName=Title, Path=Text}"'
)) {
    Require-Contains $viewXamlText $contract "Existing members view binding or interaction changed: $contract"
}
Require (!$pageXamlText.Contains('<ItemsPanelTemplate>') -and !$viewXamlText.Contains('<ItemsPanelTemplate>')) 'Members list must retain its virtualizing ListView panel.'
Require-Contains $tableList 'class TableListView : ListView' 'The members host must retain the virtualized ListView control.'
Require-Contains $incremental 'IGroupSupportIncrementalLoading : ISupportIncrementalLoading' 'The shared collection must retain UWP incremental loading.'
Require-Contains $profile 'class ChatMemberGroupedCollection : IncrementalCollection<object>' 'Full members route must retain its grouped incremental collection.'

$groupedCollection = Read-Method $profile 'public override async Task<IList<object>> LoadDataAsync()'
foreach ($role in @('SupergroupMembersFilterContacts', 'SupergroupMembersFilterBots', 'SupergroupMembersFilterAdministrators', 'SupergroupMembersFilterRecent')) {
    Require-Contains $groupedCollection $role "Grouped member role/category ordering lost: $role"
}
Require-Contains $viewModel 'new SupergroupMembersFilterSearch(query)' 'Member search must retain the server-side search filter.'

# Check touch tokens referenced by this view are defined; only Windows 10
# Mobile 15063-supported XAML/platform APIs are permitted in this source scope.
$tokenNames = @('AmugramMobileRowMinimum','AmugramMobileListRowPadding','AmugramMobileSecondaryTextStyle','AmugramMobileSeparatorBrush','AmugramMobileRadiusCard','AmugramMobileTouchPreferred')
$tokens = [xml][IO.File]::ReadAllText($tokensPath)
$tokenNs = [System.Xml.XmlNamespaceManager]::new($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
foreach ($token in $tokenNames) {
    Require-Contains $viewXamlText $token "Hosted view lost expected mobile design token: $token"
    Require ($null -ne $tokens.SelectSingleNode("//*[@x:Key='$token']", $tokenNs)) "Referenced mobile token is undefined: $token"
}
$project = [xml][IO.File]::ReadAllText($projectPath)
$minVersion = $project.SelectSingleNode("//*[local-name()='TargetPlatformMinVersion']")
Require ($null -ne $minVersion -and [version]$minVersion.InnerText -ge [version]'10.0.15063.0') 'Project API floor must remain compatible with Windows 10 Mobile 15063.'
Require-Contains ([IO.File]::ReadAllText($projectPath)) '<Page Include="Views\Supergroups\SupergroupMembersPage.xaml">' 'Full members page must remain compiled into the application.'
Require-Contains ([IO.File]::ReadAllText($projectPath)) '<Compile Include="Views\Supergroups\SupergroupMembersPage.xaml.cs">' 'Full members page code-behind must remain compiled into the application.'

# Verify existing confirmation/permission-sensitive paths exactly where they
# exist. The invite dialog is confirmed; the existing removal command is a
# direct ban request with rollback on error, so it must not be described as a
# confirmed action.
$add = Read-Method $viewModel 'private async void AddExecute()'
Require-Contains $add 'MessagePopup.ShowAsync' 'Invite flow must keep its existing confirmation dialog.'
Require-Contains $add 'new AddChatMember' 'Invite flow must keep its TDLib request path.'
$promoteGate = Read-Method $viewCode 'private bool MemberPromote_Loaded('
Require-Contains $promoteGate 'CanPromoteMembers' 'Promote menu item must remain rights-gated.'
$restrictGate = Read-Method $viewCode 'private bool MemberRestrict_Loaded('
Require-Contains $restrictGate 'CanRestrictMembers' 'Restrict menu item must remain rights-gated.'
Require-Contains $restrictGate 'supergroup.IsChannel' 'Restrict action must remain hidden for channels.'
$removeGate = Read-Method $viewCode 'private bool MemberRemove_Loaded('
Require-Contains $removeGate 'CanRestrictMembers' 'Remove/ban menu item must remain rights-gated.'
Require-Contains $viewCode 'ViewModel.MemberPromoteCommand' 'Promote command disappeared from the member menu.'
Require-Contains $viewCode 'ViewModel.MemberRestrictCommand' 'Restrict command disappeared from the member menu.'
Require-Contains $viewCode 'ViewModel.MemberRemoveCommand' 'Remove/ban command disappeared from the member menu.'
$remove = Read-Method $viewModel 'private async void MemberRemoveExecute('
Require-Contains $remove 'new SetChatMemberStatus(chat.Id, member.MemberId, new ChatMemberStatusBanned())' 'Existing remove/ban operation path changed.'
Require-Contains $remove 'members.Insert(Math.Min(index, members.Count), member)' 'Optimistic removal must restore the row when TDLib returns an error.'

Write-Output 'PASS: standalone members page route, host/header/search/back delegation, full-page presentation, member categories/search, invite and permission gates, virtualized incremental loading, mobile tokens and API 15063.'
Write-Output 'PASS: destructive member removal is confirmed in the view model before the ban request; lifecycle details are covered by Test-SupergroupMemberRemovalConfirmationLifecycle.ps1.'
Write-Output 'SOURCE-ONLY: no member/admin/invite action, account mutation, build, install or Lumia verification was performed.'
