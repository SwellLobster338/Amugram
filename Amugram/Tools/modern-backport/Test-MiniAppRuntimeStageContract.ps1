#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
$runtime = Join-Path $root 'runtime'
$manifest = Join-Path $root 'hashes.json'
try {
    [IO.Directory]::CreateDirectory($runtime) | Out-Null
    $names = @('venetium_engine.dll','venetium_engine.pak','icudtl.dat','snapshot_blob.bin','libEGL.dll','libGLESv2.dll')
    $hashes = [ordered]@{}
    foreach ($name in $names) {
        $bytes = [byte[]]::new(128)
        if ($name.EndsWith('.dll')) {
            $bytes[0]=0x4d; $bytes[1]=0x5a; $bytes[0x3c]=0x40
            $bytes[0x40]=0x50; $bytes[0x41]=0x45
            $bytes[0x44]=0xc4; $bytes[0x45]=0x01
        } else { $bytes[0]=1 }
        $file = Join-Path $runtime $name
        [IO.File]::WriteAllBytes($file, $bytes)
        $hashes[$name] = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    }
    $hashes | ConvertTo-Json | Set-Content -LiteralPath $manifest
    $check = Join-Path $PSScriptRoot 'Test-MiniAppRuntimeStage.ps1'
    & $check -RuntimeDirectory $runtime -ManifestPath $manifest
    [IO.File]::WriteAllText((Join-Path $runtime 'icudtl.dat'), 'changed')
    $rejected = $false
    try { & $check -RuntimeDirectory $runtime -ManifestPath $manifest } catch { $rejected = $true }
    if (!$rejected) { throw 'Tampered runtime was accepted.' }
    $restored = [byte[]]::new(128)
    $restored[0] = 1
    [IO.File]::WriteAllBytes((Join-Path $runtime 'icudtl.dat'), $restored)
    [IO.File]::WriteAllText((Join-Path $runtime 'unexpected.txt'), 'extra')
    $rejected = $false
    try { & $check -RuntimeDirectory $runtime -ManifestPath $manifest } catch { $rejected = $true }
    if (!$rejected) { throw 'Unexpected runtime file was accepted.' }
    Write-Output 'PASS: runtime stage rejects tampering and extra files.'
} finally {
    if ([IO.Directory]::Exists($root)) { [IO.Directory]::Delete($root, $true) }
}
