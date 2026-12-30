$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/PlaybackService.cs'))
$begin=$source.IndexOf('        private string GuessMimeTypeByFileEnding(')
$end=$source.IndexOf('        private PlaybackItem GetPlaybackItem(',$begin)
$method=$source.Substring($begin,$end-$begin)
$stub=@'
using System;
public class Message{public object Content;}public class Audio{public string FileName;}public class MessageAudio{public Audio Audio=new Audio();}
public class AudioProbe{
'@
$test=@'
 public static void Run(){
  var p=new AudioProbe();
  foreach(var row in new[]{new string[]{"track.MP3",null,"audio/mpeg"},new[]{"track.m4a","application/octet-stream","audio/mp4"},new[]{"track.opus","audio/opus","audio/ogg"},new[]{"track.mp3","audio/mpeg","audio/mpeg"},new[]{null,null,""}}){
   var m=new Message{Content=new MessageAudio{Audio=new Audio{FileName=row[0]}}};if(p.GuessMimeTypeByFileEnding(m,row[1])!=row[2])throw new Exception("Wrong MIME for "+row[0]);
  }
 }
}
'@
Add-Type -TypeDefinition ($stub+$method+$test)
[AudioProbe]::Run()
'PASS: actual audio MIME selection handles missing metadata, uppercase MP3, mislabeled M4A, Opus/Ogg and null filenames.'
