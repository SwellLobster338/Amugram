$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path

$proxySource = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\ViewModels\Settings\SettingsProxiesViewModel.cs")

$proxyStubs = [IO.File]::ReadAllText("$PSScriptRoot\ProxyTestStubs.cs.txt")

$proxyMutex = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Common\DisposableMutex.cs")

$proxySource = [regex]::Replace($proxySource, '(?m)^using .+;[\r\n]+', '')

$proxyMutex = [regex]::Replace($proxyMutex, '(?m)^using .+;[\r\n]+', '')

$proxyPrefix = 'using Amugram.Common; using Telegram.Td.Api; using Amugram.Collections; using Amugram.Navigation; using Amugram.Controls; using Amugram.Services; using Amugram.Views.Popups; using Windows.UI.Xaml.Controls; using Windows.UI.Xaml.Navigation;'

Add-Type -TypeDefinition ($proxyPrefix + $proxyStubs + $proxyMutex + $proxySource)

[ProxyTests]::Run()





Write-Output 'PASS: actual proxy ViewModel restores enabled state, preserves edit, observes failures and serializes additions (mock TDLib/UI).'

