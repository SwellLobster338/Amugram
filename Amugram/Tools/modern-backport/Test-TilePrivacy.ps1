$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '../../Amugram'
$source=[IO.File]::ReadAllText((Join-Path $root 'Services/NotificationsService.cs'))
$start=$source.IndexOf('        private bool CanPreviewOnTile(Chat chat)');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$prefix=@'
using System;
public class ChatTypeSecret{}public class Chat{public object Type;public Preview NotificationSettings=new Preview();}
public class Preview{public bool UseDefaultShowPreview=true,ShowPreview=true;}
public class Proto{public Preview Scope=new Preview();public Preview GetScopeNotificationSettings(Chat c){return Scope;}}
public class Notifications{public bool InAppPreview=true;}public class Settings{public Notifications Notifications=new Notifications();}
public class Passcode{public bool IsLockscreenRequired;}public class TLContainer{public static TLContainer Current=new TLContainer();public Passcode Passcode=new Passcode();}
public class Probe{private Proto _protoService=new Proto();private Settings _settings=new Settings();
'@
$suffix=@'
 public static void Run(){var p=new Probe();var chat=new Chat();if(!p.CanPreviewOnTile(chat))throw new Exception("Normal preview disabled");chat.Type=new ChatTypeSecret();if(p.CanPreviewOnTile(chat))throw new Exception("Secret preview leaked");chat.Type=null;TLContainer.Current.Passcode.IsLockscreenRequired=true;if(p.CanPreviewOnTile(chat))throw new Exception("Locked preview leaked");TLContainer.Current.Passcode.IsLockscreenRequired=false;p._settings.Notifications.InAppPreview=false;if(p.CanPreviewOnTile(chat))throw new Exception("Global preview preference ignored");p._settings.Notifications.InAppPreview=true;p._protoService.Scope.ShowPreview=false;if(p.CanPreviewOnTile(chat))throw new Exception("Default scope preview ignored");chat.NotificationSettings.UseDefaultShowPreview=false;chat.NotificationSettings.ShowPreview=true;if(!p.CanPreviewOnTile(chat))throw new Exception("Explicit chat preference ignored");chat.NotificationSettings.ShowPreview=false;if(p.CanPreviewOnTile(chat))throw new Exception("Disabled chat preview leaked");}
}
'@
Add-Type -TypeDefinition ($prefix+$method+$suffix) -WarningAction SilentlyContinue
[Probe]::Run()
foreach($file in @('Services/PasscodeService.cs','Services/Settings/NotificationsSettings.cs','App.xaml.cs')){
 if(![IO.File]::ReadAllText((Join-Path $root $file)).Contains('LiveTile.HidePreviews();')){throw "Missing privacy reset: $file"}
}
Write-Output 'PASS: normal, secret, locked, global-off, default-scope and explicit chat preview rules; lock/suspend/settings resets wired.'
