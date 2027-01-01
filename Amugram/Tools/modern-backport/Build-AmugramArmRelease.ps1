#requires -Version 7.2
param(
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path,
    [string]$MSBuildPath = 'E:\amugram\VS2022Community\MSBuild\Current\Bin\MSBuild.exe',
    [string]$LogPath = 'E:\amugram\Logs\build-amugram-arm-release.log',
    [string]$SDKReferenceDirectoryRoot,
    [ValidatePattern('^10[.]0[.][0-9]+[.]0$')][string]$WindowsSdkVersion,
    [string]$BackupRoot = (Join-Path $env:LOCALAPPDATA 'AmugramBuildBackups'),
    [string]$RestoreBackup,
    [string]$VenetiumRuntimeDir,
    [string]$VenetiumRuntimeManifest,
    [string]$PythonPath,
    [switch]$LocalLegacyIdentity,
    [switch]$LocalJitProbe,
    [switch]$LocalJitlessProbe,
    [switch]$Diagnostics,
    [switch]$StoreUpload,
    [string]$TestOutputDirectory,
    [switch]$UseTdlib73,
    [switch]$UsePinnedPackageVersion,
    [switch]$UsePrebuiltNative,
    [string]$StoreCertificateThumbprint,
    [string]$StoreOutputDirectory,
    [switch]$CompileOnly,
    [switch]$PrepareOnly
)

$ErrorActionPreference = 'Stop'
if ($UsePrebuiltNative -and !$StoreUpload) {
    throw 'Prebuilt native inputs are reserved for the validated Store CI pipeline.'
}
if ($LocalJitProbe -and !$RestoreBackup -and
    (!$LocalLegacyIdentity -or !$VenetiumRuntimeDir -or $StoreUpload -or $CompileOnly)) {
    throw "LocalJitProbe requires LocalLegacyIdentity and VenetiumRuntimeDir, and excludes StoreUpload and CompileOnly."
}
if ($LocalJitlessProbe -and
    (!$LocalLegacyIdentity -or !$VenetiumRuntimeDir -or $StoreUpload -or $CompileOnly -or $Diagnostics -or $LocalJitProbe)) {
    throw 'LocalJitlessProbe requires LocalLegacyIdentity and VenetiumRuntimeDir, and excludes StoreUpload, CompileOnly, Diagnostics and LocalJitProbe.'
}
if ($StoreUpload -and ($LocalLegacyIdentity -or $CompileOnly)) {
    throw 'StoreUpload cannot be combined with LocalLegacyIdentity or CompileOnly.'
}
if ($StoreUpload -and $Diagnostics) {
    throw 'StoreUpload cannot be combined with opt-in Amugram diagnostics.'
}
if ($StoreUpload) {
    if ([string]::IsNullOrWhiteSpace($VenetiumRuntimeDir)) {
        throw 'StoreUpload requires the ARM Mini App runtime directory.'
    }
    if ($StoreCertificateThumbprint -notmatch '^[0-9A-Fa-f]{40}$' -or [string]::IsNullOrWhiteSpace($StoreOutputDirectory)) {
        throw 'StoreUpload requires a 40-character StoreCertificateThumbprint and a new StoreOutputDirectory.'
    }
    if (Test-Path -LiteralPath $StoreOutputDirectory) { throw 'StoreOutputDirectory must be new.' }
    $storeOutput = [IO.Path]::GetFullPath($StoreOutputDirectory)
    $storeCert = Get-ChildItem Cert:\CurrentUser\My,Cert:\LocalMachine\My -ErrorAction SilentlyContinue |
        Where-Object Thumbprint -eq $StoreCertificateThumbprint | Where-Object HasPrivateKey | Select-Object -First 1
    if (!$storeCert -or $storeCert.Subject -cne 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02') {
        throw 'Store identity signing certificate with private key and expected subject not found.'
    }
}
$repoRoot = (Resolve-Path -LiteralPath $RepositoryRoot).Path
$projectDir = Join-Path $repoRoot 'Amugram\Amugram'
$project = Join-Path $projectDir 'Amugram.csproj'
$msbuild = $MSBuildPath
$log = $LogPath
$targets = Join-Path $PSScriptRoot 'AmugramUsePrebuiltTelegramCalls.targets'
$baseline = '1b8bde3daeee48f32a1d90333f18d1a108d0a329'
if ($UseTdlib73 -and [string]::IsNullOrWhiteSpace($SDKReferenceDirectoryRoot)) {
    throw 'UseTdlib73 requires an isolated TDLib 1.8.73 SDK root.'
}
$relativeFiles = @(
    'Amugram/Amugram/Controls/Messages/MessageBubble.Rich.cs',
    'Amugram/Amugram/Views/Popups/ForwardTopicPicker.cs',
    'Amugram/Amugram/Views/Popups/GiftMarketPopup.cs',
    'Amugram/Amugram/Views/Popups/CreateStoryPopup.cs',
    'Amugram/Amugram/Views/ForumTopicsPage.xaml.cs',
    'Amugram/Amugram/ViewModels/Communities/CommunityViewModel.cs',
    'Amugram/Amugram/Controls/Cells/ChatCell.xaml.cs',
    'Amugram/Amugram/ViewModels/DialogViewModel.Messages.cs'
)
$identityRelative = 'Amugram/Amugram/Package.appxmanifest'
$miniHostRelative = 'Amugram/Amugram.Native.Venetium/MiniHost.cpp'
$legacyThumbprint = '5EE5A43634EBAE8CF618EEE0392D25B9853717F1'
if ($LocalLegacyIdentity) { $relativeFiles += $identityRelative }
if ($LocalJitProbe -and !$RestoreBackup) { $relativeFiles += $miniHostRelative }
if ($RestoreBackup) {
    $recoveryManifest = Get-Content -Raw -LiteralPath (Join-Path $RestoreBackup 'manifest.json') | ConvertFrom-Json
    if ($recoveryManifest.LocalJitProbe) { $LocalJitProbe = $true }
    if ($recoveryManifest.Files.Path -contains $miniHostRelative -and $miniHostRelative -notin $relativeFiles) {
        $relativeFiles += $miniHostRelative
    }
    if ($recoveryManifest.Files.Path -contains $identityRelative -and $identityRelative -notin $relativeFiles) {
        $relativeFiles += $identityRelative
    }
}
$originalBytes = @{}
$headText = @{}
$originalHashes = @{}
. (Join-Path $PSScriptRoot 'AmugramTdlibCompatibility.ps1')

function Get-SourceHash([byte[]]$bytes) {
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
}

function ConvertTo-LegacyManifest([byte[]]$bytes) {
    $manifestText = [Text.Encoding]::UTF8.GetString($bytes)
    $xml = [xml]$manifestText.TrimStart([char]0xfeff)
    if (!$xml.Package.Identity.Version -or !$xml.Package.Identity.Publisher -or
        [regex]::Matches($manifestText, '(<Identity\s[^>]*?Publisher=")[^"]+(")').Count -ne 1) {
        throw 'Unexpected package identity manifest.'
    }
    $manifestText = [regex]::Replace($manifestText, '(<Identity\s[^>]*?Publisher=")[^"]+(")', '$1CN=SwellLobster338$2')
    if ($LocalJitProbe) {
        if ($manifestText -match 'Name="codeGeneration"' -or
            [regex]::Matches($manifestText, '<Capabilities>').Count -ne 1) {
            throw "Unexpected codeGeneration manifest state."
        }
        $manifestText = $manifestText.Replace('<Capabilities>', "<Capabilities>`n    <Capability Name=`"codeGeneration`" />")
    }
    return $manifestText
}
function ConvertTo-LocalJitProbeHost([byte[]]$bytes) {
    $source = [Text.Encoding]::UTF8.GetString($bytes)
    $needle = '    params.jit = true;'
    if ([regex]::Matches($source, [regex]::Escape($needle)).Count -ne 1 -or $source -match 'Local JIT probe only') {
        throw 'Unexpected MiniHost JIT configuration.'
    }
    return $source.Replace($needle, $needle + ' // Local JIT probe only.')
}
. (Join-Path $PSScriptRoot 'Resolve-LegacyManifestRecovery.ps1')

function Restore-SourceBackup([string]$directory) {
    $manifest = Get-Content -Raw -LiteralPath (Join-Path $directory 'manifest.json') | ConvertFrom-Json
    if ($manifest.RepositoryRoot -ne $repoRoot -or $manifest.Files.Count -ne $relativeFiles.Count) {
        throw 'Backup does not match this repository.'
    }
    $restore = @{}
    $indices = @{}
    foreach ($entry in $manifest.Files) {
        if ($entry.Path -notin $relativeFiles -or $restore.ContainsKey($entry.Path)) { throw 'Unexpected backup entry.' }
        if ($entry.Index -isnot [long] -or $entry.Index -lt 0 -or $entry.Index -ge $relativeFiles.Count -or $indices.ContainsKey($entry.Index)) { throw 'Invalid backup index.' }
        $indices[$entry.Index] = $true
        $bytes = [IO.File]::ReadAllBytes((Join-Path $directory ("{0}.bak" -f $entry.Index)))
        if ((Get-SourceHash $bytes) -ne $entry.OriginalHash) { throw "Backup hash mismatch: $($entry.Path)" }
        $path = Join-Path $repoRoot $entry.Path
        $currentHash = Get-SourceHash ([IO.File]::ReadAllBytes($path))
        if ($currentHash -notin @($entry.OriginalHash, $entry.BuildHash)) {
            if ($entry.Path -ne $identityRelative) { throw "Source changed after backup. Restore manually: $path" }
            $bytes = Resolve-LegacyManifestRecovery -Original $bytes -Current ([IO.File]::ReadAllBytes($path))
        }
        $restore[$entry.Path] = $bytes
    }
    foreach ($relative in $relativeFiles) {
        if (-not $restore.ContainsKey($relative)) { throw "Missing backup entry: $relative" }
    }
    foreach ($relative in $relativeFiles) {
        [IO.File]::WriteAllBytes((Join-Path $repoRoot $relative), $restore[$relative])
    }
}

if ($RestoreBackup) {
    Restore-SourceBackup $RestoreBackup
    Write-Output "Restored sources from $RestoreBackup"
    return
}

if ($LocalLegacyIdentity) {
    $cert = Get-ChildItem Cert:\CurrentUser\My,Cert:\LocalMachine\My -ErrorAction SilentlyContinue |
        Where-Object Thumbprint -eq $legacyThumbprint | Where-Object HasPrivateKey | Select-Object -First 1
    if (!$cert -or $cert.Subject -cne 'CN=SwellLobster338') {
        throw 'Legacy signing certificate with private key and expected subject not found.'
    }
}

foreach ($relative in $relativeFiles) {
    $path = Join-Path $repoRoot ($relative.Replace('/', '\'))
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing compatibility source: $path" }
    $bytes = [IO.File]::ReadAllBytes($path)
    $originalBytes[$path] = $bytes
    $originalHashes[$path] = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    if ($relative -eq $miniHostRelative) {
        $headText[$path] = ConvertTo-LocalJitProbeHost $bytes
        continue
    }
    if ($relative -eq $identityRelative) {
        $headText[$path] = ConvertTo-LegacyManifest $bytes
        continue
    }
    if ($UseTdlib73) {
        $headText[$path] = [Text.Encoding]::UTF8.GetString($bytes)
        continue
    }
    $content = & git -c safe.directory=$repoRoot -C $repoRoot show "${baseline}:$relative" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Could not read ${baseline}:$relative : $($content -join ' ')" }
    $headText[$path] = [string]::Join([Environment]::NewLine, [string[]]$content)

    # Adapt only API differences. Preserve all other working-tree changes.
    $headText[$path] = ConvertTo-AmugramCompatibleSource $relative ([Text.Encoding]::UTF8.GetString($bytes)) $headText[$path]

}

$utf8 = [Text.UTF8Encoding]::new($false)
if (-not (Test-Path -LiteralPath $msbuild -PathType Leaf)) { throw "MSBuild not found: $msbuild" }
if (-not (Test-Path -LiteralPath $targets -PathType Leaf)) { throw "Native targets not found: $targets" }
if (-not (Test-Path -LiteralPath $project -PathType Leaf)) { throw "Project not found: $project" }
if (-not [string]::IsNullOrWhiteSpace($SDKReferenceDirectoryRoot) -and
    -not (Test-Path -LiteralPath $SDKReferenceDirectoryRoot -PathType Container)) {
    throw "SDK reference root not found: $SDKReferenceDirectoryRoot"
}
foreach ($native in @(
    'Amugram\ARM\Release\Amugram.Native\Unigram.Native.winmd',
    'Amugram\ARM\Release\Amugram.Native\Unigram.Native.dll',
    'Amugram\ARM\Release\Amugram.Native.Media\Unigram.Native.Media.winmd',
    'Amugram\ARM\Release\Amugram.Native.Media\Unigram.Native.Media.dll',
    'Amugram\ARM\Release\Telegram.Native.Calls\Telegram.Native.Calls.dll',
    'Amugram\Telegram.Native.Calls\ARM\Release\Telegram.Native.Calls\Merged\Telegram.Native.Calls.winmd'
)) {
    if (-not (Test-Path -LiteralPath (Join-Path $repoRoot $native) -PathType Leaf)) {
        throw "Required ARM native artifact missing: $native"
    }
}
if ($PrepareOnly) {
    Write-Output "PASS: compatible sources from $baseline, MSBuild, project and native targets are available. No files changed."
    return
}

$backup = Join-Path $BackupRoot ([guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($backup) | Out-Null
$storeRuntimeManifest = $null
if ($StoreUpload) {
    if (!$PythonPath) {
        $launcher = Get-Command py -ErrorAction SilentlyContinue
        if (!$launcher) { throw 'StoreUpload requires Python 3 for packaged runtime verification. Supply -PythonPath.' }
        $pythonJson = & $launcher.Source -3 -c 'import json,sys; print(json.dumps(sys.executable))'
        if ($LASTEXITCODE -ne 0) { throw 'Could not locate Python 3 for Store verification.' }
        $PythonPath = $pythonJson | ConvertFrom-Json
    }
    if (!(Test-Path -LiteralPath $PythonPath -PathType Leaf)) { throw 'Store verification Python executable is missing.' }
    if ($VenetiumRuntimeManifest) {
        $storeRuntimeManifest = (Resolve-Path -LiteralPath $VenetiumRuntimeManifest).Path
    } else {
        # Local builds may supply just the staged runtime. Capture its hashes
        # before MSBuild so the final upload must contain exactly these bytes.
        $storeRuntimeManifest = Join-Path $backup 'runtime.sha256.json'
        $hashes = [ordered]@{}
        foreach ($name in @('venetium_engine.dll','venetium_engine.pak','icudtl.dat','snapshot_blob.bin','libEGL.dll','libGLESv2.dll')) {
            $hashes[$name] = (Get-FileHash -LiteralPath (Join-Path $VenetiumRuntimeDir $name) -Algorithm SHA256).Hash
        }
        $hashes | ConvertTo-Json | Set-Content -LiteralPath $storeRuntimeManifest -Encoding utf8
    }
    & (Join-Path $PSScriptRoot 'Test-MiniAppRuntimeStage.ps1') -RuntimeDirectory $VenetiumRuntimeDir -ManifestPath $storeRuntimeManifest
    [xml]$storeSourceManifest = [IO.File]::ReadAllText((Join-Path $projectDir 'Package.appxmanifest'))
    if ($storeSourceManifest.Package.Identity.Publisher -cne $storeCert.Subject) {
        throw 'Store manifest publisher must match the signing certificate subject. Restore the Store identity after local builds.'
    }
    $storeVersion = $storeSourceManifest.Package.Identity.Version
}
$entries = @()
for ($index = 0; $index -lt $relativeFiles.Count; $index++) {
    $relative = $relativeFiles[$index]
    $path = Join-Path $repoRoot ($relative.Replace('/', '\'))
    [IO.File]::WriteAllBytes((Join-Path $backup "$index.bak"), $originalBytes[$path])
    $entries += @{ Index = $index; Path = $relative; OriginalHash = $originalHashes[$path]; BuildHash = Get-SourceHash ($utf8.GetBytes($headText[$path])) }
}
@{ RepositoryRoot = $repoRoot; Files = $entries; LocalJitProbe = [bool]$LocalJitProbe } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $backup 'manifest.json') -Encoding utf8
Write-Output "Source recovery backup: $backup"

$intermediateRoot = Join-Path $repoRoot 'Amugram\Amugram\objAmugram\ARM\Release'
$staleXaml = Join-Path $intermediateRoot 'Views\Popups\StickerSetPopup.xaml'
foreach ($generatedPath in @(
    $staleXaml,
    (Join-Path $intermediateRoot 'Views\Popups\StickerSetPopup.xbf'),
    (Join-Path $intermediateRoot 'embed\Views\Popups\StickerSetPopup.xbf'),
    (Join-Path $intermediateRoot 'embed\Amugram\Views\Popups\StickerSetPopup.xbf')
)) {
    if (Test-Path -LiteralPath $generatedPath) { Remove-Item -LiteralPath $generatedPath -Force }
}
try {
    # Refuse to overwrite edits made while the backup was being prepared.
    foreach ($path in $originalBytes.Keys) {
        if ((Get-SourceHash ([IO.File]::ReadAllBytes($path))) -ne $originalHashes[$path]) {
            throw "Source changed before build. Backup retained at $backup. File: $path"
        }
    }
    foreach ($path in $headText.Keys) {
        # Do not rewrite sources already compatible with this build. They can
        # safely receive edits while MSBuild is running.
        if ((Get-SourceHash ($utf8.GetBytes($headText[$path]))) -ne $originalHashes[$path]) {
            [IO.File]::WriteAllText($path, $headText[$path], $utf8)
        }
    }
    Push-Location $projectDir
    try {
        $buildArgs = @(
            'Amugram.csproj',
            '/p:Configuration=Release',
            '/p:Platform=ARM',
            '/p:BuildProjectReferences=false',
            "/p:CustomAfterMicrosoftCommonTargets=$targets",
            '/p:GenerateAppxPackageOnBuild=true',
            '/p:AppxBundle=Always',
            '/p:AppxBundlePlatforms=arm',
            '/p:AppxPackageSigningEnabled=true',
            '/p:AppxGeneratePrisForPortableLibrariesEnabled=false',
            '/v:minimal',
            "/flp:logfile=$log;verbosity=normal"
        )
        if (-not [string]::IsNullOrWhiteSpace($SDKReferenceDirectoryRoot)) {
            $buildArgs += "/p:SDKReferenceDirectoryRoot=$SDKReferenceDirectoryRoot"
        }
        if ($UsePinnedPackageVersion -or $StoreUpload) { $buildArgs += '/p:AmugramUsePinnedPackageVersion=true' }
        if ($WindowsSdkVersion) { $buildArgs += "/p:WindowsTargetPlatformVersion=$WindowsSdkVersion" }
        if ($CompileOnly) {
            $buildArgs += '/t:Build'
            $buildArgs += '/p:GenerateAppxPackageOnBuild=false'
            $buildArgs += '/p:AmugramVenetiumCompileOnly=true'
        }
        if ($LocalLegacyIdentity) {
            $buildArgs += "/p:PackageCertificateThumbprint=$legacyThumbprint"
            $buildArgs += '/p:AmugramLocalLegacyIdentity=true'
        }
        if ($Diagnostics -and !$StoreUpload) { $buildArgs += '/p:AmugramDiagnosticsEnabled=true' }
        if ($TestOutputDirectory) {
            if ($StoreUpload) { throw 'TestOutputDirectory cannot be combined with StoreUpload.' }
            $testOutput = [IO.Path]::GetFullPath($TestOutputDirectory)
            [IO.Directory]::CreateDirectory($testOutput) | Out-Null
            $buildArgs += '/p:UapAppxPackageBuildMode=SideloadOnly'
            $buildArgs += '/p:AppxSymbolPackageEnabled=false'
            $buildArgs += ("/p:AppxPackageDir=" + $testOutput.TrimEnd([char[]]'\/') + '/')
            if ($StoreCertificateThumbprint) { $buildArgs += "/p:PackageCertificateThumbprint=$StoreCertificateThumbprint" }
        }
        if ($StoreUpload) {
            [IO.Directory]::CreateDirectory($storeOutput) | Out-Null
            $buildArgs += '/p:StoreUpload=true'
            $buildArgs += '/p:UapAppxPackageBuildMode=StoreUpload'
            $buildArgs += '/p:AmugramDiagnosticsEnabled=false'
            $buildArgs += "/p:PackageCertificateThumbprint=$StoreCertificateThumbprint"
            $buildArgs += ("/p:AppxPackageDir=" + $storeOutput.TrimEnd([char[]]'\/') + '/')
        }
        if ($VenetiumRuntimeDir) {
            $runtime = (Resolve-Path -LiteralPath $VenetiumRuntimeDir).Path
            foreach ($name in @('venetium_engine.dll','venetium_engine.pak','icudtl.dat')) {
                if (!(Test-Path -LiteralPath (Join-Path $runtime $name) -PathType Leaf)) { throw "Missing Venetium runtime file: $name" }
            }
            $native = Join-Path $repoRoot 'Amugram\Amugram.Native.Venetium\Amugram.Venetium.vcxproj'
            $nativeArgs = @($native, '/p:Configuration=Release', '/p:Platform=ARM')
            if ($StoreUpload) {
                $nativeArgs += '/p:StoreUpload=true'
                $nativeArgs += '/p:AmugramDiagnosticsEnabled=false'
            } elseif ($LocalJitlessProbe) {
                $nativeArgs += '/p:AmugramLocalJitlessProbe=true'
            } elseif ($Diagnostics) {
                $nativeArgs += '/p:AmugramDiagnosticsEnabled=true'
            }
            if ($WindowsSdkVersion) { $nativeArgs += "/p:WindowsTargetPlatformVersion=$WindowsSdkVersion" }
            & $msbuild @nativeArgs
            if ($LASTEXITCODE -ne 0) { throw 'Venetium native host build failed.' }
            $buildArgs += '/p:AmugramVenetiumEnabled=true'
            $buildArgs += "/p:AmugramVenetiumRuntimeDir=$runtime"
        }
        # Build the native runtime incrementally before packaging. The managed
        # build uses prebuilt native outputs with BuildProjectReferences=false.
        $nativeProject = Join-Path $repoRoot 'Amugram\Amugram.Native\Amugram.Native.vcxproj'
        $nativeSource = Join-Path $repoRoot 'Amugram\Amugram.Native\VideoAnimation.cpp'
        $nativeDll = Join-Path $repoRoot 'Amugram\ARM\Release\Amugram.Native\Unigram.Native.dll'
        $solutionDir = (Join-Path $repoRoot 'Amugram').Replace('\','/') + '/'
        if (!(Test-Path -LiteralPath $nativeProject -PathType Leaf)) { throw "Native project missing: $nativeProject" }
        if (!(Test-Path -LiteralPath $nativeSource -PathType Leaf)) { throw "Native source missing: $nativeSource" }
        $nativeArgs = @($nativeProject, '/t:Build', '/p:Configuration=Release', '/p:Platform=ARM', "/p:SolutionDir=$solutionDir", '/v:minimal')
        if ($WindowsSdkVersion) { $nativeArgs += "/p:WindowsTargetPlatformVersion=$WindowsSdkVersion" }
        if ($Diagnostics -and !$StoreUpload) { $nativeArgs += "/p:AmugramDiagnosticsEnabled=true" }
        if (!$UsePrebuiltNative) {
            & $msbuild @nativeArgs
            if ($LASTEXITCODE -ne 0) { throw 'ARM Unigram.Native build failed.' }
        }
        if (!(Test-Path -LiteralPath $nativeDll -PathType Leaf)) { throw "Native output missing: $nativeDll" }
        if (!$UsePrebuiltNative -and (Get-Item -LiteralPath $nativeSource).LastWriteTimeUtc -gt (Get-Item -LiteralPath $nativeDll).LastWriteTimeUtc) {
            throw 'Unigram.Native.dll is older than VideoAnimation.cpp after native build.'
        }
        & $msbuild @buildArgs
        $buildExit = $LASTEXITCODE
        if ($buildExit -eq 0 -and !$CompileOnly) {
            $compiledPopup = Get-Content -Raw -LiteralPath $staleXaml
            if ($compiledPopup -match 'HorizontalTextAlignment=') { throw "Compiled sticker popup XAML still contains unsupported HorizontalTextAlignment." }
            if ($compiledPopup -notmatch 'TextAlignment=') { throw "Compiled sticker popup XAML is missing TextAlignment." }
        }
    }
    finally { Pop-Location }
}
finally {
    # Restore only files still containing either our build input or the original.
    # A concurrent edit must survive, even when the build fails.
    $restoreConflicts = @()
    foreach ($entry in $entries) {
        $path = Join-Path $repoRoot $entry.Path
        try {
            $currentHash = Get-SourceHash ([IO.File]::ReadAllBytes($path))
            if ($currentHash -eq $entry.OriginalHash) { continue }
            if ($entry.OriginalHash -eq $entry.BuildHash) {
                # This source was never rewritten for the build. Preserve a
                # concurrent edit and verify its current bytes below.
                $originalHashes[$path] = $currentHash
                Write-Warning "Preserved concurrent edit to unchanged build source: $path"
                continue
            }
            if ($currentHash -ne $entry.BuildHash -and $entry.Path -eq $identityRelative) {
                $recovered = Resolve-LegacyManifestRecovery -Original $originalBytes[$path] -Current ([IO.File]::ReadAllBytes($path))
                [IO.File]::WriteAllBytes($path, $recovered)
                $originalHashes[$path] = Get-SourceHash $recovered
                continue
            }
            if ($currentHash -ne $entry.BuildHash) {
                $restoreConflicts += $path
                continue
            }
            [IO.File]::WriteAllBytes($path, $originalBytes[$path])
        }
        catch { $restoreConflicts += "$path ($($_.Exception.Message))" }
    }
    if ($restoreConflicts.Count) {
        throw "Source restoration needs manual review. Backup retained at $backup. Conflicts: $($restoreConflicts -join ', ')"
    }
}

foreach ($path in $originalBytes.Keys) {
    $restored = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([IO.File]::ReadAllBytes($path)))
    if ($restored -ne $originalHashes[$path]) { throw "Working source was not restored byte-for-byte: $path" }
}

if ($StoreUpload -and $buildExit -eq 0) {
    $uploads = @(Get-ChildItem -LiteralPath $storeOutput -Recurse -File -Filter '*.appxupload')
    if ($uploads.Count -ne 1) { throw "Expected one Store .appxupload, found $($uploads.Count) in $storeOutput" }
    & (Join-Path $PSScriptRoot 'Test-StoreUploadArtifact.ps1') -UploadPath $uploads[0].FullName -ExpectedThumbprint $StoreCertificateThumbprint -ExpectedVersion $storeVersion -MiniAppRuntimeManifest $storeRuntimeManifest -PythonPath $PythonPath
}

for ($index = 0; $index -lt $relativeFiles.Count; $index++) {
    [IO.File]::Delete((Join-Path $backup "$index.bak"))
}
[IO.File]::Delete((Join-Path $backup 'manifest.json'))
if ($StoreUpload -and !$VenetiumRuntimeManifest) { [IO.File]::Delete((Join-Path $backup 'runtime.sha256.json')) }
[IO.Directory]::Delete($backup, $false)

Write-Output "Restored all $($relativeFiles.Count) working sources byte-for-byte. MSBuild exit: $buildExit; log: $log"
exit $buildExit

