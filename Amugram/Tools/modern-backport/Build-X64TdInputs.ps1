#requires -Version 7.2
[CmdletBinding()]
param(
  [Parameter(Mandatory)][string]$TdSource,
  [Parameter(Mandatory)][string]$OpenSslArchive,
  [Parameter(Mandatory)][string]$ZlibArchive,
  [Parameter(Mandatory)][string]$CMakePath,
  [Parameter(Mandatory)][string]$VisualStudioRoot,
  [Parameter(Mandatory)][string]$MsvcStoreLibDirectory,
  [Parameter(Mandatory)][string]$PerlPath,
  [Parameter(Mandatory)][string]$JomPath,
  [Parameter(Mandatory)][string]$WorkDirectory,
  [Parameter(Mandatory)][string]$OutputDirectory,
  [ValidateRange(1,32)][int]$Jobs=4,
  [switch]$PrepareOnly
)
$ErrorActionPreference='Stop'
function Invoke-Checked([string]$Executable, [string[]]$Arguments) {
  & $Executable @Arguments
  if ($LASTEXITCODE -ne 0) { throw "Command failed ($LASTEXITCODE): $Executable" }
}
$assets=Join-Path $PSScriptRoot 'td-x64-producer'
$validator=Join-Path $PSScriptRoot 'Test-X64TdInputs.ps1'
if (!(Test-Path -LiteralPath $validator)) { throw 'TD validator missing.' }
& $validator -CheckAssetsOnly
$openHash='D9611F393E37577CCA05004531388D3E0EBBF714894CAB9F95F4903909CD4F45C214FAAB664C0CBC3AD3CCA309D500B9E6D0ECBF9A0A0588D1677DC6B047F9E0'
$zHash='73FD3FFF4ADECCD4894084C15DDAC89890CD10EF105DD5E1835E1E9BBB6A49FF229713BD197D203EDFA17C2727700FCE65A2A235F07568212D820DCA88B528AE'
foreach($pair in @(@($OpenSslArchive,$openHash),@($ZlibArchive,$zHash))) {
  if ((Get-FileHash -LiteralPath $pair[0] -Algorithm SHA512).Hash -ne $pair[1]) { throw "Archive hash mismatch: $($pair[0])" }
}
foreach($p in $WorkDirectory,$OutputDirectory) { if(Test-Path -LiteralPath $p) { throw "Directory must be new: $p" } }
foreach($p in $CMakePath,$PerlPath,$JomPath,(Join-Path $VisualStudioRoot 'VC/Auxiliary/Build/vcvarsall.bat'),(Join-Path $MsvcStoreLibDirectory 'vcruntime.lib')) {
  if (!(Test-Path -LiteralPath $p -PathType Leaf)) { throw "Missing tool: $p" }
}
$work=[IO.Path]::GetFullPath($WorkDirectory)
$out=[IO.Path]::GetFullPath($OutputDirectory)
$td=Join-Path $work 'td'
$media=Join-Path $work 'media'
New-Item -ItemType Directory -Path $work | Out-Null
$src=(Resolve-Path -LiteralPath $TdSource).Path
Invoke-Checked git @('-c',"safe.directory=$src",'clone','--no-checkout','--no-hardlinks',$src,$td)
Invoke-Checked git @('-C',$td,'checkout','--detach','bc9c263e2bfee06aaab41e82db51a103376030bc')
Invoke-Checked git @('-C',$td,'apply','--whitespace=nowarn',(Join-Path $assets 'td-x64.patch'))
$mime=Join-Path $td 'tdutils/generate/auto'
New-Item -ItemType Directory -Force -Path $mime | Out-Null
Copy-Item -LiteralPath (Join-Path $assets 'mime/extension_to_mime_type.cpp'),(Join-Path $assets 'mime/mime_type_to_extension.cpp') -Destination $mime
Invoke-Checked tar @('-xzf',$OpenSslArchive,'-C',$work)
Invoke-Checked tar @('-xzf',$ZlibArchive,'-C',$work)
$openssl=Join-Path $work 'openssl-1.1.1l'
$zlib=Join-Path $work 'zlib-1.2.11'
function Apply-PinnedPatch([string]$Directory,[string]$Patch) {
  $normalized=Join-Path $work ('normalized-'+(Split-Path $Patch -Leaf))
  [IO.File]::WriteAllText($normalized,([IO.File]::ReadAllText($Patch).Replace("`r`n","`n")),[Text.UTF8Encoding]::new($false))
  Push-Location $Directory
  try { Invoke-Checked git @('apply','--no-index','--whitespace=nowarn',$normalized) } finally { Pop-Location }
}
Apply-PinnedPatch $openssl (Join-Path $assets 'patches/EnableUWPSupport.patch')
foreach($patch in 'cmake_dont_build_more_than_needed.patch','0001-Prevent-invalid-inclusions-when-HAVE_-is-set-to-0.patch','add_debug_postfix_on_mingw.patch','0002-android-build-mingw.patch') {
  Apply-PinnedPatch $zlib (Join-Path $assets "patches/$patch")
}
if (Test-Path -LiteralPath (Join-Path $zlib 'zconf.h')) { Remove-Item -LiteralPath (Join-Path $zlib 'zconf.h') }
if ($PrepareOnly) { 'PASS: pinned TD sources prepared.'; return }
$native=Join-Path $work 'td-native'
$uwp=Join-Path $work 'td-uwp'
$zb=Join-Path $work 'zlib-build'
$include=Join-Path $work 'store-project.cmake'
[IO.File]::WriteAllText($include,'set(CMAKE_SYSTEM_NAME WindowsStore)',[Text.UTF8Encoding]::new($false))
$common=@('-A','x64,version=10.0.18362.0',"-DCMAKE_GENERATOR_INSTANCE=$VisualStudioRoot",'-DCMAKE_VS_GLOBALS=ApplicationType=Windows Store;ApplicationTypeRevision=10.0;WindowsTargetPlatformVersion=10.0.18362.0;WindowsTargetPlatformMinVersion=10.0.18362.0')
$storeFlags=('-DCMAKE_SHARED_LINKER_FLAGS=/LIBPATH:"'+$MsvcStoreLibDirectory+'"')
Invoke-Checked $CMakePath (@('-S',$zlib,'-B',$zb)+$common+@('-DBUILD_SHARED_LIBS=ON','-DSKIP_INSTALL_FILES=ON','-DSKIP_BUILD_EXAMPLES=ON',"-DCMAKE_INSTALL_PREFIX=$media",'-DCMAKE_C_STANDARD_LIBRARIES=WindowsApp.lib',$storeFlags))
Invoke-Checked $CMakePath @('--build',$zb,'--config','Release','--target','install','--parallel',"$Jobs")
$cmd=Join-Path $work 'openssl-build.cmd'
$cmdLines=@(
  '@echo off',
  'call "%TD_VSROOT%\VC\Auxiliary\Build\vcvarsall.bat" x64 uwp 10.0.18362.0',
  'if errorlevel 1 exit /b 1',
  'cd /d "%TD_OPENSSL%"',
  '"%TD_PERL%" Configure enable-static-engine enable-capieng no-unit-test no-ssl2 no-asm no-uplink no-tests -utf-8 shared VC-WIN64A-UWP "--prefix=%TD_MEDIA%" "--openssldir=%TD_MEDIA%" -FS',
  'if errorlevel 1 exit /b 1',
  '"%TD_JOM%" -j %TD_JOBS% -f makefile build_libs',
  'if errorlevel 1 exit /b 1',
  'nmake -f makefile install_dev',
  'exit /b %errorlevel%'
)
$cmdLines | Set-Content -LiteralPath $cmd -Encoding ascii
$envNames=@('TD_VSROOT','TD_OPENSSL','TD_PERL','TD_JOM','TD_MEDIA','TD_JOBS','PATH')
$old=@{}; foreach($n in $envNames){$old[$n]=[Environment]::GetEnvironmentVariable($n,'Process')}
try {
  $env:TD_VSROOT=$VisualStudioRoot; $env:TD_OPENSSL=$openssl; $env:TD_PERL=$PerlPath; $env:TD_JOM=$JomPath; $env:TD_MEDIA=$media; $env:TD_JOBS="$Jobs"
  $env:PATH=(Split-Path $PerlPath -Parent)+';'+(Split-Path $JomPath -Parent)+';'+$env:PATH
  Invoke-Checked cmd.exe @('/d','/c',$cmd)
} finally { foreach($n in $envNames){[Environment]::SetEnvironmentVariable($n,$old[$n],'Process')} }
Invoke-Checked $CMakePath @('-S',$td,'-B',$native,'-A','Win32',"-DCMAKE_GENERATOR_INSTANCE=$VisualStudioRoot",'-DTD_GENERATE_SOURCE_FILES=ON','-DTD_ENABLE_DOTNET=CX')
Invoke-Checked $CMakePath @('--build',$native,'--config','Release','--target','prepare_cross_compiling','--parallel',"$Jobs")
Invoke-Checked $CMakePath (@('-S',$td,'-B',$uwp)+$common+@("-DCMAKE_PROJECT_INCLUDE=$include",'-DTD_ENABLE_DOTNET=CX',"-DOPENSSL_ROOT_DIR=$media","-DOPENSSL_CRYPTO_LIBRARY=$media/lib/libcrypto.lib","-DOPENSSL_SSL_LIBRARY=$media/lib/libssl.lib","-DZLIB_LIBRARY=$media/lib/zlib.lib","-DZLIB_INCLUDE_DIR=$media/include",'-DCMAKE_CXX_STANDARD_LIBRARIES=WindowsApp.lib',$storeFlags))
Invoke-Checked $CMakePath @('--build',$uwp,'--config','RelWithDebInfo','--target','tddotnet','--parallel',"$Jobs")
New-Item -ItemType Directory -Path $out | Out-Null
foreach($name in 'Telegram.Td.dll','Telegram.Td.winmd','Telegram.Td.pri') { Copy-Item -LiteralPath (Join-Path $uwp "RelWithDebInfo/$name") -Destination $out }
foreach($name in 'libcrypto-1_1-x64.dll','libssl-1_1-x64.dll','zlib1.dll') { Copy-Item -LiteralPath (Join-Path $media "bin/$name") -Destination $out }
& $validator -InputDirectory $out -Create
& $validator -InputDirectory $out
