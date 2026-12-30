$ErrorActionPreference = 'Stop'

$pagePath = Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsStickersArchivedPage.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $pagePath))
try { [xml]$document = $source } catch { throw "SettingsStickersArchivedPage.xaml is invalid: $_" }

$retryButtons = @($document.SelectNodes("//*[local-name()='Button' and @Click='Retry_Click']"))
if ($retryButtons.Count -ne 2) { throw "Expected both archived-sticker retry buttons; found $($retryButtons.Count)." }
foreach ($button in $retryButtons) {
    if ($button.GetAttribute('MinHeight') -ne '{StaticResource AmugramMobileTouchPreferred}') {
        throw 'Both retry buttons must use the shared preferred mobile touch height.'
    }
    if ($button.GetAttribute('Content') -ne '{CustomResource Retry}') {
        throw 'Retry label changed while validating the touch target.'
    }
}

'PASS: both archived sticker retry actions use the shared mobile touch target and preserve their labels.'
