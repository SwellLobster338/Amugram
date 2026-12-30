function Assert-StoreManifestCapabilities([xml]$Manifest) {
    if ($null -eq $Manifest) { throw 'Application manifest is required.' }
    $capabilities = @($Manifest.SelectNodes('/*[local-name()="Package"]/*[local-name()="Capabilities"]/*'))
    $restricted = @($capabilities | Where-Object {
        $_.LocalName -eq 'Capability' -and $_.GetAttribute('Name') -eq 'codeGeneration'
    })
    if ($restricted.Count) {
        throw 'Store package manifest contains restricted capability codeGeneration.'
    }
}
