#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
$close = $source.Substring($source.IndexOf('private async System.Threading.Tasks.Task CloseAsync(bool confirm)'))
$close = $close.Substring(0, $close.IndexOf('private void SendTheme()'))
foreach ($pattern in @('Window.Current','window.Bounds.Width','window.Bounds.Height','window.SizeChanged += Resize','window.SizeChanged -= Resize','popup.IsOpen = false','Amugram.Strings.Resources.Close','Additional.MiniAppResetChanges','Amugram.Strings.Resources.Cancel','ReferenceEquals(origin, _origin)','_dismissClosePrompt = null')) {
    if (!$close.Contains($pattern)) { throw "Missing close confirmation contract: $pattern" }
}
if ($close.Contains('ContentDialogPlacement') -or $close.Contains('Services.LocaleService.Current.Language')) { throw 'Unsupported API or hardcoded locale.' }
if (!$close.Contains('generation == _navigationGeneration')) { throw 'Old close prompt can close a replacement document.' }
$reset = [regex]::Match($source, '(?s)private void ResetCloseConfirmation\(\).*?\n        \}')
if (!$reset.Value.Contains('_needCloseConfirmation = false;') -or !$reset.Value.Contains('_dismissClosePrompt?.Invoke();')) { throw 'Document close confirmation is not reset and dismissed.' }
foreach ($method in @('RetryNavigation', 'NativeStartupFailed')) {
    $body = [regex]::Match($source, "(?s)private void $method\(\).*?\n        \}").Value
    if (!$body.Contains('ResetCloseConfirmation();')) { throw "Stale close state retained by $method" }
}
$resources = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.cs') -Raw
if (!$resources.Contains('private static ILocaleService resourceLoader') -or !$resources.Contains('resourceLoader = LocaleService.Current')) { throw 'Client localization contract changed.' }
Write-Output 'PASS: window-sized close overlay resizes, cleans up and uses client localization.'
