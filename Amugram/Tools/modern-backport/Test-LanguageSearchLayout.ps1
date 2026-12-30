$ErrorActionPreference = 'Stop'
[xml]$doc = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsLanguagePage.xaml')
$styles = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Common/CommonStyles.xaml')))
$search = $doc.SelectSingleNode('//*[local-name()="TextBox" and @*[local-name()="Name"]="SearchField"]')
if (!$search -or $search.GetAttribute('Style') -ne '{StaticResource AmugramSettingsSearchStyle}') { throw 'Language search must use the settings search style' }
if ($search.GetAttribute('Height') -ne '44' -or $search.GetAttribute('VerticalContentAlignment') -ne 'Center') { throw 'Search text must be vertically centered' }
if ($styles -notmatch 'x:Key="AmugramSettingsSearchStyle"' -or $styles -notmatch 'x:Key="AmugramSettingsCheckBoxStyle"') { throw 'Shared settings styles missing' }
$check = $doc.SelectSingleNode('//*[local-name()="DesktopSettingsCheckBox"]')
if (!$check -or $check.GetAttribute('Style') -ne '{StaticResource AmugramSettingsCheckBoxStyle}') { throw 'Language checkbox must use shared settings style' }
if ($doc.SelectSingleNode('//*[local-name()="RadioButton"]//*[local-name()="Rectangle"]')) { throw 'Trailing language row separator must be removed' }
Write-Output 'Language settings search and checkbox layout contracts passed.'