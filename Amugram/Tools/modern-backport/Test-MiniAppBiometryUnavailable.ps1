$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Common/MiniAppBiometry.cs')
foreach ($name in @('get_info','request_access','request_auth','update_token','open_settings')) { if (-not $s.Contains('web_app_biometry_' + $name)) { throw "Missing $name" } }
foreach ($name in @('biometry_info_received','biometry_auth_requested','biometry_token_updated')) { if (-not $s.Contains($name)) { throw "Missing $name" } }
if ($s -match 'PasswordVault|LocalSettings|RequestSignAsync|RequestVerificationAsync') { throw 'Unavailable implementation must not store or authorize tokens.' }
$page = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs')
$project = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj')
if (!$page.Contains('_biometry.TryHandle(type, SendEvent)') -or !$project.Contains('Common\MiniAppBiometry.cs')) { throw 'Biometry bridge is not integrated.' }

'Biometry unavailable contracts passed.'
