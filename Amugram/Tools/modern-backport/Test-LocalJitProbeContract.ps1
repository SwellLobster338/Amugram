#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'
$tokens = $null; $errors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($build,[ref]$tokens,[ref]$errors)
if ($errors.Count) { throw 'Build script parse errors.' }
foreach ($name in @('Get-SourceHash','ConvertTo-LegacyManifest','ConvertTo-LocalJitProbeHost')) {
    $fn = $ast.Find({ param($n) $n -is [Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name }, $true)
    if (!$fn) { throw "Missing $name" }
    . ([scriptblock]::Create($fn.Extent.Text))
}
. (Join-Path $PSScriptRoot 'Resolve-LegacyManifestRecovery.ps1')
$original = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot '../../Amugram/Package.appxmanifest'))
$hostBytes = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot '../../Amugram.Native.Venetium/MiniHost.cpp'))
$LocalJitProbe = $false
$normal = ConvertTo-LegacyManifest $original
if ($normal -match 'Name="codeGeneration"') { throw 'Default manifest enables JIT.' }
$LocalJitProbe = $true
$legacy = ConvertTo-LegacyManifest $original
$xml = [xml]$legacy.TrimStart([char]0xfeff)
$cap = @($xml.Package.Capabilities.Capability | Where-Object Name -eq 'codeGeneration')
if ($cap.Count -ne 1 -or $xml.Package.Identity.Publisher -ne 'CN=SwellLobster338') { throw 'Invalid probe manifest.' }
$hostText = ConvertTo-LocalJitProbeHost $hostBytes
if ([regex]::Matches($hostText, 'params\.jit\s*=\s*true').Count -ne 1) { throw 'Invalid probe host.' }
$rejected = $false
try { $null = ConvertTo-LocalJitProbeHost ([Text.Encoding]::UTF8.GetBytes($hostText)) } catch { $rejected = $true }
if (!$rejected) { throw 'Repeated host injection accepted.' }
$temp = [IO.Path]::GetTempFileName()
try {
    [IO.File]::WriteAllText($temp,$legacy,[Text.UTF8Encoding]::new($false))
    $doc = [xml](Get-Content -LiteralPath $temp -Raw)
    $identity = $doc.GetElementsByTagName('Identity')[0]
    $version = [version]$identity.Attributes['Version'].Value
    $next = [version]::new($version.Major,$version.Minor,$version.Build,($version.Revision+1)).ToString()
    $identity.Attributes['Version'].Value = $next
    $doc.Save($temp)
    $recovered = Resolve-LegacyManifestRecovery -Original $original -Current ([IO.File]::ReadAllBytes($temp))
    $result = [xml]([Text.Encoding]::UTF8.GetString($recovered).TrimStart([char]0xfeff))
    $old = [xml]([Text.Encoding]::UTF8.GetString($original).TrimStart([char]0xfeff))
    if ($result.Package.Identity.Publisher -ne $old.Package.Identity.Publisher -or
        $result.Package.Identity.Version -ne $next -or
        @($result.Package.Capabilities.Capability | Where-Object Name -eq 'codeGeneration').Count) {
        throw 'Probe manifest recovery failed.'
    }
    # Recovery also covers interruption after UpdateManifest resets the
    # publisher/version and before AutoVersion completes.
    [IO.File]::WriteAllText($temp,$legacy,[Text.UTF8Encoding]::new($false))
    $reset = [xml](Get-Content -LiteralPath $temp -Raw)
    $resetIdentity = $reset.GetElementsByTagName('Identity')[0]
    $resetIdentity.Attributes['Publisher'].Value = 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02'
    $resetIdentity.Attributes['Version'].Value = '{0}.{1}.{2}.0' -f $version.Major,$version.Minor,$version.Build
    $reset.Save($temp)
    $resetRecovered = Resolve-LegacyManifestRecovery -Original $original -Current ([IO.File]::ReadAllBytes($temp))
    if ((Get-SourceHash $resetRecovered) -ne (Get-SourceHash $original)) { throw 'Probe reset recovery failed.' }
    [IO.File]::WriteAllText($temp,$legacy,[Text.UTF8Encoding]::new($false))
    $doc = [xml](Get-Content -LiteralPath $temp -Raw)
    $identity = $doc.GetElementsByTagName('Identity')[0]
    $identity.Attributes['Version'].Value = $next
    $identity.Attributes['Name'].Value = 'UnexpectedEdit'
    $doc.Save($temp)
    $rejected = $false
    try { $null = Resolve-LegacyManifestRecovery -Original $original -Current ([IO.File]::ReadAllBytes($temp)) } catch { $rejected = $true }
    if (!$rejected) { throw 'Concurrent manifest edit accepted.' }
} finally { [IO.File]::Delete($temp) }
$scriptText = [IO.File]::ReadAllText($build)
foreach ($s in @('!$LocalLegacyIdentity','!$VenetiumRuntimeDir','$StoreUpload -or $CompileOnly',
    'LocalJitProbe = [bool]$LocalJitProbe','$entry.OriginalHash','$entry.BuildHash',
    'ConvertTo-LocalJitProbeHost $bytes')) {
    if (!$scriptText.Contains($s)) { throw "Missing probe guard: $s" }
}
Write-Output 'Local JIT probe transform and recovery contract passed'
