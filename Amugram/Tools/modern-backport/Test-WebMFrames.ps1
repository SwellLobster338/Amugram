$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'))
function Extract-Method([string]$signature) {
    $start=$source.IndexOf($signature)
    if($start -lt 0){throw "Method not found: $signature"}
    $open=$source.IndexOf('{',$start)
    $depth=1;$end=$open+1
    while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
    return $source.Substring($start,$end-$start)
}
$invalidate=Extract-Method 'public void Invalidate()'
$beginFallback=Extract-Method 'private void BeginManagedFallbackDiagnostics(byte[] firstFrame)'
$recordFallback=Extract-Method 'private void RecordManagedFallbackFrame(byte[] pixels)'
$checksum=Extract-Method 'private static uint ComputeManagedFrameChecksum(byte[] pixels)'
$stub=@'
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace Windows.UI.Core {enum CoreDispatcherPriority {Low}}
class DispatcherStub {public Task RunAsync(Windows.UI.Core.CoreDispatcherPriority priority,Action action){action();return Task.CompletedTask;}}
class MediaTrace {public static string Last;public static int Writes;public static void Write(string stage,string detail){Last=detail;Writes++;}}
class Bitmap {public byte[] LastPixels;public int Writes;public byte[] GetPixelBytes(){return new byte[64];} public void SetPixelBytes(byte[] pixels){LastPixels=(byte[])pixels.Clone();Writes++;}}
class ManagedWebMDecoder {
 public int Calls;
 public byte[] Next(bool loop){Calls++;var pixels=new byte[64];for(var i=0;i<pixels.Length;i++)pixels[i]=(byte)(Calls+i);return pixels;}
}
class VideoAnimation {
 public int Calls,RequiredAttempts=7,Frames;public bool FirstWasPreview,Stalled;
 public int RenderSync(object bitmap,bool preview){Calls++;if(Calls==1)FirstWasPreview=preview;if(Stalled||Frames==0&&RequiredAttempts>(preview?50:6))return 0;Frames++;return 1;}
}
public class FrameProbe {
 int _rendering,_emptyFrames,_fallbackRequested,_activeNativeOperations;object _nativeLifetimeSync=new object();
 long _lastNativeFrameTimestamp;
 long _nativeStickerSampleTime; uint _nativeStickerSampleHash;
 bool _nativeStickerSampleComplete=false,_nativeStickerSecondSampleMatched=false;
 int _animationPixelWidth=200,_animationPixelHeight=200;
 bool UseStoryPlaybackCadence=>false;
 void RequestManagedOpenFallback(string source){}
 bool _hasRenderedFrame,_hideThumbnail,_subscribed=true,_shouldPlay,_playbackSuppressed=false,_isLoopingEnabled=true;
 Type _lastRenderErrorType;
 object _canvas=new object();Bitmap _bitmap=new Bitmap();VideoAnimation _animation=new VideoAnimation();
 ManagedWebMDecoder _managedDecoder=null;string _source="sample.webm";
 int _managedFallbackFrameCount,_managedFallbackProgressReported;uint _managedFallbackFirstChecksum;
 bool StoryMetricsEnabled=>false;
 Task LoadManagedDecoderAsync(string source){return Task.CompletedTask;}
 void RecordStoryFrameMetric(bool decodedFrame){}
 void RecordStoryRenderMetric(long started,long native,bool skipped){}
 void ExitNativeOperation(){_activeNativeOperations--;}
 string _lastDiagnostic;DispatcherStub Dispatcher=new DispatcherStub();
 void Subscribe(bool value){_subscribed=value;}
'@
$checks=@'
 public static void Run(){
  var player=new FrameProbe();player.Invalidate();player.Invalidate();
  if(!player._hasRenderedFrame||!player._hideThumbnail||!player._animation.FirstWasPreview||player._animation.Frames!=2||!player._subscribed)throw new Exception("Delayed first frame was not decoded and played");
  player._animation.Stalled=true;player._lastNativeFrameTimestamp=Stopwatch.GetTimestamp()-3*Stopwatch.Frequency;
  player.Invalidate();
  if(player._subscribed||player._fallbackRequested!=1)throw new Exception("Stalled looping WebM did not switch to fallback");
  var broken=new FrameProbe {_animation=new VideoAnimation {RequiredAttempts=60}};
  for(int i=0;i<3;i++)broken.Invalidate();
  if(broken._subscribed||broken._hasRenderedFrame||broken._hideThumbnail||broken._lastDiagnostic!="WEBM:NO_FRAMES"||broken._rendering!=0)throw new Exception("Unsupported file kept polling or hid thumbnail");

  MediaTrace.Last=null;MediaTrace.Writes=0;
  var managed=new FrameProbe {_managedDecoder=new ManagedWebMDecoder()};
  var first=managed._managedDecoder.Next(true);
  managed.BeginManagedFallbackDiagnostics(first);
  managed._bitmap.SetPixelBytes(first);
  for(int i=0;i<8;i++)managed.Invalidate();
  if(MediaTrace.Last!=null)throw new Exception("Fallback progress logged before ten frames");
  managed.Invalidate();
  if(managed._managedDecoder.Calls!=10||managed._bitmap.Writes!=10||MediaTrace.Last==null||MediaTrace.Last.IndexOf("state=WEBM:FALLBACK_ADVANCED,frames=10,changed=true",StringComparison.Ordinal)<0)throw new Exception("Managed fallback did not advance through distinct frames or report progress");
  var writes=MediaTrace.Writes;
  managed.Invalidate();
  if(MediaTrace.Writes!=writes)throw new Exception("Managed fallback progress diagnostic was not bounded");
 }
}
'@
Add-Type -TypeDefinition ($stub+$beginFallback+$recordFallback+$checksum+$invalidate+$checks)
[FrameProbe]::Run()
$animationSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'))
if (-not $animationSource.Contains('managed.Next(_isLoopingEnabled)')) { throw 'AnimationView does not request the next managed frame on each playback tick.' }
$decoderSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/ManagedWebMDecoder.cs'))
if (-not ($decoderSource.Contains('if (_index == _packets.Count)') -and $decoderSource.Contains('if (!loop) return null;') -and $decoderSource.Contains('_index = 0; avcodec_flush_buffers(_codec);'))) { throw 'Managed decoder does not rewind packet decoding for looping stickers.' }
if (-not $decoderSource.Contains('var packet = _packets[_index++]')) { throw 'Managed decoder does not advance through packets.' }
[xml]$xaml=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml'))
$rich=$xaml.SelectSingleNode('//*[local-name()="RichTextBlock" and @*[local-name()="Name"]="BriefRichInfo"]')
if($rich.IsTextSelectionEnabled -ne 'False' -or $rich.IsHitTestVisible -ne 'False'){throw 'Chat preview still intercepts touch/selection'}
'PASS: managed WebM tick requests successive frames; decoder advances packets and rewinds at loop boundary; fallback frame checksum confirms changed output after ten ticks; native first-frame and no-frame behavior stay covered.'
