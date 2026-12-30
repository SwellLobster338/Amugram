param([string]$Version='281', [switch]$Release, [string]$ExpectedThumbprint='C1C9F530AA1ECEDF36D6A88CEAEFB284E55362B0', [string]$BundlePath, [ValidateSet('ARM','x64')][string]$Architecture='ARM', [switch]$SkipInstallerCertificateCheck)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
try { Add-Type -AssemblyName System.Security.Cryptography.Pkcs -ErrorAction Stop }
catch { Add-Type -AssemblyName System.Security }
$suffix=if($Release){''}else{'_Debug'}
$root=Join-Path $PSScriptRoot '../../Amugram/AppPackages'
if ([string]::IsNullOrWhiteSpace($BundlePath)) {
    $folder=Join-Path $root "Amugram_26.10.6012.$($Version)$($suffix)_Test"
    $bundle=Join-Path $folder "Amugram_26.10.6012.$($Version)_arm$($suffix).appxbundle"
} else {
    $bundle=(Resolve-Path -LiteralPath $BundlePath).Path
    $folder=Split-Path -Parent $bundle
}
$expected=$ExpectedThumbprint.Replace(' ','').ToUpperInvariant()
function Check-Signature([IO.Compression.ZipArchive]$archive,[string]$label){
    $entry=$archive.GetEntry('AppxSignature.p7x');if(!$entry){throw "Missing signature: $label"}
    $memory=[IO.MemoryStream]::new();$stream=$entry.Open()
    try{$stream.CopyTo($memory)}finally{$stream.Dispose()}
    $bytes=$memory.ToArray();$memory.Dispose()
    if([Text.Encoding]::ASCII.GetString($bytes,0,4) -ne 'PKCX'){throw "Invalid APPX signature prefix: $label"}
    $cms=[Security.Cryptography.Pkcs.SignedCms]::new()
    $cms.Decode([byte[]]$bytes[4..($bytes.Length-1)])
    # Validate cryptography independently of this host's certificate trust store.
    # Package content/block hashes are checked separately by Test-PackageIntegrity.
    $cms.CheckSignature($true)
    if($cms.SignerInfos.Count -ne 1 -or $cms.SignerInfos[0].Certificate.Thumbprint -ne $expected){throw "Unexpected signer: $label"}
}
$archive=[IO.Compression.ZipFile]::OpenRead($bundle)
try{
    Check-Signature $archive 'bundle'
    $core=$archive.Entries|Where-Object{$_.Name -match ('_' + $Architecture + '(?:_Debug)?\.appx$')}|Select-Object -First 1
    if(!$core){throw "Missing $Architecture payload"}
    $memory=[IO.MemoryStream]::new();$stream=$core.Open()
    try{$stream.CopyTo($memory)}finally{$stream.Dispose()}
    $memory.Position=0;$app=[IO.Compression.ZipArchive]::new($memory,[IO.Compression.ZipArchiveMode]::Read)
    try{Check-Signature $app "$Architecture app"}finally{$app.Dispose();$memory.Dispose()}
}finally{$archive.Dispose()}
if ($SkipInstallerCertificateCheck) {
    'PASS: bundle and payload CMS signatures match the expected thumbprint.'
    return
}
$cer=Get-ChildItem -LiteralPath $folder -Filter '*.cer'|Select-Object -First 1
if(!$cer){throw 'Installer certificate missing'}
$certificate=[Security.Cryptography.X509Certificates.X509Certificate2]::new($cer.FullName)
if($certificate.Thumbprint -ne $expected){throw 'Installer certificate does not match the app signer'}
'PASS: bundle and ARM payload CMS signatures are valid and match the included installer certificate. Host root trust was not changed; block hashes are verified separately.'
