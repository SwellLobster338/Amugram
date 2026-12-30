$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..\..')
$sourcePath = Join-Path $repoRoot 'Amugram\Amugram\Controls\FfmpegDecoderDiagnostics.cs'
$projectPath = Join-Path $repoRoot 'Amugram\Amugram\Amugram.csproj'
$source = [IO.File]::ReadAllText($sourcePath)
[xml]$project = [IO.File]::ReadAllText($projectPath)
$ns = [Xml.XmlNamespaceManager]::new($project.NameTable)
$ns.AddNamespace('m', 'http://schemas.microsoft.com/developer/msbuild/2003')

if (-not $project.SelectSingleNode("/m:Project/m:ItemGroup/m:Compile[@Include='Controls\FfmpegDecoderDiagnostics.cs']", $ns)) {
    throw 'FfmpegDecoderDiagnostics.cs must be included in the explicit Amugram compile list.'
}
if (-not $source.Contains('public static string ProbeHevcDecoder()')) {
    throw 'The diagnostics helper must expose the bounded HEVC decoder probe.'
}
if (-not $source.Contains('[DllImport("avcodec-58.dll", EntryPoint = "avcodec_find_decoder_by_name", CallingConvention = CallingConvention.Cdecl)]') -or
    -not $source.Contains('[DllImport("avcodec-58.dll", EntryPoint = "avcodec_configuration", CallingConvention = CallingConvention.Cdecl)]')) {
    throw 'The probe must call the packaged FFmpeg decoder lookup and configuration exports.'
}
if (-not $source.Contains('avcodec_find_decoder_by_name("hevc")') -or
    -not $source.Contains('return Limit("HEVC probe failed: " + ex.GetType().Name, MaxStatusLength);')) {
    throw 'The probe must report decoder presence or only the managed exception type.'
}
if (-not $source.Contains('private const int MaxConfigurationBytes = 192;') -or
    -not $source.Contains('private const int MaxStatusLength = 320;') -or
    -not $source.Contains('Marshal.ReadByte(configuration, length)')) {
    throw 'The configuration string must be read with a byte bound and the final status must be length bounded.'
}
if ($source -match 'return\s+.*decoder\.ToString|return\s+.*configuration\.ToString|ex\.Message') {
    throw 'The probe must not expose raw pointers or native exception details.'
}

'PASS: FFmpeg diagnostics uses the packaged ARM exports and returns bounded decoder/configuration status without exposing pointers.'
