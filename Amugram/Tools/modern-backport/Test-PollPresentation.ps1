$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/PollPresentation.cs'))
$stub=@"
using System;using System.Collections.Generic;using System.Linq;using Telegram.Td.Api;
namespace Telegram.Td.Api {
 public class PollType{} public class PollTypeRegular:PollType{} public class PollTypeQuiz:PollType{}
 public class PollOption{public string Id;public bool IsChosen;}
 public class Poll{public bool CanSeeResults,IsClosed,AllowsRevoting; public object VoteRestrictionReason; public PollType Type=new PollTypeRegular();public List<PollOption> Options=new List<PollOption>();public IList<int> OptionOrder;}
}
public static class PollTests {public static void Run(){
 var a=new Telegram.Td.Api.PollOption{Id="opaque-A"};var b=new Telegram.Td.Api.PollOption{Id="opaque-B"};var c=new Telegram.Td.Api.PollOption{Id="added-C"};
 var p=new Telegram.Td.Api.Poll{Options=new List<Telegram.Td.Api.PollOption>{a,b,c},OptionOrder=new[]{1,1,-1,99,0}};
 var ordered=Amugram.Common.PollPresentation.OrderedOptions(p);
 if(!ordered.SequenceEqual(new[]{b,a,c}))throw new Exception("Shuffle, duplicate/invalid positions or newly added option lost");
 if(Amugram.Common.PollPresentation.AnswerIndex(p,ordered[0])!=1)throw new Exception("Visual position used as answer index");
 if(Amugram.Common.PollPresentation.AnswerIndex(p,new Telegram.Td.Api.PollOption{Id="removed"})!=-1)throw new Exception("Removed option accepted");
 if(!Amugram.Common.PollPresentation.CanVote(p))throw new Exception("First vote blocked");
 a.IsChosen=true;
 if(Amugram.Common.PollPresentation.CanVote(p)||Amugram.Common.PollPresentation.ShowResults(p))throw new Exception("Forbidden revote or hidden results exposed");
 p.AllowsRevoting=true;if(!Amugram.Common.PollPresentation.CanVote(p))throw new Exception("Allowed revote blocked");
 p.Type=new Telegram.Td.Api.PollTypeQuiz();if(Amugram.Common.PollPresentation.CanVote(p))throw new Exception("Quiz revote allowed");
 p.Type=new Telegram.Td.Api.PollTypeRegular();p.VoteRestrictionReason=new object();if(Amugram.Common.PollPresentation.CanVote(p))throw new Exception("Restricted vote allowed");
 p.VoteRestrictionReason=null;p.IsClosed=true;p.CanSeeResults=true;if(Amugram.Common.PollPresentation.CanVote(p)||!Amugram.Common.PollPresentation.ShowResults(p))throw new Exception("Closed poll state failed");
}}
"@
Add-Type -TypeDefinition ($stub+$source.Replace('using System.Collections.Generic;','').Replace('using System.Linq;','').Replace('using Telegram.Td.Api;',''))
[PollTests]::Run()
'PASS: opaque IDs map to canonical request indices; shuffle is stable, added options survive, server result visibility and revote restrictions are respected.'
