$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/LiveTile.cs'))
$stubs=@'
namespace Windows.Data.Xml.Dom {public class XmlDocument {public string Xml;public void LoadXml(string text){var test=new System.Xml.XmlDocument();test.LoadXml(text);Xml=text;}}}
namespace Windows.UI.Notifications {
 public class TileNotification {public Windows.Data.Xml.Dom.XmlDocument Xml;public string Tag;public System.DateTimeOffset ExpirationTime;public TileNotification(Windows.Data.Xml.Dom.XmlDocument xml){Xml=xml;}}
 public class TileUpdater {public System.Collections.Generic.List<TileNotification> Items=new System.Collections.Generic.List<TileNotification>();public bool Queue;public void Clear(){Items.Clear();}public void EnableNotificationQueue(bool value){Queue=value;}public void Update(TileNotification n){Items.Add(n);}}
 public static class TileUpdateManager {public static TileUpdater Current=new TileUpdater();public static TileUpdater CreateTileUpdaterForApplication(string id){if(id!="App")throw new System.Exception("Wrong app id");return Current;}}
}
namespace Amugram.Services {public static class TileTest {
 public static void Run(){
  var doc=new System.Xml.XmlDocument();doc.LoadXml(LiveTile.Payload("A<&\"",new string('a',239)+"\ud83d\ude80",4));
  if(doc.SelectNodes("/tile/visual/binding").Count!=3||doc.SelectSingleNode("/tile/visual/binding/text").InnerText!="A<&\"")throw new System.Exception("Invalid tile sizes or escaping");
  doc.LoadXml(LiveTile.Payload("Sender","Message",4,"ms-appdata:///local/2/profile_photos/photo.png"));
  if(doc.SelectNodes("/tile/visual/binding/group/subgroup/image[@hint-crop='circle']").Count!=3)throw new System.Exception("Sender avatar missing from tile sizes");
  doc.LoadXml(LiveTile.Payload("Amugram","New message",4));
  if(doc.SelectNodes("//image").Count!=0)throw new System.Exception("Redacted tile contains image");
  var updater=Windows.UI.Notifications.TileUpdateManager.Current;LiveTile.UpdateCount(7);if(updater.Items.Count!=1||!updater.Queue)throw new System.Exception("Unread summary missing");
  for(int id=0;id<8;id++)LiveTile.Add(1,20,id,"Sender","message"+id);
  if(updater.Items.Count!=5)throw new System.Exception("Unbounded queue");LiveTile.Add(1,20,7,"Sender","edited");if(updater.Items.Count!=5)throw new System.Exception("Duplicate notification added");
  LiveTile.Add(2,30,9,"Other account","other");LiveTile.RemoveChat(1,20);if(updater.Items.Count!=1||!updater.Items[0].Xml.Xml.Contains("Other account"))throw new System.Exception("Read cleanup removed wrong account");
  LiveTile.HidePreviews();if(updater.Items.Count!=1||updater.Items[0].Xml.Xml.Contains("Other account"))throw new System.Exception("Lock retained previews");
  LiveTile.UpdateCount(0);if(updater.Items.Count!=0)throw new System.Exception("Zero unread retained stale content");
 }
}}
'@
Add-Type -TypeDefinition ($source+$stubs)
[Amugram.Services.TileTest]::Run()
Write-Output 'PASS: escaped XML and UTF16 boundary; medium/wide/large bindings; summary, bounded queue, deduplication, account-specific read cleanup, lock redaction and zero unread reset.'
