$ErrorActionPreference = 'Stop'
$common = Join-Path $PSScriptRoot '..\..\Amugram\Common'
$message = Get-Content -Raw (Join-Path $common 'MessageHelper.cs')
$toast = Get-Content -Raw (Join-Path $common 'Toast.cs')
$window = Get-Content -Raw (Join-Path $common 'WindowContext.cs')
function Assert-Contract([bool] $condition, [string] $description) {
    if (!$condition) { throw "Missing contract: $description" }
}
Assert-Contract ($message -match '\["canonicalLink"\] = MiniAppHomeScreen\.IsCanonicalLink\(uri\) \? uri\.AbsoluteUri : null') 'original canonical URI only'
Assert-Contract ($toast -match '(?s)GetSession\(IActivatedEventArgs args\).*?TryGetActivation\(args, out var miniAppSession, out _, out _\).*?return miniAppSession;') 'account selected from validated tile record'
Assert-Contract ($window -match '(?s)TryGetActivation\(args, out var miniAppSession, out var botId, out var link\).*?active\.Id != miniAppSession.*?VerifyActivationAsync\(active\.ProtoService, botId, link, IsCurrent\).*?mainPage\.Activate\(link\.AbsoluteUri\).*?NavigateToMain\(link\.AbsoluteUri\)') 'verify account and bot before normal deep-link routing'
Assert-Contract ($window -match '(?s)bool IsCurrent\(\).*?_lifetime\.ActiveItem\.Id == miniAppSession.*?ReferenceEquals\(service\.Frame\.Content, origin\)') 'stale navigation guard'
Write-Output 'Mini App tile activation source contract passed.'
