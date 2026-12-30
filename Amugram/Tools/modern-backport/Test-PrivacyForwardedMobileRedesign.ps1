$ErrorActionPreference = 'Stop'

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.XmlResolver = $null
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

$cursor = (Get-Item -LiteralPath $PSScriptRoot).FullName
$appRoot = $null
for ($depth = 0; $depth -lt 8 -and $null -eq $appRoot; $depth++) {
    if (Test-Path -LiteralPath (Join-Path $cursor 'Amugram.csproj')) {
        $appRoot = $cursor
    }
    elseif (Test-Path -LiteralPath (Join-Path $cursor 'Amugram/Amugram.csproj')) {
        $appRoot = Join-Path $cursor 'Amugram'
    }
    else {
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
}
if ($null -eq $appRoot) { throw 'FAIL: could not locate Amugram.csproj from the test script.' }

$pagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowForwardedPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowForwardedPage.xaml.cs'
$privacyRootXamlPath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml'
$privacyRootCodePath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyShowForwardedViewModel.cs'
$baseViewModelPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
foreach ($path in @($pagePath, $codePath, $privacyRootXamlPath, $privacyRootCodePath, $viewModelPath, $baseViewModelPath, $projectPath, $appXamlPath, $tokensPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "FAIL: missing forwarded privacy source '$path'." }
}

$script:checks = 0
$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$privacyRootXaml = [IO.File]::ReadAllText((Resolve-Path $privacyRootXamlPath))
$privacyRootCode = [IO.File]::ReadAllText((Resolve-Path $privacyRootCodePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$baseViewModel = [IO.File]::ReadAllText((Resolve-Path $baseViewModelPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$page = Read-Xml $pagePath
$projectXml = Read-Xml $projectPath
$tokens = Read-Xml $tokensPath

Assert-That ($page.DocumentElement.LocalName -eq 'HostedPage' -and
    $page.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.Privacy.SettingsPrivacyShowForwardedPage') 'HostedPage root or XAML class identity changed.'
Assert-That ($pageText -notmatch 'Microsoft\.UI\.Xaml|muxc:|TextLineBounds=') 'The page must remain compatible with native UWP on Windows 10 Mobile 15063.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'App.xaml no longer merges the shared mobile design tokens.'

$ns = New-Object System.Xml.XmlNamespaceManager($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$scroll = $page.SelectSingleNode("//*[@x:Name='ScrollingHost']", $ns)
Assert-That ($null -ne $scroll -and
    $scroll.GetAttribute('HorizontalScrollMode') -eq 'Disabled' -and
    $scroll.GetAttribute('VerticalScrollMode') -eq 'Auto' -and
    $scroll.GetAttribute('AutomationProperties.Name') -eq '{CustomResource PrivacyForwards}' -and
    $scroll.GetAttribute('AutomationProperties.LandmarkType') -eq 'Main') 'The phone layout must scroll vertically and expose a named main landmark.'
Assert-That ($pageText.Contains('Background="{StaticResource AmugramMobileCanvasBrush}"') -and
    $pageText.Contains('AmugramMobileSurfaceCardStyle') -and
    $pageText.Contains('AmugramMobileRadiusCard') -and
    $pageText.Contains('AmugramMobileRowMinimum')) 'The canvas, surfaced cards and touch-sized privacy choices must use the existing mobile tokens.'
Assert-That ($pageText.Contains('TextWrapping="Wrap"') -and $pageText.Contains('TextTrimming="None"')) 'Long privacy descriptions must wrap on a narrow phone.'

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($pageText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($token in $tokenRefs) { Assert-That ($tokenKeys -contains $token) "Unresolved shared mobile token '$token'." }

$header = $page.SelectSingleNode("//*[local-name()='ButtonPageHeader']")
Assert-That ($null -ne $header -and
    $header.GetAttribute('Text') -eq '{CustomResource PrivacyForwards}' -and
    $header.GetAttribute('Command') -eq '{x:Bind ViewModel.SendCommand}' -and
    $header.GetAttribute('CommandToolTip') -eq '{CustomResource Save}' -and
    $pageText.Contains('Glyph="&#xE10B;"')) 'Save header command, order and accessible Save label must remain connected.'
Assert-That ($code.Contains('class SettingsPrivacyShowForwardedPage : HostedPage') -and
    $code.Contains('Resolve<SettingsPrivacyShowForwardedViewModel>()') -and
    $code.Contains('MessagePreview.Mockup') -and
    $code.Contains('BackgroundPresenter.Update')) 'The forwarded-message preview and existing view-model activation were removed.'

$radios = @($page.SelectNodes("//*[local-name()='DesktopPrivacyRadioButton']"))
Assert-That ($radios.Count -eq 3) 'All three primary privacy choices must remain.'
$expectedTypes = @('AllowAll', 'AllowContacts', 'DisallowAll')
foreach ($radio in $radios) {
    Assert-That ($radio.GetAttribute('Value') -eq '{x:Bind ViewModel.SelectedItem, Mode=TwoWay}' -and
        $radio.GetAttribute('GroupName') -eq 'ForwardedLinkPrivacy' -and
        -not [string]::IsNullOrWhiteSpace($radio.GetAttribute('AutomationProperties.Name'))) 'Each privacy choice must remain mutually exclusive, two-way bound and accessible.'
}
foreach ($type in $expectedTypes) { Assert-That ($pageText.Contains("Type=`"$type`"")) "Missing primary privacy rule '$type'." }
Assert-That ($pageText.Contains('MobilePrivacyForwardedRadioStyle') -and
    $pageText.Contains('MinHeight" Value="{StaticResource AmugramMobileRowMinimum}"')) 'Radio choices lost their 56px mobile touch layout.'

$exceptionButtons = @($page.SelectNodes("//*[local-name()='DesktopSettingsButton']"))
Assert-That ($exceptionButtons.Count -eq 2) 'Always-allow and never-allow exception actions must both remain.'
Assert-That ($pageText.Contains('Command="{x:Bind ViewModel.AlwaysCommand}"') -and
    $pageText.Contains('Command="{x:Bind ViewModel.NeverCommand}"') -and
    $pageText.Contains('ViewModel.AllowedBadge, Mode=OneWay') -and
    $pageText.Contains('ViewModel.RestrictedBadge, Mode=OneWay') -and
    $pageText.Contains('ConvertAlways(ViewModel.SelectedItem)') -and
    $pageText.Contains('ConvertNever(ViewModel.SelectedItem)')) 'Exception commands, count badges or selected-mode visibility changed.'
foreach ($button in $exceptionButtons) {
    Assert-That (-not [string]::IsNullOrWhiteSpace($button.GetAttribute('AutomationProperties.Name')) -and
        -not [string]::IsNullOrWhiteSpace($button.GetAttribute('AutomationProperties.HelpText'))) 'Exception rows must announce their action and current count.'
}

Assert-That ($privacyRootXaml.Contains('Click="Forwards_Click"') -and
    $privacyRootCode.Contains('Frame.Navigate(typeof(SettingsPrivacyShowForwardedPage));')) 'Privacy & Security no longer routes to the mobile forwarded-link page.'
Assert-That ($viewModel.Contains('UserPrivacySettingShowLinkInForwardedMessages')) 'The forwarded page must keep the original forwarded-link privacy setting type.'
Assert-That ($baseViewModel.Contains('SearchChatsType.PrivateAndGroups') -and
    $baseViewModel.Contains('UserPrivacySettingRuleAllowUsers') -and
    $baseViewModel.Contains('UserPrivacySettingRuleAllowChatMembers') -and
    $baseViewModel.Contains('UserPrivacySettingRuleRestrictUsers') -and
    $baseViewModel.Contains('UserPrivacySettingRuleRestrictChatMembers')) 'User and group exception selection/rules changed.'
Assert-That ($viewModel.Contains('SettingsPrivacyViewModelBase') -and
    $baseViewModel.Contains('SetUserPrivacySettingRules(_inputKey') -and
    $baseViewModel.Contains('MergeUneditedRules(_rules.Rules, rules)')) 'The page no longer saves through the existing privacy command and rule merger.'

$mergeMethod = Get-MethodSource $baseViewModel 'internal static List<UserPrivacySettingRule> MergeUneditedRules('
$primaryMethod = Get-MethodSource $baseViewModel 'private static bool IsPrimaryRule('
$probeName = 'ForwardedPrivacyOrderProbe' + [Guid]::NewGuid().ToString('N')
$probeSource = @"
using System;
using System.Collections.Generic;
using Telegram.Td.Api;
namespace Telegram.Td.Api {
    public class UserPrivacySettingRule { }
    public sealed class UserPrivacySettingRuleAllowAll : UserPrivacySettingRule { }
    public sealed class UserPrivacySettingRuleAllowContacts : UserPrivacySettingRule { }
    public sealed class UserPrivacySettingRuleRestrictAll : UserPrivacySettingRule { }
    public sealed class UserPrivacySettingRuleAllowUsers : UserPrivacySettingRule { }
    public sealed class UserPrivacySettingRuleRestrictUsers : UserPrivacySettingRule { }
    public sealed class UserPrivacySettingRuleAllowChatMembers : UserPrivacySettingRule { }
    public sealed class UserPrivacySettingRuleRestrictChatMembers : UserPrivacySettingRule { }
    public sealed class UneditedPrivacyRule : UserPrivacySettingRule { }
}
public static class $probeName {
$primaryMethod
$mergeMethod
    public static bool VerifyOrder() {
        var untouched = new UneditedPrivacyRule();
        var newAllowedUsers = new UserPrivacySettingRuleAllowUsers();
        var currentContacts = new UserPrivacySettingRuleAllowContacts();
        var newRestrictedGroups = new UserPrivacySettingRuleRestrictChatMembers();
        var result = MergeUneditedRules(
            new List<UserPrivacySettingRule> { untouched, new UserPrivacySettingRuleAllowUsers(), currentContacts },
            new List<UserPrivacySettingRule> { newAllowedUsers, currentContacts, newRestrictedGroups });
        return result.Count == 4
            && Object.ReferenceEquals(result[0], untouched)
            && Object.ReferenceEquals(result[1], newAllowedUsers)
            && Object.ReferenceEquals(result[2], newRestrictedGroups)
            && Object.ReferenceEquals(result[3], currentContacts);
    }
}
"@
Add-Type -TypeDefinition $probeSource -Language CSharp -ErrorAction Stop
$probeType = ([AppDomain]::CurrentDomain.GetAssemblies() | ForEach-Object { $_.GetType($probeName, $false) } | Where-Object { $null -ne $_ } | Select-Object -First 1)
Assert-That ($null -ne $probeType -and $probeType::VerifyOrder()) 'Existing privacy-rule order/untouched rule fixture failed.'

$projectXml = Read-Xml $projectPath
$projectMin = $projectXml.Project.PropertyGroup.TargetPlatformMinVersion | Select-Object -First 1
Assert-That ($projectMin -eq '10.0.15063.0') "Expected minimum Windows version 10.0.15063.0; found '$projectMin'."
$compileCount = ([regex]::Matches($project, '<Compile Include="Views\\Settings\\Privacy\\SettingsPrivacyShowForwardedPage\.xaml\.cs"')).Count
$pageCount = ([regex]::Matches($project, '<Page Include="Views\\Settings\\Privacy\\SettingsPrivacyShowForwardedPage\.xaml"')).Count
Assert-That ($compileCount -eq 1 -and $pageCount -eq 1) 'The page/code-behind project registration changed or is duplicated.'

foreach ($culture in @('en', 'ru')) {
    $additional = Read-Xml (Join-Path $appRoot "Strings/$culture/Additional.resw")
    $resources = Read-Xml (Join-Path $appRoot "Strings/$culture/Resources.resw")
    $additionalKeys = @($additional.SelectNodes('/root/data') | ForEach-Object { $_.GetAttribute('name') })
    $resourceKeys = @($resources.SelectNodes('/root/data') | ForEach-Object { $_.GetAttribute('name') })
    $customKeys = @([regex]::Matches($pageText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value.Replace('.', '') } | Sort-Object -Unique)
    foreach ($key in $customKeys) {
        Assert-That (($additionalKeys -contains $key) -or ($resourceKeys -contains $key)) "Missing $culture resource '$key'."
    }
}

Write-Output "PASS: $script:checks forwarded privacy XML, option/exception/save contracts, routing/resources, mobile accessibility/touch layout, API 15063 and isolated rule-order fixture. Source-only; no account privacy setting changed."
