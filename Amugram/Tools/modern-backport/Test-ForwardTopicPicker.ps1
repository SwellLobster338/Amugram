$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ForwardTopicPicker.cs'))
$stub=@'
using System;using System.Linq;using System.Threading.Tasks;using System.Collections.Generic;
namespace Telegram.Td.Api{
 public class BaseObject{}public class Error:BaseObject{public string Message;}public class Chat{public long Id;public string Title="Forum";public object Type;}public class ChatTypeSupergroup{public long SupergroupId;}
 public class Supergroup:BaseObject{public bool IsForum;}public class GetSupergroup{public long Id;public GetSupergroup(long id){Id=id;}}
 public class MessageTopic{}public class MessageTopicForum:MessageTopic{public int Id;public MessageTopicForum(int id){Id=id;}}
 public class ForumTopicInfo{public int ForumTopicId;public string Name="Topic";}public class ForumTopic{public ForumTopicInfo Info;}public class ForumTopics:BaseObject{public List<ForumTopic> Topics=new List<ForumTopic>();public int NextOffsetDate,NextOffsetForumTopicId;public long NextOffsetMessageId;}
 public class GetForumTopics{public long ChatId,IconCustomEmojiId;public string Query;public bool ExcludeOpen,ExcludeClosed;public int OffsetDate,OffsetForumTopicId,Limit;public long OffsetMessageId;public GetForumTopics(long c,string q,long icon,bool excludeOpen,bool excludeClosed,int d,long m,int t,int l){ChatId=c;Query=q;IconCustomEmojiId=icon;ExcludeOpen=excludeOpen;ExcludeClosed=excludeClosed;OffsetDate=d;OffsetMessageId=m;OffsetForumTopicId=t;Limit=l;}}
}
namespace Windows.UI.Xaml{public enum Visibility{Visible,Collapsed}public enum HorizontalAlignment{Stretch}public class DispatcherTimer{public TimeSpan Interval;public event EventHandler<object> Tick;public void Start(){}public void Stop(){}public void Fire()=>Tick?.Invoke(this,null);}}
namespace Windows.UI.Xaml.Controls{
 public enum TextWrapping{Wrap}public enum ListViewSelectionMode{Single}public enum ContentDialogResult{None,Primary,Secondary}
 public class StackPanel{public List<object> Children=new List<object>();}
 public class TextBox{public string PlaceholderText,Text;public event EventHandler<object> TextChanged;public void Fire()=>TextChanged?.Invoke(this,null);}
 public class TextBlock{public TextWrapping TextWrapping;public string Text;}
 public class Button{public object Content;public bool IsEnabled;public Windows.UI.Xaml.Visibility Visibility;public Windows.UI.Xaml.HorizontalAlignment HorizontalAlignment;public event EventHandler<object> Click;public void Fire()=>Click?.Invoke(this,null);}
 public class ListView{public ListViewSelectionMode SelectionMode;public double MaxHeight,MinHeight;public string DisplayMemberPath;public List<object> Items=new List<object>();private object selected;public object SelectedItem{get=>selected;set{selected=value;SelectionChanged?.Invoke(this,null);}}public event EventHandler<object> SelectionChanged;}
}
namespace Amugram.Common{}
namespace Amugram.Controls{public class ContentPopup{public string Title,PrimaryButtonText,SecondaryButtonText;public bool IsPrimaryButtonEnabled;public object Content;public event EventHandler<object> Opened,Closed;public static Func<ContentPopup,Windows.UI.Xaml.Controls.ContentDialogResult> Choose;public Task<Windows.UI.Xaml.Controls.ContentDialogResult> ShowQueuedAsync(){Opened?.Invoke(this,null);var r=Choose(this);Closed?.Invoke(this,null);return Task.FromResult(r);}}}
namespace Amugram.Services{public interface IProtoService{Telegram.Td.Api.Supergroup GetSupergroup(Telegram.Td.Api.Chat c);Task<Telegram.Td.Api.BaseObject> SendAsync(object r);}public class Proto:IProtoService{public Telegram.Td.Api.Supergroup Group;public List<object> Requests=new List<object>();public Telegram.Td.Api.Supergroup GetSupergroup(Telegram.Td.Api.Chat c)=>Group;public Task<Telegram.Td.Api.BaseObject> SendAsync(object r){Requests.Add(r);if(r is Telegram.Td.Api.GetSupergroup)return Task.FromResult<Telegram.Td.Api.BaseObject>(new Telegram.Td.Api.Supergroup{IsForum=true});var topics=new Telegram.Td.Api.ForumTopics();topics.Topics.Add(new Telegram.Td.Api.ForumTopic{Info=new Telegram.Td.Api.ForumTopicInfo{ForumTopicId=42}});return Task.FromResult<Telegram.Td.Api.BaseObject>(topics);}}}
namespace Amugram.Views.Popups{public static class Strings{public static class Resources{public static string Send=>"Send";public static string Cancel=>"Cancel";public static string NoResult=>"Empty";public static string UnknownError=>"Error";}public static class Additional{public static Loader Resource=new Loader();}public class Loader{public string GetString(string k)=>k;}}}
public static class TopicPickerTests{
 public static void Run(){RunAsync().GetAwaiter().GetResult();}
 static async Task RunAsync(){
  var service=new Amugram.Services.Proto();var chat=new Telegram.Td.Api.Chat{Id=9,Type=new Telegram.Td.Api.ChatTypeSupergroup{SupergroupId=5}};
  Amugram.Controls.ContentPopup.Choose=p=>{var panel=(Windows.UI.Xaml.Controls.StackPanel)p.Content;var list=(Windows.UI.Xaml.Controls.ListView)panel.Children[1];if(list.Items.Count!=1||p.IsPrimaryButtonEnabled)throw new Exception("Topic defaulted before explicit selection");list.SelectedItem=list.Items[0];if(!p.IsPrimaryButtonEnabled)throw new Exception("Selection not enabled");return Windows.UI.Xaml.Controls.ContentDialogResult.Primary;};
  var result=await Amugram.Views.Popups.ForwardTopicPicker.PickAsync(service,chat);if(result.Canceled||!(result.Topic is Telegram.Td.Api.MessageTopicForum topic)||topic.Id!=42||service.Requests.Count!=2)throw new Exception("Cold-cache forum topic lost");
  var request=service.Requests.OfType<Telegram.Td.Api.GetForumTopics>().Single();if(request.IconCustomEmojiId!=0||request.ExcludeOpen||request.ExcludeClosed||request.Limit!=50)throw new Exception("TDLib 1.8.72 forum-topic metadata defaults changed");
  service.Group=new Telegram.Td.Api.Supergroup{IsForum=true};Amugram.Controls.ContentPopup.Choose=p=>Windows.UI.Xaml.Controls.ContentDialogResult.Secondary;result=await Amugram.Views.Popups.ForwardTopicPicker.PickAsync(service,chat);if(!result.Canceled||result.Topic!=null)throw new Exception("Cancel silently fell back to General");
  service.Group=new Telegram.Td.Api.Supergroup{IsForum=false};result=await Amugram.Views.Popups.ForwardTopicPicker.PickAsync(service,chat);if(result.Canceled||result.Topic!=null)throw new Exception("Ordinary chat given a forum topic");
 }
}
'@
$all=$source+$stub;$all=$all.Replace(';using ',";`nusing ")
$imports=[regex]::Matches($all,'(?m)^using [^\r\n]+;') | ForEach-Object Value | Select-Object -Unique
Add-Type -TypeDefinition (($imports -join "`n")+"`n"+[regex]::Replace($all,'(?m)^using [^\r\n]+;',''))
[TopicPickerTests]::Run()
'PASS: actual forum picker fetches cold-cache metadata, requires explicit topic selection, preserves selected ID and returns cancel instead of silently sending to General.'
