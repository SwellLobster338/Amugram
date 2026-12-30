$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs'))
$start=$source.IndexOf('        private readonly ConcurrentDictionary<int, long> _avatarRequests');$end=$source.IndexOf('        public void CancelDownloadFile',$start);$methods=$source.Substring($start,$end-$start)
$code=@"
using System;using System.Linq;using System.Collections.Concurrent;using System.Threading;using System.Threading.Tasks;
public class File {public int Id;}public class Chat{public long Id;}public class User{public long Id;}
public class Error{public int Code;public string Message;}
public class DownloadFile {public int Id,Priority;public DownloadFile(int id,int priority,int offset,int limit,bool sync){Id=id;Priority=priority;}}
public class UpdateFile {public File File;public UpdateFile(File file){File=file;}}
public static class StartupDiagnostics{public static int Errors;public static void Trace(string s){Errors++;}}
public class Client{public int Requests;public object Reply=new File{Id=7};public void Send(DownloadFile f,Action<object> handler=null){Interlocked.Increment(ref Requests);handler?.Invoke(Reply);}}
public class AvatarRequestProbe {
private Client _client=new Client();private int Updates;
private ConcurrentDictionary<int,long> _chatsMap=new ConcurrentDictionary<int,long>(),_usersMap=new ConcurrentDictionary<int,long>();
private void OnResult(UpdateFile update){Interlocked.Increment(ref Updates);}
$methods
public static void Run(){
 var p=new AvatarRequestProbe();p.TrackAvatar(new Chat{Id=21},new File{Id=7});p.TrackAvatar(new User{Id=22},new File{Id=7});
 if(p._chatsMap[7]!=21||p._usersMap[7]!=22)throw new Exception("Visible file owner not registered");
 Parallel.For(0,1000,i=>p.DownloadFile(7,32));if(p._client.Requests!=1||p.Updates!=1)throw new Exception("Repeated visible requests flooded or reply ignored");
 p._avatarRequests[7]=DateTime.UtcNow.AddSeconds(-6).Ticks;p.DownloadFile(7,32);if(p._client.Requests!=2||p.Updates!=2)throw new Exception("Stale snapshot could not retry");
 p._client.Reply=new Error{Code=400,Message="test"};p.DownloadFile(8,32);if(StartupDiagnostics.Errors!=1||p.Updates!=2)throw new Exception("Error not recorded safely");
 p.DownloadFile(9,1);p.DownloadFile(9,1);if(p._client.Requests!=5)throw new Exception("Other media behavior changed");
 var latest=new File{Id=7};p.RememberAvatarFile(latest);if(!ReferenceEquals(p.GetAvatarFile(new File{Id=7}),latest))throw new Exception("Stale row snapshot superseded current file");
 var other=new AvatarRequestProbe();if(ReferenceEquals(other.GetAvatarFile(new File{Id=7}),latest))throw new Exception("Avatar metadata leaked across sessions");
 for(int i=100;i<400;i++)p.RememberAvatarFile(new File{Id=i});if(p._avatarFiles.Count>256)throw new Exception("Unbounded avatar metadata cache");
}
}
"@
Add-Type -TypeDefinition $code
[AvatarRequestProbe]::Run()
'PASS: visible avatar ownership, native cached-file reply, 1000-request deduplication, retry, error journaling and unchanged other-media requests.'
