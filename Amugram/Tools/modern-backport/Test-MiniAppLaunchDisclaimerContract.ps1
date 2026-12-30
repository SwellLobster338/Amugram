$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '..\..\Amugram\ViewModels\DialogViewModel.Messages.cs')
function Assert-Contract([string] $pattern, [string] $description) {
    if ($source -notmatch $pattern) { throw "Missing contract: $description" }
}
Assert-Contract 'var myId = service\.Options\?\.MyId \?\? 0' 'stable account identity'
Assert-Contract '"miniapp\.disclaimer\." \+ myId\.ToString\(CultureInfo\.InvariantCulture\) \+ "\."' 'account-scoped consent'
Assert-Contract 'bot\.Id\.ToString\(CultureInfo\.InvariantCulture\)' 'bot-scoped consent'
Assert-Contract 'Strings\.Resources\.BotPermissionGameAlert' 'localized disclosure'
Assert-Contract '(?s)result != ContentDialogResult\.Primary \|\| !SameAccount\(\).*?if \(myId > 0\) ApplicationData\.Current\.LocalSettings\.Values\[key\] = true' 'explicit consent for known account before persistence'
Assert-Contract 'myId > 0 && values\.TryGetValue' 'unknown account cannot reuse consent'
Assert-Contract '\(service\.Options\?\.MyId \?\? 0\) == myId && isCurrent\(\)' 'account identity rechecked after prompt'
Assert-Contract 'Interlocked\.CompareExchange\(ref _miniAppDisclaimerOpen' 'concurrent prompt guard'
Assert-Contract '(?s)ConfirmMiniAppLaunchAsync\(service, bot, IsCurrent\).*?new OpenWebApp' 'inline app consent before opening'
Assert-Contract '(?s)OpenBotMenuWebAppAsync\(\).*?ConfirmMiniAppLaunchAsync\(service, bot, IsCurrent\).*?MessageHelper\.OpenTelegramUrl.*?new OpenWebApp' 'menu app consent before opening'
Assert-Contract 'ReferenceEquals\(origin, NavigationService\.Content\)' 'stale navigation guard'
foreach ($name in @('uri', 'opened', 'authorized')) {
    Assert-Contract ("string\.IsNullOrEmpty\(" + $name + "\.UserInfo\)") "reject $name URL credentials"
}
$helper = Get-Content -Raw (Join-Path $PSScriptRoot '..\..\Amugram\Common\MessageHelper.cs')
if ($helper -notmatch 'string\.IsNullOrEmpty\(candidate\.UserInfo\)') { throw 'Menu URL credentials not rejected' }
Write-Output 'Mini App launch disclaimer source contract passed.'
