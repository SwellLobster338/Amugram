$ErrorActionPreference = 'Stop'

$app = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$ruPath = Join-Path $app 'Strings/ru/Additional.resw'
$enPath = Join-Path $app 'Strings/en/Additional.resw'
$pagePath = Join-Path $app 'Views/Settings/Privacy/SettingsPrivacyShowPhonePage.xaml'

function ReadResourceValue([string]$path, [string]$key) {
    $document = New-Object System.Xml.XmlDocument
    $document.Load($path)
    $nodes = $document.SelectNodes("/root/data[@name='$key']")
    if ($nodes.Count -ne 1) {
        throw "Expected one '$key' resource in '$path'; found $($nodes.Count)."
    }

    $value = $nodes[0].SelectSingleNode('value')
    if ($null -eq $value -or [string]::IsNullOrWhiteSpace($value.InnerText)) {
        throw "Resource '$key' is empty in '$path'."
    }

    return $value.InnerText
}

$ruValue = ReadResourceValue $ruPath 'DesktopPrivacyPhoneInfo4'
$enValue = ReadResourceValue $enPath 'DesktopPrivacyPhoneInfo4'
$expectedRuValue = 'По этой публичной ссылке можно начать с вами переписку:'
if ($ruValue -cne $expectedRuValue) {
    throw "Unexpected Russian value for DesktopPrivacyPhoneInfo4: '$ruValue'."
}
if ([string]::IsNullOrWhiteSpace($enValue)) {
    throw 'English fallback for DesktopPrivacyPhoneInfo4 is empty.'
}

$page = [IO.File]::ReadAllText($pagePath)
if ($page -notmatch '\{CustomResource\s+Desktop\.PrivacyPhoneInfo4\s*\}') {
    throw 'SettingsPrivacyShowPhonePage is not bound to Desktop.PrivacyPhoneInfo4.'
}

'PASS: unique nonempty RU/EN resources and the phone privacy page binding.'
