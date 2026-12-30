$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$proxyPage = Get-Content (Join-Path $root 'Views/Settings/SettingsProxiesPage.xaml') -Raw
$voipViewModel = Get-Content (Join-Path $root 'ViewModels/Settings/SettingsVoIPViewModel.cs') -Raw
$voipPage = Get-Content (Join-Path $root 'Views/Settings/SettingsVoIPPage.xaml') -Raw
$voipCodeBehind = Get-Content (Join-Path $root 'Views/Settings/SettingsVoIPPage.xaml.cs') -Raw
$voipService = Get-Content (Join-Path $root 'Services/CallsService.cs') -Raw
$ruAdditional = Get-Content (Join-Path $root 'Strings/ru/Additional.resw') -Raw
$enAdditional = Get-Content (Join-Path $root 'Strings/en/Additional.resw') -Raw
$nativeDescriptor = Get-Content (Join-Path $PSScriptRoot '../../Telegram.Native.Calls/VoipDescriptor.idl') -Raw

if ($proxyPage -notmatch '(?s)<CheckBox\s+x:Name="FieldCalls".*?IsEnabled="False"') {
    throw 'The existing proxy calls checkbox no longer reflects its unsupported state.'
}
if ($proxyPage -match '(?s)<CheckBox\s+x:Name="FieldCalls".*?(IsChecked|Command|Checked|Unchecked)=') {
    throw 'The disabled proxy calls checkbox unexpectedly has an active binding/handler.'
}
if (-not $proxyPage.Contains('Footer="{CustomResource Additional.UseProxyForCallsUnavailable}"')) {
    throw 'Proxy-for-calls footer does not explain the current transport limitation.'
}
if ($ruAdditional -notmatch '(?s)<data name="UseProxyForCallsUnavailable".*?<value>[^<]*текущей версии[^<]*нет настройки прокси[^<]*пока недоступен[^<]*</value>') {
    throw 'Russian proxy-for-calls explanation must describe the current transport limitation.'
}
if ($enAdditional -notmatch '(?s)<data name="UseProxyForCallsUnavailable".*?<value>[^<]*current Windows Mobile call transport[^<]*no proxy setting[^<]*unavailable in this version[^<]*</value>') {
    throw 'English proxy-for-calls explanation must describe the current transport limitation.'
}
foreach ($source in @($voipViewModel, $voipPage, $voipCodeBehind)) {
    if ($source -match 'UseProxyForCalls|FieldCalls|ProxyForCalls') {
        throw 'VoIP audio settings must not be mistaken for proxy-call transport support.'
    }
}

$descriptorStart = $voipService.IndexOf('var descriptor = new VoipDescriptor')
$descriptorEnd = $voipService.IndexOf('};', $descriptorStart)
if ($descriptorStart -lt 0 -or $descriptorEnd -lt $descriptorStart) {
    throw 'Could not locate native call descriptor initialization.'
}
$descriptorUse = $voipService.Substring($descriptorStart, $descriptorEnd - $descriptorStart)
if ($descriptorUse -match 'Proxy|proxy') { throw 'Call descriptor unexpectedly uses proxy settings.' }
if ($nativeDescriptor -match '(?im)^\s*(String|Boolean|Int32|UInt32).*Proxy') {
    throw 'Native VoIP descriptor unexpectedly exposes proxy configuration.'
}

Write-Output 'PASS: Proxy-for-calls remains disabled because the current native call transport has no proxy configuration.'
