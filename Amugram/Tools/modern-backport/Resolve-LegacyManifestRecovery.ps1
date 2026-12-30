# Resolve only the exact manifest produced by AutoVersion.ps1.
function Resolve-LegacyManifestRecovery {
    param([byte[]]$Original, [byte[]]$Current)
    $originalText = [Text.Encoding]::UTF8.GetString($Original)
    $legacyText = ConvertTo-LegacyManifest $Original
    $legacyBytes = [Text.UTF8Encoding]::new($false).GetBytes($legacyText)
    if ((Get-SourceHash $Current) -eq (Get-SourceHash $legacyBytes)) { return ,$Original }
    $currentText = [Text.Encoding]::UTF8.GetString($Current)
    try {
        $oldXml = [xml]$legacyText.TrimStart([char]0xfeff)
        $newXml = [xml]$currentText.TrimStart([char]0xfeff)
        $old = [version]$oldXml.Package.Identity.Version
        $new = [version]$newXml.Package.Identity.Version
    } catch { throw 'Invalid manifest during recovery.' }
    # UpdateManifest runs before the publisher override and AutoVersion. A
    # failure in that interval may leave its exact reset manifest on disk.
    if ($new.Major -eq $old.Major -and $new.Minor -eq $old.Minor -and
        $new.Build -eq $old.Build -and $new.Revision -eq 0) {
        $resetTemp = [IO.Path]::GetTempFileName()
        try {
            foreach ($publisher in @('CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02','CN=SwellLobster338')) {
                [IO.File]::WriteAllBytes($resetTemp,$legacyBytes)
                [xml]$reset = Get-Content -LiteralPath $resetTemp -Raw
                $identity = $reset.GetElementsByTagName('Identity')[0]
                $identity.Attributes['Name'].Value = 'SwellLobster338.Amugram'
                $identity.Attributes['Publisher'].Value = $publisher
                $identity.Attributes['Version'].Value = $new.ToString()
                $reset.GetElementsByTagName('Properties')[0].GetElementsByTagName('DisplayName')[0].InnerText = 'Amugram'
                $reset.GetElementsByTagName('uap:VisualElements')[0].Attributes['DisplayName'].Value = 'Amugram'
                $reset.Save($resetTemp)
                if ((Get-SourceHash ([IO.File]::ReadAllBytes($resetTemp))) -eq (Get-SourceHash $Current)) { return ,$Original }
            }
        } finally { [IO.File]::Delete($resetTemp) }
    }
    if ($new.Major -ne $old.Major -or $new.Minor -ne $old.Minor -or
        $new.Build -ne $old.Build -or $new.Revision -lt $old.Revision) {
        throw 'Unexpected manifest version during recovery.'
    }
    # Match the exact XML serialization used by AutoVersion.ps1.
    $temp = [IO.Path]::GetTempFileName()
    try {
        [IO.File]::WriteAllBytes($temp, $legacyBytes)
        [xml]$doc = Get-Content -LiteralPath $temp -Raw
        $doc.GetElementsByTagName('Identity')[0].Attributes['Version'].Value = $new.ToString()
        $doc.Save($temp)
        if ((Get-SourceHash ([IO.File]::ReadAllBytes($temp))) -ne (Get-SourceHash $Current)) {
            throw 'Manifest contains changes beyond the expected version update.'
        }
    } finally { [IO.File]::Delete($temp) }
    # AutoVersion can serialize the same revision when the source is already
    # pinned to the generated version. Restore its original bytes in that case.
    if ($new -eq $old) { return ,$Original }
    $publisher = ([xml]$originalText.TrimStart([char]0xfeff)).Package.Identity.Publisher
    $escaped = [Security.SecurityElement]::Escape($publisher)
    $restored = [regex]::Replace($currentText, '(<Identity\s[^>]*?Publisher=")[^"]+(")', { param($m) $m.Groups[1].Value + $escaped + $m.Groups[2].Value })
    if ($LocalJitProbe) {
        # The exact build manifest was already verified above. Remove only
        # the capability inserted by ConvertTo-LegacyManifest.
        $capability = '(?m)^[ \t]*<Capability Name="codeGeneration" />\r?\n'
        if ([regex]::Matches($restored, $capability).Count -ne 1) {
            throw 'Unexpected JIT capability serialization during recovery.'
        }
        $restored = [regex]::Replace($restored, $capability, '')
    }
    return ,([Text.UTF8Encoding]::new($false).GetBytes($restored))
}
