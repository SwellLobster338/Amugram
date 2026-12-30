$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml'
try { [xml]$xaml = [IO.File]::ReadAllText((Resolve-Path $path)) }
catch { throw "ProfilePage XAML is invalid: $_" }

$audio = $xaml.SelectSingleNode('//*[local-name()="Button" and @*[local-name()="Name" and namespace-uri()="http://schemas.microsoft.com/winfx/2006/xaml"]="ModernProfileAudio"]')
$title = $xaml.SelectSingleNode('//*[@*[local-name()="Name" and namespace-uri()="http://schemas.microsoft.com/winfx/2006/xaml"]="ModernProfileAudioTitle"]')
if ($null -eq $audio -or $null -eq $title -or
    $audio.GetAttribute('AutomationProperties.Name') -ne '{Binding ElementName=ModernProfileAudioTitle, Path=Text}' -or
    $audio.GetAttribute('Click') -ne 'ModernProfile_Click' -or
    [int]$audio.GetAttribute('MinHeight') -lt 48) {
    throw 'The dynamic profile-audio action must expose its current title to accessibility and preserve its touch action/target.'
}

'PASS: profile audio playback exposes its runtime title to accessibility and retains the 48-DIP action target.'
