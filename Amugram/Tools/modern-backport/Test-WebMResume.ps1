$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'))
$start=$source.IndexOf('_ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low')
$open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$completion=$source.Substring($open,$end-$open)
$code=@"
using System;
class Canvas {public int Draws;public void Invalidate(){Draws++;}}
public class ResumeProbe {
 string _source="new.webm";bool AutoPlay,_shouldPlay,_subscribed;bool _playbackSuppressed=false;Canvas _canvas=new Canvas();
 void Subscribe(bool value){_subscribed=value;}
 void Ready(string source)$completion
 public static void Run(){
  var pending=new ResumeProbe {_shouldPlay=true};pending.Ready("new.webm");
  if(!pending._subscribed || pending._shouldPlay || pending._canvas.Draws!=1)throw new Exception("Pending Play lost when native decoder completed");
  var stale=new ResumeProbe {_shouldPlay=true};stale.Ready("old.webm");
  if(stale._subscribed || !stale._shouldPlay || stale._canvas.Draws!=0)throw new Exception("Old source completion changed the new player");
  var paused=new ResumeProbe();paused.Ready("new.webm");if(paused._subscribed)throw new Exception("Manual pause ignored");
  var auto=new ResumeProbe {AutoPlay=true};auto.Ready("new.webm");if(!auto._subscribed)throw new Exception("Autoplay not resumed");
 }
}
"@
Add-Type -TypeDefinition $code
[ResumeProbe]::Run()
'PASS: actual WebM completion resumes pending Play/autoplay, ignores stale source, preserves paused state.'
