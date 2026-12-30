$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/PlaceholderHelper.cs'))
function Extract([string]$signature){
 $start=$source.IndexOf($signature);if($start -lt 0){throw "Missing $signature"};$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$methods=(Extract 'public static ImageSource GetChat(IProtoService protoService, Chat chat, int side)')+
 (Extract 'public static ImageSource GetChat(IProtoService protoService, ChatInviteLinkInfo chat, int side)')+
 (Extract 'public static ImageSource GetUser(IProtoService protoService, User user, int side)')
$prefix=@'
using System;
public class ImageSource {}
public class BitmapImage:ImageSource {public BitmapImage(Uri uri){}public int DecodePixelWidth,DecodePixelHeight;public DecodePixelType DecodePixelType;}
public enum DecodePixelType {Logical}
public class LocalFile {public bool IsDownloadingCompleted,CanBeDownloaded=true,IsDownloadingActive;public string Path="C:/avatar.png";}
public class File {public int Id=7;public LocalFile Local=new LocalFile();}
public class Photo {public File Small=new File();}
public class ChatTypePrivate {public long UserId;}
public class UserTypeDeleted {}
public class Chat {public object Type;public Photo Photo=new Photo();}
public class ChatInviteLinkInfo {public Photo Photo=new Photo();}
public class User {public object Type;public Photo ProfilePhoto=new Photo();}
public static class Icons {public const string Reply="reply";}
public interface IProtoService {bool IsSavedMessages(Chat chat);bool IsRepliesChat(Chat chat);bool TryGetUser(Chat chat,out User user);void DownloadFile(int id,int priority);}
public class ProtoService { public int ChatTracks,UserTracks;public void TrackAvatar(Chat c,File f){ChatTracks++;} public void TrackAvatar(User u,File f){UserTracks++;} }
public class Proto:ProtoService,IProtoService {
 public int Requests,Priority;public bool Saved;
 public bool IsSavedMessages(Chat c){return Saved;}public bool IsRepliesChat(Chat c){return false;}public bool TryGetUser(Chat c,out User u){u=null;return false;}
 public void DownloadFile(int id,int priority){Requests++;Priority=priority;}
}
public static class Probe {
 public static ImageSource GetCachedAvatar(File file,int side){return new BitmapImage(new Uri("file:///"+file.Local.Path));}
 public static ImageSource Placeholder=new ImageSource();
 public static ImageSource GetSavedMessages(long id,int s){return Placeholder;}public static ImageSource GetGlyph(string glyph,int color,int side){return Placeholder;}
 public static ImageSource GetDeletedUser(User u,int s){return Placeholder;}
 public static ImageSource GetChat(Chat c,int s){return Placeholder;}public static ImageSource GetChat(ChatInviteLinkInfo c,int s){return Placeholder;}
 public static ImageSource GetUser(User u,int s){return Placeholder;}
'@
$suffix=@'
 public static void Run(){
  var p=new Proto();var chat=new Chat();var user=new User();var invite=new ChatInviteLinkInfo();
  if(GetChat(p,chat,48)!=Placeholder||GetUser(p,user,36)!=Placeholder||GetChat(p,invite,48)!=Placeholder||p.Requests!=3||p.Priority!=32)throw new Exception("Visible avatars not prioritized or initials lost");
  if(p.ChatTracks!=1||p.UserTracks!=1)throw new Exception("Visible avatar ownership was not registered");
  chat.Photo.Small.Local.IsDownloadingActive=true;user.ProfilePhoto.Small.Local.IsDownloadingActive=true;invite.Photo.Small.Local.CanBeDownloaded=false;
  GetChat(p,chat,48);GetUser(p,user,36);GetChat(p,invite,48);if(p.Requests!=5)throw new Exception("Stale active avatar snapshots not refreshed");
  chat.Photo.Small.Local.IsDownloadingCompleted=true;if(!(GetChat(p,chat,48) is BitmapImage)||p.Requests!=5)throw new Exception("Cached avatar not used immediately");
  p.Saved=true;chat.Type=new ChatTypePrivate();if(GetChat(p,chat,48)!=Placeholder||p.Requests!=5)throw new Exception("Saved Messages photo requested");
  if(GetUser(null,user,36)!=Placeholder)throw new Exception("Null service lost placeholder");
 }
}
'@
Add-Type -TypeDefinition ($prefix+$methods+$suffix)
[Probe]::Run()
Write-Output 'PASS: actual avatar helpers prioritize small photos, retain initials, use cached photos immediately, avoid duplicate active downloads and preserve Saved Messages.'
