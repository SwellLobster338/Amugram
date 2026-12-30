#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$FfmpegSource,
    [Parameter(Mandatory)][string]$ZlibSource,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$VisualStudioRoot,
    [Parameter(Mandatory)][string]$BashPath,
    [Parameter(Mandatory)][string]$MakeDirectory,
    [ValidateRange(1,32)][int]$Jobs = 8
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $FfmpegSource).Path
$zlib = (Resolve-Path -LiteralPath $ZlibSource).Path
$out = [IO.Path]::GetFullPath($OutputDirectory)
$vcvars = Join-Path $VisualStudioRoot 'VC/Auxiliary/Build/vcvarsall.bat'
foreach ($file in @((Join-Path $source 'configure'),(Join-Path $source 'RELEASE'),(Join-Path $zlib 'chromeconf.h'),$vcvars,$BashPath,(Join-Path $MakeDirectory 'make.exe'))) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing $file" }
}
if ((Get-Content (Join-Path $source 'RELEASE') -Raw).Trim() -ne '4.1') { throw 'FFmpeg 4.1 is required.' }
if (Test-Path -LiteralPath $out) { throw 'Output must be new.' }
New-Item -ItemType Directory -Path $out | Out-Null
$env:AMUGRAM_FFMPEG_SRC = $source
$env:AMUGRAM_MEDIA_OUT = $out
$env:AMUGRAM_MAKE_DIR = (Resolve-Path $MakeDirectory).Path
$env:AMUGRAM_MEDIA_JOBS = "$Jobs"
$sh = @(
    '#!/usr/bin/env bash',
    'set -e',
    'export PATH="$(cygpath -u "$AMUGRAM_MAKE_DIR"):/usr/bin:$PATH"',
    'cd "$(cygpath -u "$AMUGRAM_MEDIA_OUT")"',
    '"$(cygpath -u "$AMUGRAM_FFMPEG_SRC")/configure" --toolchain=msvc --target-os=win64 --arch=x86_64 --disable-shared --enable-static --disable-programs --disable-doc --disable-network --disable-autodetect --disable-asm --disable-everything --enable-demuxer=ogg,matroska,mov,mpegts --enable-decoder=opus,vorbis,aac,h264,vp8,vp9 --enable-parser=opus,vorbis,aac,h264,vp8,vp9 --enable-protocol=file',
    'make -j "$AMUGRAM_MEDIA_JOBS"',
    'for name in avcodec avformat avutil swscale swresample; do cp "lib$name/lib$name.a" "$name.lib"; done'
) -join "`n"
[IO.File]::WriteAllText((Join-Path $out 'build.sh'),$sh + "`n",[Text.UTF8Encoding]::new($false))
$cmd = @"
@echo off
call "$vcvars" x64
if errorlevel 1 exit /b 1
"$BashPath" "$(Join-Path $out 'build.sh')"
exit /b %errorlevel%
"@
[IO.File]::WriteAllText((Join-Path $out 'build.cmd'),$cmd,[Text.Encoding]::ASCII)
& cmd.exe /c (Join-Path $out 'build.cmd')
if ($LASTEXITCODE) { throw 'FFmpeg build failed.' }
$zcmd = @(
    '@echo off',
    "call `"$vcvars`" x64",
    'if errorlevel 1 exit /b 1',
    "cd /d `"$out`"",
    "set `"Z=$zlib`"",
    'cl /nologo /c /O2 /MD /D_CRT_SECURE_NO_WARNINGS /I"%Z%" "%Z%\adler32.c" "%Z%\compress.c" "%Z%\crc32.c" "%Z%\deflate.c" "%Z%\gzclose.c" "%Z%\gzlib.c" "%Z%\gzread.c" "%Z%\gzwrite.c" "%Z%\infback.c" "%Z%\inffast.c" "%Z%\inflate.c" "%Z%\inftrees.c" "%Z%\trees.c" "%Z%\uncompr.c" "%Z%\zutil.c"',
    'if errorlevel 1 exit /b 1',
    'lib /nologo /out:chromium-zlib.lib adler32.obj compress.obj crc32.obj deflate.obj gzclose.obj gzlib.obj gzread.obj gzwrite.obj infback.obj inffast.obj inflate.obj inftrees.obj trees.obj uncompr.obj zutil.obj',
    'exit /b %errorlevel%'
) -join "`r`n"
[IO.File]::WriteAllText((Join-Path $out 'zlib.cmd'),$zcmd,[Text.Encoding]::ASCII)
& cmd.exe /c (Join-Path $out 'zlib.cmd')
if ($LASTEXITCODE) { throw 'zlib build failed.' }
$files = @('avcodec','avformat','avutil','swscale','swresample','chromium-zlib') | ForEach-Object {
    $file = Join-Path $out "$_.lib"
    if (!(Test-Path -LiteralPath $file)) { throw "Missing $file" }
    [pscustomobject]@{ Name=[IO.Path]::GetFileName($file); SHA256=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
}
$files | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $out 'media-inputs-x64.json') -Encoding utf8
