$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/Settings/Phone/SettingsPhoneSentCodePage.xaml'
try { [xml]$document = [IO.File]::ReadAllText((Resolve-Path $path)) } catch { throw "SettingsPhoneSentCodePage.xaml is invalid: $_" }
$resend = $document.SelectSingleNode("//*[local-name()='HyperlinkButton' and @Command='{x:Bind ViewModel.ResendCommand}']")
if ($null -eq $resend) { throw 'The verification-code resend action is missing.' }
if ($resend.GetAttribute('MinHeight') -ne '{StaticResource AmugramMobileTouchPreferred}') {
    throw 'The resend action must use the shared preferred mobile touch height.'
}
if ($resend.GetAttribute('HorizontalAlignment') -ne 'Stretch' -or $resend.GetAttribute('HorizontalContentAlignment') -ne 'Center') {
    throw 'The resend action must remain a full-width centered touch target.'
}
if ($resend.GetAttribute('Content') -ne '{CustomResource DidNotGetTheCode}') {
    throw 'The resend label changed.'
}

'PASS: phone-code resend keeps its command and centered full-width layout with the shared mobile touch height.'
