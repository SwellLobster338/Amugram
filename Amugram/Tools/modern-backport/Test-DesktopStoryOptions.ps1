$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopPostStoryPopup.xaml.cs'))
function Read-Method($signature) {
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$send = Read-Method 'private void Send_Click('
$period = Read-Method 'private void Period_SelectionChanged('
$probe = @'
using System; using System.Collections.Generic;
class RoutedEventArgs:EventArgs {} class SelectionChangedEventArgs:EventArgs {}
enum ContentDialogResult {None,Primary}
class Button {public bool IsEnabled=true;}
class Radio {public bool? IsChecked;}
class TextValue {public string Text="";}
class Settings {public Dictionary<string,object> Values=new Dictionary<string,object>();}
class ComboBoxItem {public object Tag;}
class Combo {public object SelectedItem=new ComboBoxItem{Tag=24};int index=2;public int SelectedIndex{get=>index;set{index=value;SelectedItem=new ComboBoxItem{Tag=new[]{6,12,24,48}[value]};}}}
class Locale {public static string Declension(string key,int count)=>key+count;}
public class StoryOptionsProbe {
 readonly Button Send=new Button();readonly TextValue Caption=new TextValue(),KeepInfo=new TextValue();
 readonly Radio SelectedContacts=new Radio(),Contacts=new Radio(),CloseFriends=new Radio();
 readonly Settings _settings=new Settings();readonly Combo Period=new Combo();
 int _captionLimit=5,_pick=-1;bool _initializing=false,_premium,_premiumRequested,_accepted;
 long[] _everyone=new long[]{11},_contacts=new long[]{22},_selected=new long[0];
 int Hides;ContentDialogResult Result;
 void Hide(){Hides++;}void Hide(ContentDialogResult result){Hides++;Result=result;}
METHODS
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 public static void Run(){
  var h=new StoryOptionsProbe();h.Caption.Text="123456";h.Send_Click(null,null);
  Check(!h._accepted&&h.Hides==0&&h._settings.Values.Count==0,"Over-limit caption accepted");
  h=new StoryOptionsProbe();h.SelectedContacts.IsChecked=true;h.Send_Click(null,null);
  Check(!h._accepted&&h._pick==3&&h.Hides==1&&h._settings.Values.Count==0,"Empty selected audience accepted");
  for(int audience=0;audience<4;audience++){
   h=new StoryOptionsProbe();h.Contacts.IsChecked=audience==1;h.CloseFriends.IsChecked=audience==2;h.SelectedContacts.IsChecked=audience==3;h._selected=new long[]{33};
   h.Send_Click(null,null);
   Check(h._accepted&&h.Result==ContentDialogResult.Primary&&(int)h._settings.Values["Privacy"]==audience,"Wrong audience saved");
   Check(((long[])h._settings.Values["EveryoneExcept"])[0]==11&&((long[])h._settings.Values["ContactsExcept"])[0]==22,"Lost exceptions");
  }
  foreach(int choice in new[]{0,1,3}){
   h=new StoryOptionsProbe();h.Period.SelectedIndex=choice;h.Period_SelectionChanged(null,null);
   Check((int)((ComboBoxItem)h.Period.SelectedItem).Tag==24&&h._premiumRequested&&h.Hides==1&&!h._accepted,"Non-Premium duration was enabled");
  }
  h=new StoryOptionsProbe();h._premium=true;h.Period.SelectedIndex=3;h.Period_SelectionChanged(null,null);
  Check((int)((ComboBoxItem)h.Period.SelectedItem).Tag==48&&!h._premiumRequested&&h.Hides==0,"Existing Premium duration rejected");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHODS', "$send`n$period") -WarningAction SilentlyContinue
[StoryOptionsProbe]::Run()
'PASS: actual story send/duration handlers enforce caption limit, audience/exceptions, empty selection and non-Premium limits; mocks only, no posting, purchase or paid-feature requests.'
