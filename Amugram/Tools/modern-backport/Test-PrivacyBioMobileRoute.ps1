$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowBioPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowBioPage.xaml.cs'
$securityPath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$profilePath = Join-Path $appRoot 'Views/Desktop/DesktopSettingsProfilePage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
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

$script:checks = 0
$xamlText = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($codePath)
$securityCode = [IO.File]::ReadAllText($securityPath)
$profileCode = [IO.File]::ReadAllText($profilePath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$xaml = Read-Xml $pagePath
$projectXml = Read-Xml $projectPath
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.Privacy.SettingsPrivacyShowBioPage') 'New page XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'
Assert-That ($xamlText.Contains('ButtonPageHeader Text="{CustomResource PrivacyBio}"') -and $xamlText.Contains('Command="{x:Bind ViewModel.SendCommand}"')) 'The mobile page header/back-and-save command changed.'
Assert-That ([regex]::Matches($xamlText, 'Value="\{x:Bind ViewModel\.SelectedItem, Mode=TwoWay\}"').Count -eq 3) 'Allow-all/contact/nobody radio choices are not all bound to SelectedItem.'
foreach ($type in @('AllowAll', 'AllowContacts', 'DisallowAll')) {
    Assert-That ($xamlText.Contains("Type=`"$type`"")) "Missing primary privacy rule $type."
}
Assert-That ($xamlText.Contains('ViewModel.AlwaysCommand') -and $xamlText.Contains('ViewModel.NeverCommand')) 'The existing allow/deny exception commands are not bound.'
Assert-That ($xamlText.Contains('ViewModel.AllowedBadge') -and $xamlText.Contains('ViewModel.RestrictedBadge')) 'The existing exception count badges are not bound.'
Assert-That ($xamlText.Contains('ConvertAlways(ViewModel.SelectedItem)') -and $xamlText.Contains('ConvertNever(ViewModel.SelectedItem)')) 'Exception visibility no longer follows the selected primary rule.'
Assert-That ($xamlText.Contains('PrivacyBioTitle') -and $xamlText.Contains('PrivacyBioInfo') -and $xamlText.Contains('PrivacyBioInfo3')) 'The bio-specific descriptions were removed.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and $xamlText.Contains('AmugramMobileRowMinimum')) 'The phone-first theme/surface/touch design is missing.'
Assert-That ($xamlText.Contains('HorizontalScrollBarVisibility="Disabled"') -and $xamlText.Contains('HorizontalScrollMode="Disabled"')) 'The page can pan horizontally on a narrow phone.'

$tokenNs = [System.Xml.XmlNamespaceManager]::new($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile token: $key"
}

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected minimum platform 10.0.15063.0, found '$platformMin'."
$compileMatches = [regex]::Matches($project, '<Compile Include="Views\\Settings\\Privacy\\SettingsPrivacyShowBioPage\.xaml\.cs"')
$pageMatches = [regex]::Matches($project, '<Page Include="Views\\Settings\\Privacy\\SettingsPrivacyShowBioPage\.xaml"')
Assert-That ($pageMatches.Count -eq 1) "Expected one Page include, found $($pageMatches.Count)."
Assert-That ($compileMatches.Count -eq 1) "Expected one code-behind Compile include, found $($compileMatches.Count)."

$privacyRoot = Join-Path $appRoot 'Strings'
foreach ($culture in @('ru', 'en')) {
    $resources = Read-Xml (Join-Path $privacyRoot "$culture/Additional.resw")
    $names = @($resources.SelectNodes('/root/data') | ForEach-Object { $_.GetAttribute('name') })
    foreach ($name in @('PrivacyBio', 'PrivacyBioTitle', 'PrivacyBioInfo', 'PrivacyBioInfo3')) {
        Assert-That ($names -contains $name) "Missing $culture Additional.resw resource '$name'."
        $node = $resources.SelectSingleNode("/root/data[@name='$name']/value")
        Assert-That (-not [string]::IsNullOrWhiteSpace($node.InnerText)) "Empty $culture resource '$name'."
    }
}

Assert-That ($code.Contains('SettingsPrivacyViewModelBase ViewModel')) 'The page is not bound to the existing shared privacy view model.'
Assert-That ($code.Contains('Resolve<SettingsPrivacyAndSecurityViewModel>().ShowBioRules')) 'The page no longer reuses SettingsPrivacyAndSecurityViewModel.ShowBioRules.'
$alwaysVisibility = Get-MethodSource $code 'private Visibility ConvertAlways('
$neverVisibility = Get-MethodSource $code 'private Visibility ConvertNever('
Assert-That ($alwaysVisibility.Contains('PrivacyValue.AllowContacts') -and $alwaysVisibility.Contains('PrivacyValue.DisallowAll')) 'Always-share exceptions must be available for Contacts/Nobody defaults.'
Assert-That ($neverVisibility.Contains('PrivacyValue.AllowAll') -and $neverVisibility.Contains('PrivacyValue.AllowContacts')) 'Never-share exceptions must be available for Everybody/Contacts defaults.'
$visibilityFixture = @"
using Windows.UI.Xaml;
using Amugram.ViewModels.Settings.Privacy;
namespace Windows.UI.Xaml { public enum Visibility { Visible, Collapsed } }
namespace Amugram.ViewModels.Settings.Privacy { public enum PrivacyValue { AllowAll, AllowContacts, DisallowAll } }
public sealed class BioPrivacyVisibilityProbe
{
$alwaysVisibility
$neverVisibility
    public static bool[] CheckAll()
    {
        var probe = new BioPrivacyVisibilityProbe();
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
$visibilityCases = @([BioPrivacyVisibilityProbe]::CheckAll())
Assert-That ($visibilityCases.Count -eq 6 -and @($visibilityCases | Where-Object { -not $_ }).Count -eq 0) 'Privacy exception buttons do not match all six default-rule visibility cases.'
Assert-That ($securityCode.Contains('Frame.Navigate(typeof(SettingsPrivacyShowBioPage))')) 'Privacy & Security no longer routes Bio to its mobile page.'
Assert-That ($profileCode.Contains('Frame.Navigate(typeof(SettingsPrivacyShowBioPage))')) 'Profile settings no longer route Bio privacy to its mobile page.'
Assert-That (-not $securityCode.Contains('DesktopPrivacyShowBioPage') -and -not $profileCode.Contains('DesktopPrivacyShowBioPage')) 'A mobile caller still navigates to the desktop-only Bio page.'

Write-Output "PASS: $script:checks Bio mobile route, shared privacy rules, exception/save bindings, theme tokens, RU/EN strings and Windows 10 Mobile 15063 preflight. Source/XML/resource checks plus isolated converter logic; no app build or account setting was changed."
