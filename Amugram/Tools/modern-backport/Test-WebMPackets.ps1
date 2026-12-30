param(
    [string]$InputPath = 'C:/Users/Артём/Downloads/sticker.webm',
    [string]$OutputPath
)

$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/ManagedWebMDecoder.cs'))
$probe=@'
namespace Amugram.Common {
 public static class PacketProbe {
  public static int Dump(string input,string output){
   var data=System.IO.File.ReadAllBytes(input);var packets=ManagedWebMDecoder.ReadPackets(data);
   using(var stream=System.IO.File.Create(output))using(var writer=new System.IO.BinaryWriter(stream)){
    writer.Write(System.Text.Encoding.ASCII.GetBytes("DKIF"));writer.Write((ushort)0);writer.Write((ushort)32);
    writer.Write(System.Text.Encoding.ASCII.GetBytes("VP90"));writer.Write((ushort)512);writer.Write((ushort)512);
    writer.Write(30u);writer.Write(1u);writer.Write((uint)packets.Count);writer.Write(0u);
    for(int i=0;i<packets.Count;i++){var p=packets[i];writer.Write((uint)p.Length);writer.Write((ulong)i);writer.Write(data,p.Offset,p.Length);}
   }
   bool rejected=false;try{ManagedWebMDecoder.ReadPackets(new byte[]{0});}catch(System.IO.InvalidDataException){rejected=true;}
   if(!rejected)throw new System.Exception("Malformed EBML accepted");
   return packets.Count;
  }
 }
}
'@
Add-Type -TypeDefinition ($source+$probe)
if([string]::IsNullOrWhiteSpace($OutputPath)){$OutputPath=Join-Path $PSScriptRoot '../../_chat_archives/sticker-packets.ivf'}
if(-not (Test-Path -LiteralPath $InputPath)){throw "WebM sticker fixture not found: $InputPath"}
$outputDirectory=Split-Path -Parent $OutputPath
if($outputDirectory){[IO.Directory]::CreateDirectory($outputDirectory) | Out-Null}
$count=[Amugram.Common.PacketProbe]::Dump($InputPath,$OutputPath)
if($count -le 0){throw 'No VP9 packets extracted from the sticker'}
$ffmpeg=Join-Path $PSScriptRoot '../../_chat_archives/video-tools/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe'
$diagnostics=& $ffmpeg -hide_banner -i $OutputPath -f null - 2>&1
if($LASTEXITCODE -ne 0){throw ($diagnostics -join "`n")}
$frameMatch=[regex]::Match(($diagnostics -join "`n"),'frame=\s*(\d+)')
if(-not $frameMatch.Success -or [int]$frameMatch.Groups[1].Value -ne $count){throw "Expected $count decoded frames; FFmpeg output: $($diagnostics -join "`n")"}
"PASS: actual managed WebM parser extracts $count VP9 packets from the sticker; all $count decoded with FFmpeg; malformed EBML rejected."
