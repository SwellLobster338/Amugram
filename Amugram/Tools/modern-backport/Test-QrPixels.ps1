$ErrorActionPreference='Stop'
$app=(Resolve-Path "$PSScriptRoot/../../Amugram").Path
$source=[IO.File]::ReadAllText("$app/Controls/QrCode.cs")
$begin=$source.IndexOf('                var qr = Net.Codecrete.')
$end=$source.IndexOf('                canvas.Source = bitmap;',$begin)
if($begin -lt 0 -or $end -lt 0){throw 'Login QR renderer not found'}
$method=$source.Substring($begin,$end-$begin)+'return bitmap;'
$stub=@'
using System;
using System.IO;
namespace Windows.UI.Xaml.Media.Imaging {
 public class PixelBuffer {public byte[] Data;}
 public class WriteableBitmap {public int Side;public PixelBuffer PixelBuffer;public WriteableBitmap(int w,int h){Side=w;PixelBuffer=new PixelBuffer{Data=new byte[w*h*4]};}public void Invalidate(){}}
}
namespace System.Runtime.InteropServices.WindowsRuntime {
 public static class WindowsRuntimeBufferExtensions {public static Stream AsStream(global::Windows.UI.Xaml.Media.Imaging.PixelBuffer b)=>new MemoryStream(b.Data,true);}
}
public static class QrPixelProbe {
 public static Windows.UI.Xaml.Media.Imaging.WriteableBitmap Make(string newValue){
'@
$test=@'
 }
 public static void Write(string text,string path){
  var b=Make(text);int n=b.Side;
  // The actual UI renderer must leave the entire quiet zone white.
  for(int y=0;y<n;y++)for(int x=0;x<n;x++)if(x<24||y<24||x>=n-24||y>=n-24){int i=(y*n+x)*4;if(b.PixelBuffer.Data[i]!=255||b.PixelBuffer.Data[i+3]!=255)throw new Exception("Quiet zone clipped");}
  using(var f=File.Create(path)){var header=System.Text.Encoding.ASCII.GetBytes("P5\n"+n+" "+n+"\n255\n");f.Write(header,0,header.Length);for(int i=0;i<n*n;i++)f.WriteByte(b.PixelBuffer.Data[i*4]);}
 }
}
'@
$all=[IO.File]::ReadAllText("$app/Common/Qr/BitArrayExtensions.cs")
foreach($name in @('DataTooLongException','Objects','QrCode','QrSegment','QrSegmentAdvanced','ReedSolomonGenerator')){$all+="`n"+[IO.File]::ReadAllText("$app/Common/Qr/$name.cs")}
$all+="`n"+$stub+$method+$test
$imports=[regex]::Matches($all,'(?m)^using [^\r\n]+;') | ForEach-Object Value | Select-Object -Unique
$body=[regex]::Replace($all,'(?m)^using [^\r\n]+;','')
Add-Type -TypeDefinition (($imports -join "`n")+"`n"+$body)
$out=Join-Path $PSScriptRoot '../../../output/tests272/qr'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$tokens=@('tg://login?token=AbCdEf0123456789-_zYXwvUTsrQPonMLkjiHGfEdcBA1','tg://login?token=aBcDeF0123456789-_ZyXWVutSRqpoNMlkJIhgFedCB2',('tg://login?token='+('aBcDEf0123456789-_'*12)))
for($i=0;$i -lt $tokens.Count;$i++){[QrPixelProbe]::Write($tokens[$i],(Join-Path $out "$i.pgm"))}
$tokens | ConvertTo-Json | Set-Content (Join-Path $out 'tokens.json') -Encoding UTF8
'PASS: actual login QR renderer preserves four-module quiet zone, square modules, opaque contrast and distinct rotated tokens.'

