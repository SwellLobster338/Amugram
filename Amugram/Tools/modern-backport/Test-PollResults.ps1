$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/PollResultsPopup.xaml.cs'))
$start=$source.IndexOf('    public class PollResultViewModel')
$type=$source.Substring($start).TrimEnd();$type=$type.Substring(0,$type.LastIndexOf('}'))
$policy=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/PollPresentation.cs'))
$policy=$policy.Replace('using System.Collections.Generic;','').Replace('using System.Linq;','').Replace('using Telegram.Td.Api;','')
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;using Telegram.Td.Api;using Amugram.Common;
namespace Telegram.Td.Api{
 public class PollType{}public class PollTypeQuiz:PollType{}public class PollTypeRegular:PollType{}
 public class FormattedText{public string Text;}
 public class PollOption{public string Id;public bool IsChosen;public FormattedText Text=new FormattedText{Text="Answer"};public int VoterCount,VotePercentage;}
 public class Poll{public List<PollOption> Options;public bool IsClosed,AllowsRevoting,CanSeeResults;public object VoteRestrictionReason;public IList<int> OptionOrder;public PollType Type=new PollTypeRegular();}
 public class PollVoter{public object VoterId;public int Date;}public class MessageSenderUser{public long UserId;}public class MessageSenderChat{public long ChatId;}
 public class PollVoters{public List<PollVoter> Voters;public int TotalCount;}public class Error{public string Message;}
 public class GetPollVoters{public int Index,Offset,Limit;public GetPollVoters(long c,long m,int i,int o,int l){Index=i;Offset=o;Limit=l;}}
}
enum Visibility{Visible,Collapsed}
interface IProtoService{Task<object> SendAsync(GetPollVoters query);}interface ICacheService{}interface ISettingsService{}interface IEventAggregator{}
class Service:IProtoService{public List<GetPollVoters> Requests=new List<GetPollVoters>();public Queue<object> Replies=new Queue<object>();public Task<object> SendAsync(GetPollVoters q){Requests.Add(q);return Task.FromResult(Replies.Dequeue());}}
class TLViewModelBase{protected IProtoService ProtoService;public TLViewModelBase(IProtoService p,ICacheService c,ISettingsService s,IEventAggregator a){ProtoService=p;}protected void RaisePropertyChanged<T>(System.Linq.Expressions.Expression<Func<T>> e){}}
class RelayCommand{Action _action;public RelayCommand(Action a){_action=a;}public void Execute(){_action();}}
class MvxObservableCollection<T>:List<T>{}
static class Locale{public static string Declension(string s,int n)=>s+n;}
static class Strings{public static class Resources{public static string PollResults=>"Results";public static string OK=>"OK";}}
static class MessagePopup{public static Task ShowAsync(string a,string b,string c)=>Task.CompletedTask;}
'@
$tests=@'
public static class PollResultsTests{public static void Run(){
 var option=new PollOption{Id="opaque-B",VoterCount=19};var poll=new Poll{Options=new List<PollOption>{new PollOption{Id="opaque-A"},option},OptionOrder=new[]{1,0}};
 var s=new Service();s.Replies.Enqueue(new PollVoters{TotalCount=19,Voters=new List<PollVoter>{new PollVoter{VoterId=new MessageSenderUser{UserId=7}},new PollVoter{VoterId=new MessageSenderChat{ChatId=8}}}});
 var result=new PollResultViewModel(1,2,poll,option,s,null,null,null);
 if(result.Items.Count!=2||!(result.Items[1].VoterId is MessageSenderChat)||s.Requests[0].Index!=1||result.LoadMoreVisibility!=Visibility.Visible)throw new Exception("Modern voter response/channel voter/canonical option index failed");
 s.Replies.Enqueue(new PollVoters{TotalCount=19,Voters=new List<PollVoter>()});result.LoadMoreCommand.Execute();
 if(s.Requests[1].Offset!=2||s.Requests[1].Limit!=50||result.LoadMoreVisibility!=Visibility.Collapsed)throw new Exception("Pagination offset or empty-page termination failed");
}}
'@
# The extracted production view model is internal here so lightweight host adapters can be internal too.
Add-Type -TypeDefinition ($stub+$policy+$type.Replace('public class PollResultViewModel','class PollResultViewModel')+$tests)
[PollResultsTests]::Run()
'PASS: actual voter loader handles current PollVoters responses, retains channel votes, uses canonical option indices and terminates empty pages.'
