$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$appRoot = Join-Path $repoRoot 'Amugram\Amugram'
$pagePath = Join-Path $appRoot 'Views\SignIn\SignInPage.xaml'
$pageCodePath = Join-Path $appRoot 'Views\SignIn\SignInPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels\SignIn\SignInViewModel.cs'
$rootNavigationPath = Join-Path $appRoot 'Common\TLRootNavigationService.cs'
$windowContextPath = Join-Path $appRoot 'Common\WindowContext.cs'

function Assert-Condition([bool]$Condition, [string]$Message) {
    if (-not $Condition) {
        throw "FAIL: $Message"
    }
    Write-Output "PASS: $Message"
}

$pageText = [System.IO.File]::ReadAllText($pagePath)
$pageCode = [System.IO.File]::ReadAllText($pageCodePath)
$viewModel = [System.IO.File]::ReadAllText($viewModelPath)
$rootNavigation = [System.IO.File]::ReadAllText($rootNavigationPath)
$windowContext = [System.IO.File]::ReadAllText($windowContextPath)

try {
    [xml]$pageXml = $pageText
} catch {
    throw "FAIL: SignInPage XAML is not well-formed XML: $($_.Exception.Message)"
}
$ns = New-Object System.Xml.XmlNamespaceManager($pageXml.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('controls', 'using:Amugram.Controls')

Assert-Condition ($pageXml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.SignIn.SignInPage') 'Test targets the live sign-in page'

$phoneError = $pageXml.SelectSingleNode('//*[@x:Name="PhoneErrorText"]', $ns)
$phoneLoading = $pageXml.SelectSingleNode('//*[@x:Name="PhoneLoadingText"]', $ns)
Assert-Condition ($null -ne $phoneError -and $phoneError.GetAttribute('Text') -match 'InvalidPhoneNumber') 'Inline validation message remains localized and present'
Assert-Condition ($phoneError.GetAttribute('AutomationProperties.LiveSetting') -eq 'Assertive') 'Phone validation error is announced assertively to screen readers'
Assert-Condition ($null -ne $phoneLoading -and $phoneLoading.GetAttribute('Text') -match 'Connecting') 'Loading feedback remains localized and present'
Assert-Condition ($phoneLoading.GetAttribute('AutomationProperties.LiveSetting') -eq 'Polite') 'Connection progress is announced without interrupting the user'
Assert-Condition ($phoneError.GetAttribute('Visibility') -eq 'Collapsed' -and $phoneLoading.GetAttribute('Visibility') -eq 'Collapsed') 'Both live regions start hidden until their state occurs'
Assert-Condition ($pageXml.SelectSingleNode('//*[@x:Name="PrimaryInput"]', $ns).GetAttribute('AutomationProperties.Name') -match 'Phone') 'Phone input retains its accessible label'

Assert-Condition ($pageCode -match 'ViewModel\.PropertyChanged \+= OnPropertyChanged' -and $pageCode -match 'ViewModel\.PropertyChanged -= OnPropertyChanged') 'Page subscribes and unsubscribes its presentation-state handler with navigation lifecycle'
Assert-Condition ($pageCode -match 'case "PHONE_NUMBER_INVALID"[\s\S]*?PhoneLoadingText\.Visibility = Visibility\.Collapsed[\s\S]*?PhoneErrorText\.Visibility = Visibility\.Visible') 'Empty-number validation reaches the inline assertive error region'
Assert-Condition ($pageCode -match 'case "PHONE_NUMBER_INVALID"[\s\S]*?AnnounceLiveRegion\(PhoneErrorText\)') 'Invalid-number presentation explicitly raises the UI Automation live-region event'
Assert-Condition ($pageCode -match 'case "IsLoading"[\s\S]*?PhoneLoadingText\.Visibility = ViewModel\.IsLoading \? Visibility\.Visible : Visibility\.Collapsed[\s\S]*?if \(ViewModel\.IsLoading\)[\s\S]*?PhoneErrorText\.Visibility = Visibility\.Collapsed[\s\S]*?AnnounceLiveRegion\(PhoneLoadingText\)') 'Request loading state updates progress, clears stale errors, and announces progress'
Assert-Condition ($pageCode -match 'PhoneNumber_TextChanged[\s\S]*?PhoneErrorText\.Visibility = Visibility\.Collapsed') 'Editing the number dismisses its previous validation error'
Assert-Condition ($viewModel -match 'RaisePropertyChanged\("PHONE_NUMBER_INVALID"\)') 'ViewModel still signals local empty-number validation through its existing contract'

$methodSignatures = @(
    'private void OnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)',
    'private void PhoneNumber_TextChanged(object sender, TextChangedEventArgs e)',
    'private void AnnounceLiveRegion(TextBlock textBlock)'
)
function Get-MethodSource([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "FAIL: Production method not found: $Signature" }
    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "FAIL: Production method body missing: $Signature" }
    $depth = 0
    for ($index = $open; $index -lt $Source.Length; $index++) {
        if ($Source[$index] -eq '{') { $depth++ }
        elseif ($Source[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($start, $index - $start + 1) }
        }
    }
    throw "FAIL: Production method body is unterminated: $Signature"
}

$handlerSource = ($methodSignatures | ForEach-Object { Get-MethodSource $pageCode $_ }) -join "`r`n"
$mockHarness = @"
using System;
using System.ComponentModel;
using Amugram.Common;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
namespace Windows.UI.Xaml { public enum Visibility { Visible, Collapsed } }
namespace Windows.UI.Xaml.Automation { public enum AutomationEvents { LiveRegionChanged } }
namespace Windows.UI.Xaml.Controls { public class TextBlock { public Visibility Visibility; } public sealed class TextChangedEventArgs : EventArgs { } }
namespace Windows.UI.Xaml.Automation.Peers
{
    public class AutomationPeer { public static int LiveRegionChangeCount; public void RaiseAutomationEvent(AutomationEvents eventId) { if (eventId == AutomationEvents.LiveRegionChanged) LiveRegionChangeCount++; } }
    public sealed class FrameworkElementAutomationPeer : AutomationPeer { public static FrameworkElementAutomationPeer FromElement(TextBlock element) { return new FrameworkElementAutomationPeer(); } }
}
namespace Amugram.Common { public static class VisualUtilities { public static int ShakeCount; public static void ShakeView(object target) { ShakeCount++; } } }
namespace Amugram.ViewModels.SignIn { public sealed class ViewModelStub { public bool IsLoading; } }
namespace Amugram.Views.SignIn
{
    public sealed class ControlStub { }
    public sealed class SignInPageProbe
    {
        public readonly Amugram.ViewModels.SignIn.ViewModelStub ViewModel = new Amugram.ViewModels.SignIn.ViewModelStub();
        public readonly ControlStub PrimaryInput = new ControlStub();
        public readonly TextBlock PhoneLoadingText = new TextBlock();
        public readonly TextBlock PhoneErrorText = new TextBlock();
        public void Apply(string property) { OnPropertyChanged(this, new PropertyChangedEventArgs(property)); }
        public void Edit() { PhoneNumber_TextChanged(this, new TextChangedEventArgs()); }
        $handlerSource
    }
}
"@
Add-Type -TypeDefinition $mockHarness -CompilerOptions '/langversion:7.3' -ErrorAction Stop
$mock = New-Object Amugram.Views.SignIn.SignInPageProbe
$mock.Apply('PHONE_NUMBER_INVALID')
Assert-Condition ($mock.PhoneErrorText.Visibility.ToString() -eq 'Visible' -and $mock.PhoneLoadingText.Visibility.ToString() -eq 'Collapsed') 'Mocked production handler exposes the assertive live region for an empty-number error'
$mock.ViewModel.IsLoading = $true
$mock.Apply('IsLoading')
Assert-Condition ($mock.PhoneLoadingText.Visibility.ToString() -eq 'Visible' -and $mock.PhoneErrorText.Visibility.ToString() -eq 'Collapsed') 'Mocked production handler announces request progress and clears stale error feedback'
$mock.ViewModel.IsLoading = $false
$mock.Apply('IsLoading')
Assert-Condition ($mock.PhoneLoadingText.Visibility.ToString() -eq 'Collapsed') 'Mocked production handler hides progress when loading ends'
$mock.Apply('PHONE_NUMBER_INVALID')
$mock.Edit()
Assert-Condition ($mock.PhoneErrorText.Visibility.ToString() -eq 'Collapsed') 'Mocked production text-change handler clears the old validation announcement'
Assert-Condition ([Amugram.Common.VisualUtilities]::ShakeCount -eq 2) 'Mocked invalid-number event shakes the input each time validation fails'
Assert-Condition ([Windows.UI.Xaml.Automation.Peers.AutomationPeer]::LiveRegionChangeCount -eq 3) 'Mocked production handlers raise UI Automation events for both errors and loading'

$start = $pageXml.SelectSingleNode('//p:Button[@x:Name="NextButton"]', $ns)
Assert-Condition ($null -ne $start -and $start.GetAttribute('Command') -match 'ViewModel\.SendCommand') 'Primary sign-in action remains bound to the existing command'
Assert-Condition ($pageXml.SelectSingleNode('//controls:BackButton', $ns) -ne $null) 'System back control remains on the active authentication page'
Assert-Condition ($pageCode -match 'VirtualKey\.Enter[\s\S]*?ViewModel\.SendCommand\.Execute\(null\)[\s\S]*?e\.Handled = true') 'Enter key continues to submit through the same sign-in command'
Assert-Condition ($rootNavigation -match 'AuthorizationStateWaitPhoneNumber[\s\S]*?Navigate\(typeof\(SignInPage\)\)') 'Current unauthenticated startup routes to SignInPage'
Assert-Condition ($windowContext -match 'AuthorizationStateWaitPhoneNumber[\s\S]*?Navigate\(typeof\(SignInPage\)\)') 'Activation and resumed launch route to the same sign-in page'

foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path $appRoot ("Strings\{0}\Resources.resw" -f $culture)
    [xml]$resources = [System.IO.File]::ReadAllText($resourcePath)
    foreach ($key in @('InvalidPhoneNumber', 'Connecting', 'Phone', 'Next')) {
        $resource = $resources.SelectSingleNode("/root/data[@name='$key']/value")
        Assert-Condition ($null -ne $resource -and -not [string]::IsNullOrWhiteSpace($resource.InnerText)) "$culture resource exists: $key"
    }
}

Write-Output 'PASS: SignInPage validation announcement lifecycle and source-wired mock state regression complete. No auth call, account action, build, or install was performed.'
