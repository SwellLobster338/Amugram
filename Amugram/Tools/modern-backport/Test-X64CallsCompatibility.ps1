#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../../Telegram.Native.Calls/Telegram.Native.Calls.vcxproj'
[xml]$xml = Get-Content -LiteralPath $project -Raw
$ns = [Xml.XmlNamespaceManager]::new($xml.NameTable)
$ns.AddNamespace('m','http://schemas.microsoft.com/developer/msbuild/2003')
$defs = $xml.SelectSingleNode("//m:ItemDefinitionGroup[not(@Condition)]/m:ClCompile/m:PreprocessorDefinitions", $ns).InnerText
$desktop = $xml.SelectSingleNode("//m:PropertyGroup[contains(@Condition,'x64')]/m:AmugramX64CallDefinitions", $ns)
if (!$desktop -or $desktop.InnerText -notmatch 'TGCALLS_W10M_CAMERA_ONLY=1' -or $desktop.InnerText -notmatch 'USE_RNNOISE=0' -or $defs -notmatch '\$\(AmugramX64CallDefinitions\)' -or $defs -match 'USE_RNNOISE=0|TGCALLS_W10M_CAMERA_ONLY=1') { throw 'Desktop definitions must be isolated.' }
$include = $xml.SelectSingleNode("//m:PropertyGroup[contains(@Condition,'x64')]/m:AmugramX64FfmpegIncludes", $ns)
if (!$include -or $include.InnerText -notmatch 'ffmpeg') { throw 'x64 FFmpeg include missing.' }
$screen = $xml.SelectSingleNode("//m:ClCompile[contains(@Include,'UwpScreenCapturer.cpp')]", $ns)
if (!$screen -or $screen.SelectSingleNode("m:ExcludedFromBuild", $ns).GetAttribute("Condition") -notmatch "Platform.*x64") { throw 'Unused UWP capturer must be excluded for x64.' }
Write-Output 'PASS: x64 Calls compatibility definitions are isolated from ARM.'
