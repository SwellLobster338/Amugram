$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/Forwarding.cs'))
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
namespace Telegram.Td.Api{
 public class BaseObject{}public class Function:BaseObject{}public class Error:BaseObject{public string Message;}
 public class Message{public long ChatId,Id;}public class MessageTopic{}public class MessageTopicForum:MessageTopic{public int Id;public MessageTopicForum(int id){Id=id;}}
 public class MessageSendOptions{}
 public class ForwardMessages:Function{public long ChatId,FromChatId;public MessageTopic TopicId;public List<long> MessageIds;public bool SendCopy,RemoveCaption;public ForwardMessages(long c,MessageTopic t,long f,List<long> m,MessageSendOptions o,bool copy,bool remove){ChatId=c;TopicId=t;FromChatId=f;MessageIds=m;SendCopy=copy;RemoveCaption=remove;}}
}
public static class ForwardTests{
 public static void Run(){RunAsync().GetAwaiter().GetResult();}
 static async Task RunAsync(){
  var input=Enumerable.Range(1,205).Reverse().Select(id=>new Telegram.Td.Api.Message{ChatId=1,Id=id}).ToList();input.Add(new Telegram.Td.Api.Message{ChatId=2,Id=5});input.Add(input[0]);input.Add(null);input.Add(new Telegram.Td.Api.Message{ChatId=1,Id=-1});
  var batches=Amugram.Common.Forwarding.Batches(input);if(batches.Count!=4||batches.Take(3).Sum(b=>b.MessageIds.Count)!=205||batches.Last().FromChatId!=2||batches.Any(b=>!b.MessageIds.SequenceEqual(b.MessageIds.OrderBy(id=>id))||b.MessageIds.Count>100))throw new Exception("Batch limit/order/source/deduplication failed");
  var requests=new List<Telegram.Td.Api.ForwardMessages>();var topic=new Telegram.Td.Api.MessageTopicForum(42);
  await Amugram.Common.Forwarding.SendAsync(r=>{requests.Add((Telegram.Td.Api.ForwardMessages)r);return Task.FromResult(new Telegram.Td.Api.BaseObject());},9,topic,input,new Telegram.Td.Api.MessageSendOptions(),false,true);
  if(requests.Count!=4||requests.Any(r=>r.ChatId!=9||!ReferenceEquals(r.TopicId,topic)||!r.SendCopy||!r.RemoveCaption))throw new Exception("Selected topic/copy/caption lost");
  int calls=0;bool failed=false;try{await Amugram.Common.Forwarding.SendAsync(r=>{calls++;return Task.FromResult<Telegram.Td.Api.BaseObject>(new Telegram.Td.Api.Error{Message="CHAT_WRITE_FORBIDDEN"});},9,topic,input,null,false,false);}catch(InvalidOperationException e){failed=e.Message=="CHAT_WRITE_FORBIDDEN";}
  if(!failed||calls!=1)throw new Exception("Server rejection hidden or later batches sent after rejection");
 }
}
'@
$all=$source+$stub;$all=$all.Replace(';using ',";`nusing ")
$imports=[regex]::Matches($all,'(?m)^using [^\r\n]+;') | ForEach-Object Value | Select-Object -Unique
Add-Type -TypeDefinition (($imports -join "`n")+"`n"+[regex]::Replace($all,'(?m)^using [^\r\n]+;',''))
[ForwardTests]::Run()
'PASS: actual forwarding batches preserve forum topic, source chat, sorted unique IDs, 100-message limit, caption/copy flags and stop/report server errors.'
