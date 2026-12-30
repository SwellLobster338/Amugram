$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/PlaybackService.cs'))
$start=$source.IndexOf('        public void Enqueue(IList<Message> messages, Message selected)')
$end=$source.IndexOf('        public void Enqueue(Message message)', $start)
$method=$source.Substring($start,$end-$start)
$start=$source.IndexOf('    public class PlaybackItem')
$item=$source.Substring($start).TrimEnd()
$item=$item.Substring(0,$item.LastIndexOf('}'))
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using Windows.Media.Core;using Telegram.Td.Api;
namespace Windows.Media.Core{public class MediaSource:IDisposable{public bool Disposed;public void Dispose(){Disposed=true;}}}
namespace Telegram.Td.Api{public class File{public int Id;}public class Audio{public File AudioValue;}public class MessageAudio{public Audio Audio;}public class Message{public long Id,ChatId;public object Content;public bool UpdateFile(File f){return true;}}}
public static class ApiInfo{public static bool IsMediaSupported=true;}
public class Player{public MediaSource Source;public int Plays;public void Play(){Plays++;}}
public class QueueHarness{
 private readonly ProfileAudioQueuePaging _profileAudioQueuePaging=new ProfileAudioQueuePaging();public List<PlaybackItem> _items;public Player _mediaPlayer=new Player();public bool _isReversed;public int Opens,Disposes,Notifications;
 public event EventHandler PlaylistChanged;
 public QueueHarness(){PlaylistChanged+=(s,e)=>Notifications++;}
 public void Dispose(){_profileAudioQueuePaging.Invalidate();Disposes++;if(_items!=null)foreach(var item in _items)item.ReleaseSource();_items=null;}
 public void UpdateTransport(){}
 public PlaybackItem GetPlaybackItem(Message m){return new PlaybackItem(()=>{Opens++;return new MediaSource();}){Message=m};}
'@
$tests=@'
}
public static class PlaybackTests{public static void Run(){
 int creates=0;var item=new PlaybackItem(()=>{creates++;return new MediaSource();});
 if(creates!=0)throw new Exception("Eager source creation");var source=item.Source;if(creates!=1||!ReferenceEquals(source,item.Source))throw new Exception("Source recreated");
 item.ReleaseSource();if(!source.Disposed||item.Source!=null||creates!=1)throw new Exception("Disposed source reopened");
 var a=new Message{Id=-1,ChatId=0,Content=new MessageAudio{Audio=new Audio{AudioValue=new File{Id=1}}}};
 var b=new Message{Id=-2,ChatId=0,Content=new MessageAudio{Audio=new Audio{AudioValue=new File{Id=2}}}};
 var input=new List<Message>{a,null,b,a,new Message{Id=9,Content=new object()}};
 var h=new QueueHarness();h.Enqueue(input,a);if(h._items.Count!=2||h.Opens!=1||h._mediaPlayer.Plays!=1||h.Notifications!=1)throw new Exception("Queue filtering, deduplication or laziness failed");
 input.Clear();if(h._items.Count!=2)throw new Exception("Caller mutation changed playlist");
 var next=h._items[1].Source;if(h.Opens!=2)throw new Exception("Next track unavailable");
 h.Enqueue(new List<Message>{b},a);if(h.Disposes!=1||h._items.Count!=2)throw new Exception("Invalid selection destroyed current playback");
 h.Enqueue(new List<Message>{b},b);if(!next.Disposed||h._items.Count!=1||h.Opens!=3||h.Notifications!=2)throw new Exception("Queue replacement leaked media source");
}}
'@
Add-Type -TypeDefinition ($stub+$method+$tests+$item)
[PlaybackTests]::Run()
'PASS: actual playlist entry point snapshots/deduplicates tracks, opens only selected media, preserves queue on invalid selection, and disposes replaced sources without reopening them.'
