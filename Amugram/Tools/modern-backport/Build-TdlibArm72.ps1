#requires -Version 7.2
param(
    [Parameter(Mandatory)][string]$SourceDirectory,
    [Parameter(Mandatory)][string]$BuildDirectory,
    [Parameter(Mandatory)][string]$VcpkgDirectory,
    [string]$CMake = 'cmake',
    [switch]$ConfigureOnly
)
$ErrorActionPreference = 'Stop'
$revision = '13dc0eb1222c037858df722cb0141ec436bb23b2'
$source = (Resolve-Path -LiteralPath $SourceDirectory).Path
$vcpkg = (Resolve-Path -LiteralPath $VcpkgDirectory).Path
$vcpkgRevision = '5ddd7f02689b7c5aab78711d77f61db5d2e5e79c'
$actualVcpkg = (& git -C $vcpkg rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $actualVcpkg -ne $vcpkgRevision) { throw "Expected vcpkg revision $vcpkgRevision, got $actualVcpkg" }
$actual = (& git -C $source rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $actual -ne $revision) { throw "Expected TDLib revision $revision, got $actual" }
& git -C $source diff --quiet HEAD --
if ($LASTEXITCODE -ne 0) { throw 'TDLib source has tracked changes.' }
$toolchain = Join-Path $vcpkg 'scripts/buildsystems/vcpkg.cmake'
if (!(Test-Path -LiteralPath $toolchain)) { throw 'Missing vcpkg toolchain.' }
if (!(Test-Path -LiteralPath (Join-Path $vcpkg 'installed/arm-uwp'))) { throw 'Install arm-uwp dependencies first.' }
& $CMake -S $source -B $BuildDirectory -G 'Visual Studio 17 2022' -A ARM `
    -T 'v143,host=x64' -DCMAKE_SYSTEM_NAME=WindowsStore -DCMAKE_SYSTEM_VERSION=10.0.18362.0 `
    -DCMAKE_VS_WINDOWS_TARGET_PLATFORM_VERSION=10.0.18362.0 `
    "-DCMAKE_TOOLCHAIN_FILE=$toolchain" -DVCPKG_TARGET_TRIPLET=arm-uwp -DVCPKG_MANIFEST_MODE=OFF
if ($LASTEXITCODE -ne 0) { throw 'TDLib configure failed.' }
if ($ConfigureOnly) { return }
& $CMake --build $BuildDirectory --config Release --target tddotnet
if ($LASTEXITCODE -ne 0) { throw 'TDLib build failed.' }
