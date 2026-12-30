function Assert-StoreBundleIdentity {
    param([xml]$BundleManifest, [xml]$AppManifest, [string]$Architecture)
    $bundleId = $BundleManifest.SelectSingleNode('/*[local-name()="Bundle"]/*[local-name()="Identity"]')
    $appId = $AppManifest.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Identity"]')
    if (!$bundleId -or !$appId) { throw 'Missing package identity.' }
    foreach ($id in @($bundleId, $appId)) {
        if ($id.GetAttribute('Name') -cne 'SwellLobster338.Amugram' -or
            $id.GetAttribute('Publisher') -cne 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02') {
            throw 'Unexpected Store identity.'
        }
    }
    $version = $bundleId.GetAttribute('Version')
    if ($version -notmatch '^\d+\.\d+\.\d+\.\d+$' -or $appId.GetAttribute('Version') -cne $version) {
        throw 'Bundle and application versions must match.'
    }
    if ($appId.GetAttribute('ProcessorArchitecture') -ine $Architecture) {
        throw 'Application architecture mismatch.'
    }
}
