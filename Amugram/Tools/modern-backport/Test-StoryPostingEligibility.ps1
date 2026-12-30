$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreateStoryPopup.cs'))
$start=$source.IndexOf('        private async Task CheckPostingAsync(');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$stub=@'
using System;using System.Threading.Tasks;
class CanPostStory{public long ChatId;public CanPostStory(long chatId){ChatId=chatId;}}
class CanPostStoryResultOk{}class CanPostStoryResultPremiumNeeded{}class CanPostStoryResultBoostNeeded{}class CanPostStoryResultWeeklyLimitExceeded{}class CanPostStoryResultMonthlyLimitExceeded{}class CanPostStoryResultActiveStoryLimitExceeded{}
namespace Amugram.Services{class LocaleService{public static LocaleService Current=new LocaleService();public string GetString(string key)=>key;}}
class Harness{public object Reply;public int Calls;public Task Test()=>CheckPostingAsync(42);Task<object> Request(CanPostStory request){if(request.ChatId!=42)throw new Exception("Wrong posting account");Calls++;return Task.FromResult(Reply);}
'@
$stub = $stub.Replace('public string GetString(string key)=>key;', 'public string GetString(string key){return key;}')
$stub = $stub.Replace('public Task Test()=>CheckPostingAsync(42);', 'public Task Test(){return CheckPostingAsync(42);}')
$checks=@'
}
public static class StoryEligibilityTests{public static void Run(){RunAsync().GetAwaiter().GetResult();}static async Task RunAsync(){
 var h=new Harness{Reply=new CanPostStoryResultOk()};await h.Test();
 foreach(var reply in new object[]{new CanPostStoryResultPremiumNeeded(),new CanPostStoryResultBoostNeeded(),new CanPostStoryResultWeeklyLimitExceeded(),new CanPostStoryResultMonthlyLimitExceeded(),new CanPostStoryResultActiveStoryLimitExceeded()}){
 h.Reply=reply;bool blocked=false;try{await h.Test();}catch(InvalidOperationException error){blocked=error.Message.StartsWith("Additional.StoryPost");}if(!blocked)throw new Exception("Story restriction ignored");}
 if(h.Calls!=6)throw new Exception("Unexpected request outside eligibility check");
}}
'@
Add-Type -TypeDefinition ($stub+$method+$checks)
[StoryEligibilityTests]::Run()
'PASS: actual eligibility check allows normal posting, exposes Premium/boost/quota restrictions and makes no purchase or feature-enabling requests.'
