$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewPath = Join-Path $app 'Views/Settings/SettingsProxiesPage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsProxiesPage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/Settings/SettingsProxiesViewModel.cs'
$popupPath = Join-Path $app 'Views/Popups/ProxyPopup.xaml.cs'
$tokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$appXamlPath = Join-Path $app 'App.xaml'

$viewText = [IO.File]::ReadAllText((Resolve-Path $viewPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$popupCode = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))

try { [xml]$view = $viewText }
catch { throw "SettingsProxiesPage.xaml is not valid XML: $_" }

if ($view.DocumentElement.LocalName -ne 'HostedPage') {
    throw 'The proxy settings page lost its native HostedPage/navigation root.'
}
if ($viewText -match 'Microsoft\.UI\.Xaml|muxc:') {
    throw 'The page introduced a WinUI-only dependency incompatible with W10M 15063.'
}
if ($appXaml -notmatch 'ms-appx:///Themes/AmugramMobileTokens\.xaml') {
    throw 'The shared mobile token dictionary is no longer loaded by the application.'
}

$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$list = $view.SelectSingleNode("//*[@x:Name='List']", $ns)
if ($null -eq $list -or $list.LocalName -ne 'TableListView' -or
    $list.GetAttribute('ChoosingItemContainer') -ne 'OnChoosingItemContainer' -or
    $list.GetAttribute('IsItemClickEnabled') -ne 'True') {
    throw 'The proxy entries must remain a virtualized TableListView with item clicks and recycled containers.'
}
if ($list.GetAttribute('AutomationProperties.Name') -ne '{CustomResource ProxyConnections}') {
    throw 'The proxy list must have a localized accessible name.'
}

foreach ($needle in @(
    'ItemsSource="{x:Bind ViewModel.Items}"',
    'SelectedItem="{x:Bind ViewModel.SelectedItem, Mode=TwoWay}"',
    'ItemClick="List_ItemClick"',
    'ChoosingItemContainer="OnChoosingItemContainer"',
    'ViewModel.AddCommand',
    'ConnectionTemplateSelector.ItemTemplate',
    'ConnectionTemplateSelector.ProxyTemplate',
    'Status="{x:Bind Status, Mode=OneWay}"',
    'TypeLabel}',
    'IsEnabled, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}',
    'AutomationProperties.Name="{CustomResource Connected}"',
    'TextWrapping="Wrap"',
    'AmugramMobileRowMinimum',
    'AmugramMobileSurfaceCardStyle',
    'AmugramMobileTouchPreferred',
    'AmugramMobileRadiusPill',
    'ContentTemplate="{TemplateBinding ContentTemplate}"')) {
    if (-not $viewText.Contains($needle)) { throw "The proxy mobile layout is missing '$needle'." }
}

$mobileTokenNames = [regex]::Matches($viewText, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $mobileTokenNames) {
    if ($tokens -notmatch "x:Key=`"$token`"") { throw "Shared mobile token '$token' is undefined." }
}

$resourceKeys = [regex]::Matches($viewText, '\{CustomResource ([A-Za-z0-9_.]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($language in @('ru', 'en')) {
    foreach ($key in $resourceKeys) {
        $parts = $key.Split('.', 2)
        if ($parts.Length -eq 2) {
            $resourceName = $parts[0]
            $resourceKey = $parts[1]
        }
        else {
            $resourceName = 'Resources'
            $resourceKey = $parts[0]
        }
        $path = Join-Path $app "Strings/$language/$resourceName.resw"
        try { [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $path)) }
        catch { throw "$language resource file '$resourceName.resw' is not valid XML: $_" }
        if ($null -eq $resources.SelectSingleNode("/root/data[@name='$resourceKey']")) {
            throw "$language resources are missing '$key'."
        }
    }
}

if ($codeText -notmatch 'ViewModel\.EnableCommand\.Execute\(e\.ClickedItem\)' -or
    $codeText -notmatch 'ViewModel\.AddCommand|ViewModel\.EditCommand|ViewModel\.RemoveCommand' -or
    $codeText -notmatch 'proxy\s*==\s*null\s*\|\|\s*proxy\.IsBuiltIn') {
    throw 'The existing enable/add/edit/remove routes or built-in proxy protection changed.'
}
if ($codeText -notmatch 'ViewModel\.ShareCommand' -or
    $codeText -notmatch 'ViewModel\.CopyLinkCommand' -or
    $codeText -notmatch 'Proxy_ContextRequested') {
    throw 'The existing proxy share/copy context actions changed.'
}

foreach ($needle in @(
    'TgWsProxyService.EnsureEntryAsync',
    'new GetProxies()',
    'new PingProxy(',
    'new AddProxy(',
    'new EnableProxy(',
    'new DisableProxy()',
    'new EditProxy(',
    'new RemoveProxy(',
    'MessagePopup.ShowAsync(Strings.Resources.DeleteProxy',
    'new ConnectionStatusChecking()',
    'new ConnectionStatusConnecting()',
    'new ConnectionStatusReady(',
    'new ConnectionStatusError(',
    'private int _enabledProxyId',
    'public RelayCommand<ProxyViewModel> ShareCommand',
    'public RelayCommand<ProxyViewModel> CopyLinkCommand')) {
    if (-not $viewModel.Contains($needle)) { throw "The existing proxy operation '$needle' was not found." }
}

if ($popupCode -notmatch 'CopyProxyValuesFromClipboard\(\)' -or
    $popupCode -notmatch 'GetWebLinkAsync\(\)' -or
    $popupCode -notmatch 'query\.GetParameter\("secret"\)' -or
    $popupCode -notmatch 'private async void Share_Click' -or
    $popupCode -notmatch 'SharePopup\.GetForCurrentView\(\)\.ShowAsync' -or
    $popupCode -notmatch 'new Uri\(MeUrlPrefixConverter\.Convert') {
    throw 'The existing clipboard import or proxy-link share flow in ProxyPopup changed.'
}

'PASS: proxy list/accessibility/mobile tokens, RU/EN resources, active marker, recycled rows, enable/add/edit/delete/share/copy, clipboard import and confirmation routes verified statically; no proxy or network operation was executed.'
