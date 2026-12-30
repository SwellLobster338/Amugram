$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowPhotoPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowPhotoPage.xaml.cs'
$publicPhotoPath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowPhotoPage.Desktop.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyShowPhotoViewModel.cs'
$baseViewModelPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'
$securityPath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$phonePagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowPhonePage.xaml'
$statusPagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowStatusPage.xaml'
$localeServicePath = Join-Path $appRoot 'Services/LocaleService.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$script:checks = 0

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.XmlResolver = $null
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

function Get-MethodSource([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "FAIL: missing method $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "FAIL: missing method body $signature" }
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "FAIL: unterminated method body $signature"
}

$page = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($codePath)
$publicPhoto = [IO.File]::ReadAllText($publicPhotoPath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$baseViewModel = [IO.File]::ReadAllText($baseViewModelPath)
$security = [IO.File]::ReadAllText($securityPath)
$phonePage = [IO.File]::ReadAllText($phonePagePath)
$statusPage = [IO.File]::ReadAllText($statusPagePath)
$localeService = [IO.File]::ReadAllText($localeServicePath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$xaml = Read-Xml $pagePath
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.Privacy.SettingsPrivacyShowPhotoPage') 'Profile-photo privacy page class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'

$xNs = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$names = @($xaml.SelectNodes('//@x:Name', $xNs) | ForEach-Object { $_.Value })
$duplicates = @($names | Group-Object | Where-Object { $_.Count -gt 1 })
Assert-That ($duplicates.Count -eq 0) ('Duplicate x:Name values: ' + (($duplicates | ForEach-Object Name) -join ', '))

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($page, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile design token: $key"
}

$resourceRefs = @([regex]::Matches($page, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('en', 'ru')) {
    foreach ($resource in $resourceRefs) {
        $file = if ($resource.StartsWith('Desktop.', [StringComparison]::Ordinal)) { 'Additional.resw' } else { 'Resources.resw' }
        $resourceName = $resource.Replace('.', '')
        $resourceDoc = Read-Xml (Join-Path $appRoot "Strings/$culture/$file")
        $resourceNode = $resourceDoc.SelectSingleNode("/root/data[@name='$resourceName']")
        if ($null -ne $resourceNode) {
            Assert-That (-not [string]::IsNullOrWhiteSpace($resourceNode.SelectSingleNode('value').InnerText)) "Empty $culture $file resource '$resourceName'."
        }
        elseif ($resource.StartsWith('Desktop.', [StringComparison]::Ordinal) -and $culture -eq 'ru') {
            $englishDoc = Read-Xml (Join-Path $appRoot "Strings/en/$file")
            $englishNode = $englishDoc.SelectSingleNode("/root/data[@name='$resourceName']/value")
            Assert-That ($null -ne $englishNode -and -not [string]::IsNullOrWhiteSpace($englishNode.InnerText) -and $localeService.Contains('plural, "en"')) "Missing ru/English fallback for $file resource '$resourceName'."
        }
        else {
            Assert-That $false "Missing $culture $file resource '$resourceName'."
        }
    }
}

Assert-That ($page.Contains('ButtonPageHeader Text="{CustomResource PrivacyProfilePhoto}"') -and $page.Contains('Command="{x:Bind ViewModel.SendCommand}"')) 'The page title or save command left the mobile header.'
Assert-That ([regex]::Matches($page, 'Value="\{x:Bind ViewModel\.SelectedItem, Mode=TwoWay\}"').Count -eq 3) 'Everybody, Contacts and Nobody must remain two-way bound to the selected privacy rule.'
foreach ($type in @('AllowAll', 'AllowContacts', 'DisallowAll')) {
    Assert-That ([regex]::Matches($page, ('Type="' + $type + '"')).Count -eq 1) "Missing profile-photo visibility rule '$type'."
}
Assert-That ([regex]::Matches($page, 'GroupName="ProfilePhotoPrivacy"').Count -eq 3) 'Primary rule radio buttons must form one explicit selection group.'
Assert-That ($page.Contains('ViewModel.AlwaysCommand') -and $page.Contains('ViewModel.NeverCommand') -and $page.Contains('ViewModel.AllowedBadge') -and $page.Contains('ViewModel.RestrictedBadge')) 'Allow/deny exception actions or count badges are missing.'
Assert-That ($page.Contains('Visibility="{x:Bind ConvertAlways(ViewModel.SelectedItem), Mode=OneWay}"') -and $page.Contains('Visibility="{x:Bind ConvertNever(ViewModel.SelectedItem), Mode=OneWay}"')) 'Exception button visibility must remain gated by the selected primary privacy rule.'
Assert-That ($page.Contains('Header="{CustomResource AddExceptions}"') -and $page.Contains('PrivacyProfilePhotoInfo2')) 'The exceptions explanation was removed.'
Assert-That ($page.Contains('Visibility="{x:Bind ConvertAlways(ViewModel.SelectedItem), Mode=OneWay}"') -and $page.Contains('Footer="{CustomResource Desktop.PhotoForRestDescription}"')) 'Public-photo controls must remain limited to profiles with a restricted audience and retain their explanation.'

Assert-That ($page.Contains('AutomationProperties.Name="{CustomResource PrivacyProfilePhotoTitle}"') -and $page.Contains('AutomationProperties.Name="{CustomResource AddExceptions}"')) 'Privacy groups need accessible names.'
foreach ($label in @('LastSeenEverybody', 'LastSeenContacts', 'LastSeenNobody', 'AlwaysAllow', 'NeverAllow', 'Desktop.RemovePublicPhoto')) {
    Assert-That ($page.Contains(('AutomationProperties.Name="{CustomResource ' + $label + '}"'))) "Missing accessible name for '$label'."
}
Assert-That ($page.Contains('AutomationProperties.HelpText="{x:Bind ViewModel.AllowedBadge, Mode=OneWay}"') -and $page.Contains('AutomationProperties.HelpText="{x:Bind ViewModel.RestrictedBadge, Mode=OneWay}"')) 'Exception count badges need screen-reader descriptions.'
Assert-That ($page.Contains('AmugramMobileCanvasBrush') -and $page.Contains('AmugramMobileSurfaceCardStyle') -and $page.Contains('AmugramMobileRowMinimum') -and $page.Contains('AmugramMobileTypeBody')) 'The page lost its themed mobile cards, readable text or touch-sized choices.'
Assert-That ($page.Contains('VerticalScrollMode="Auto"') -and $page.Contains('HorizontalScrollBarVisibility="Disabled"') -and $page.Contains('HorizontalScrollMode="Disabled"')) 'The page must scroll vertically and fit a narrow portrait display.'

foreach ($name in @('RemovePhotoPhoto', 'UpdatePhoto', 'RemovePhoto')) {
    Assert-That ($page.Contains(('x:Name="' + $name + '"'))) "Public-photo service target '$name' was removed."
}
Assert-That ($page.Contains('Click="SetPublicPhoto_Click"') -and $page.Contains('Click="RemovePublicPhoto_Click"')) 'Public photo set/remove handlers were removed.'
Assert-That ($page.Contains('{CustomResource Desktop.SetPhotoForRest}') -and $page.Contains('{CustomResource Desktop.RemovePublicPhoto}')) 'Public-photo action labels were removed.'
Assert-That ($page.Contains('AutomationProperties.Name="{Binding Content, ElementName=UpdatePhoto}"') -and $page.Contains('Width="56"') -and $page.Contains('Grid.Row="1"')) 'The public-photo preview and full-width action no longer adapt to a narrow phone.'

Assert-That ($code.Contains('Resolve<SettingsPrivacyShowPhotoViewModel>()') -and $code.Contains('InitializePublicPhoto()')) 'The page must retain its shared ViewModel and public photo service lifecycle.'
Assert-That ($viewModel.Contains('new UserPrivacySettingShowProfilePhoto()')) 'The page no longer edits the ShowProfilePhoto privacy setting.'
Assert-That ($publicPhoto.Contains('new GetUserFullInfo(ViewModel.ProtoService.Options.MyId)') -and $publicPhoto.Contains('DesktopProfilePhotoService.SetAsync(ViewModel.ProtoService, media, true)')) 'Public photo refresh/set service wiring changed.'
$removePublicPhoto = Get-MethodSource $publicPhoto 'private async void RemovePublicPhoto_Click('
Assert-That ($removePublicPhoto.IndexOf('MessagePopup.ShowAsync(', [StringComparison]::Ordinal) -ge 0 -and $removePublicPhoto.IndexOf('new DeleteProfilePhoto(photo.Id)', [StringComparison]::Ordinal) -gt $removePublicPhoto.IndexOf('MessagePopup.ShowAsync(', [StringComparison]::Ordinal)) 'Public photo deletion must remain behind the existing confirmation.'

Assert-That ($security.Contains('Frame.Navigate(typeof(SettingsPrivacyShowPhotoPage))')) 'Privacy & Security no longer routes to the profile-photo privacy page.'
Assert-That ($phonePage.Contains('DesktopPrivacyRadioButton') -and $phonePage.Contains('AmugramMobileSurfaceCardStyle')) 'The phone privacy mobile page style reference changed unexpectedly.'
Assert-That ($statusPage.Contains('DesktopPrivacyRadioButton') -and $statusPage.Contains('AmugramMobileSurfaceCardStyle')) 'The status privacy mobile page style reference changed unexpectedly.'
Assert-That ($page.Contains('AmugramMobileSecondaryTextStyle') -and $phonePage.Contains('AmugramMobileSecondaryTextStyle') -and $statusPage.Contains('AmugramMobileSecondaryTextStyle')) 'Privacy help text should share the readable secondary style used by sibling pages.'

Assert-That ($baseViewModel.Contains('SharePopup.GetForCurrentView()') -and $baseViewModel.Contains('dialog.PickAsync(chats, SearchChatsType.PrivateAndGroups)')) 'Exception editors no longer use the existing private/group chat picker.'
Assert-That ($baseViewModel.Contains('SetUserPrivacySettingRules(_inputKey,') -and $baseViewModel.Contains('MergeUneditedRules(_rules.Rules, rules)')) 'Saving must preserve unedited rule types and their precedence.'
Assert-That ($baseViewModel.Contains('new UserPrivacySettingRuleAllowUsers') -and $baseViewModel.Contains('new UserPrivacySettingRuleRestrictUsers') -and $baseViewModel.Contains('new UserPrivacySettingRuleAllowChatMembers') -and $baseViewModel.Contains('new UserPrivacySettingRuleRestrictChatMembers')) 'User and chat-member allow/restrict exception rule types changed.'

$alwaysVisibility = Get-MethodSource $code 'private Visibility ConvertAlways('
$neverVisibility = Get-MethodSource $code 'private Visibility ConvertNever('
$visibilityFixture = @"
using Windows.UI.Xaml;
using Amugram.ViewModels.Settings;
namespace Windows.UI.Xaml { public enum Visibility { Visible, Collapsed } }
namespace Amugram.ViewModels.Settings { public enum PrivacyValue { AllowAll, AllowContacts, DisallowAll } }
public sealed class PhotoPrivacyVisibilityProbe
{
$alwaysVisibility
$neverVisibility
    public static bool[] CheckAll()
    {
        var probe = new PhotoPrivacyVisibilityProbe();
        return new[]
        {
            probe.ConvertAlways(PrivacyValue.AllowAll) == Visibility.Collapsed,
            probe.ConvertAlways(PrivacyValue.AllowContacts) == Visibility.Visible,
            probe.ConvertAlways(PrivacyValue.DisallowAll) == Visibility.Visible,
            probe.ConvertNever(PrivacyValue.AllowAll) == Visibility.Visible,
            probe.ConvertNever(PrivacyValue.AllowContacts) == Visibility.Visible,
            probe.ConvertNever(PrivacyValue.DisallowAll) == Visibility.Collapsed
        };
    }
}
"@
Add-Type -TypeDefinition $visibilityFixture -Language CSharp -ErrorAction Stop
$visibilityCases = @([PhotoPrivacyVisibilityProbe]::CheckAll())
Assert-That ($visibilityCases.Count -eq 6 -and @($visibilityCases | Where-Object { -not $_ }).Count -eq 0) 'Exception/public-photo visibility gates do not match all six primary-rule cases.'

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected the Windows 10 Mobile 15063 minimum, found '$platformMin'."
Assert-That (-not $page.Contains('NavigationView') -and -not $page.Contains('TextLineBounds=')) 'A UI API outside the Windows 10 Mobile 15063 baseline was introduced.'

'PASS: profile-photo privacy XAML, rules/gates, public photo confirmation, accessibility, localization, route and API 15063 preflight ({0} assertions). Source/XML plus isolated converter mock; no account state was read or changed.' -f $script:checks
