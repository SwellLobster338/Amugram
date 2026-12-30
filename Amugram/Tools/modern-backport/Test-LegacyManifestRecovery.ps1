#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'
$tokens = $null; $errors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($build,[ref]$tokens,[ref]$errors)
if ($errors.Count) { throw 'Build script parse errors.' }
foreach ($name in @('Get-SourceHash','ConvertTo-LegacyManifest')) {
    $fn = $ast.Find({ param($n) $n -is [Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name }, $true)
    if (!$fn) { throw "Missing $name" }
    . ([scriptblock]::Create($fn.Extent.Text))
}
. (Join-Path $PSScriptRoot 'Resolve-LegacyManifestRecovery.ps1')
$original = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot '../../Amugram/Package.appxmanifest'))
$temp = [IO.Path]::GetTempFileName()
try {
    $legacy = ConvertTo-LegacyManifest $original
    [IO.File]::WriteAllText($temp,$legacy,[Text.UTF8Encoding]::new($false))
    $doc = [xml](Get-Content -LiteralPath $temp -Raw)
    $identity = $doc.GetElementsByTagName('Identity')[0]
    $version = [version]$identity.Attributes['Version'].Value
    $doc.Save($temp)
    $same = Resolve-LegacyManifestRecovery -Original $original -Current ([IO.File]::ReadAllBytes($temp))
    if ((Get-SourceHash $same) -ne (Get-SourceHash $original)) { throw 'Same-version recovery failed.' }
    $next = [version]::new($version.Major,$version.Minor,$version.Build,($version.Revision+1)).ToString()
    $identity.Attributes['Version'].Value = $next
    $doc.Save($temp)
    $current = [IO.File]::ReadAllBytes($temp)
    $recovered = Resolve-LegacyManifestRecovery -Original $original -Current $current
    $actual = [xml]([Text.Encoding]::UTF8.GetString($recovered).TrimStart([char]0xfeff))
    $old = [xml][Text.Encoding]::UTF8.GetString($original).TrimStart([char]0xfeff)
    if ($actual.Package.Identity.Publisher -ne $old.Package.Identity.Publisher -or $actual.Package.Identity.Version -ne $next) {
        throw 'Publisher or version recovery failed.'
    }
    $identity.Attributes['Name'].Value = 'UnexpectedEdit'
    $doc.Save($temp)
    $rejected = $false
    try { $null = Resolve-LegacyManifestRecovery -Original $original -Current ([IO.File]::ReadAllBytes($temp)) }
    catch { $rejected = $true }
    if (!$rejected) { throw 'Unexpected edit was accepted.' }
    # Simulate UpdateManifest followed by the MSBuild publisher hook.
    [IO.File]::WriteAllText($temp,$legacy,[Text.UTF8Encoding]::new($false))
    [xml]$reset = Get-Content -LiteralPath $temp -Raw
    $resetIdentity = $reset.GetElementsByTagName('Identity')[0]
    $resetIdentity.Attributes['Publisher'].Value = 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02'
    $resetIdentity.Attributes['Version'].Value = '{0}.{1}.{2}.0' -f $version.Major,$version.Minor,$version.Build
    $reset.Save($temp)
    $resetRecovered = Resolve-LegacyManifestRecovery -Original $original -Current ([IO.File]::ReadAllBytes($temp))
    if ((Get-SourceHash $resetRecovered) -ne (Get-SourceHash $original)) { throw 'Reset recovery failed.' }
    & (Join-Path $PSScriptRoot 'Set-LegacyBuildPublisher.ps1') -Manifest $temp
    [xml]$afterHook = Get-Content -LiteralPath $temp -Raw
    if ($afterHook.Package.Identity.Publisher -ne 'CN=SwellLobster338') { throw 'Publisher hook failed.' }
    $afterHook.GetElementsByTagName('Identity')[0].Attributes['Version'].Value = $next
    $afterHook.Save($temp)
    $null = Resolve-LegacyManifestRecovery -Original $original -Current ([IO.File]::ReadAllBytes($temp))
    'PASS: AutoVersion increment restored with original publisher; concurrent edit rejected.'
} finally { [IO.File]::Delete($temp) }
