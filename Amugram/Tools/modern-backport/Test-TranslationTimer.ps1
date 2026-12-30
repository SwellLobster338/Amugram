$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = [IO.File]::ReadAllText((Join-Path $root 'Views/ChatView.Translation.cs'))
$intervalStart = $source.IndexOf('        private static readonly TimeSpan ModernTranslationActiveInterval')
$intervalEnd = $source.IndexOf('        private DispatcherTimer _modernTranslationTimer;', $intervalStart)
if ($intervalStart -lt 0 -or $intervalEnd -lt 0) { throw 'Production translation intervals are missing.' }
$intervals = $source.Substring($intervalStart, $intervalEnd - $intervalStart)
$start = $source.IndexOf('        private void StartModernTranslations()')
$end = $source.IndexOf('        private void ResetModernTranslations()', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Production translation lifecycle methods are missing.' }
$methods = $source.Substring($start, $end-$start)
$pollingStart = $source.IndexOf('        private void SetModernTranslationPolling(')
if ($pollingStart -lt 0) { throw 'Production polling interval selector is missing.' }
$pollingOpen = $source.IndexOf('{', $pollingStart)
$pollingEnd = $pollingOpen + 1
$pollingDepth = 1
while ($pollingEnd -lt $source.Length -and $pollingDepth -gt 0) {
    if ($source[$pollingEnd] -eq '{') { $pollingDepth++ }
    elseif ($source[$pollingEnd] -eq '}') { $pollingDepth-- }
    $pollingEnd++
}
if ($pollingDepth -ne 0) { throw 'Production polling interval selector has unmatched braces.' }
$polling = $source.Substring($pollingStart, $pollingEnd - $pollingStart)
$prefix = @'
using System;
using System.Collections.Generic;
public class ChatTypeSecret {}
public class Chat {public long Id;public object Type;}
public class VM {public Chat Chat;public object ProtoService;}
public class DispatcherTimer {public TimeSpan Interval;public event EventHandler Tick;public bool Running;public void Start(){Running=true;}public void Stop(){Running=false;}public void Raise(){Tick?.Invoke(this,EventArgs.Empty);}}
public static class ChatTranslationPopup {public static string Key(object service,long id){return "chat"+id;}}
public class Settings {public Dictionary<string,object> Values=new Dictionary<string,object>();}
public class ApplicationData {public static readonly ApplicationData Current=new ApplicationData();public Settings LocalSettings=new Settings();}
public class Probe {
/*PRODUCTION_INTERVALS*/
 private DispatcherTimer _modernTranslationTimer;private bool _modernTranslationActive;private int _translationGeneration;
 private VM ViewModel=new VM{Chat=new Chat{Id=1},ProtoService=new object()};private void TranslateNextMessage(object s,object e){}
/*PRODUCTION_POLLING*/
'@
$suffix = @'
 public static void Run(){
  var p=new Probe();ApplicationData.Current.LocalSettings.Values["chat1"]=null;
  p.StartModernTranslations();if(p._modernTranslationTimer!=null)throw new Exception("Disabled chat started timer");
  ApplicationData.Current.LocalSettings.Values["chat1"]="en";p.RefreshModernTranslations();var timer=p._modernTranslationTimer;
  if(timer==null||!timer.Running||timer.Interval!=ModernTranslationActiveInterval)throw new Exception("Enabled translation did not start at the active cadence");
  p.SetModernTranslationPolling(false);if(timer.Interval!=ModernTranslationIdleInterval)throw new Exception("Idle translation cadence was not selected");
  p.SetModernTranslationPolling(true);if(timer.Interval!=ModernTranslationActiveInterval)throw new Exception("Active translation cadence was not restored");
  p.RefreshModernTranslations();if(!ReferenceEquals(timer,p._modernTranslationTimer))throw new Exception("Duplicate timer");
  ApplicationData.Current.LocalSettings.Values["chat1"]=null;p.RefreshModernTranslations();if(timer.Running||p._modernTranslationTimer!=null)throw new Exception("Disabled translation kept running");
  ApplicationData.Current.LocalSettings.Values["chat1"]="en";p.RefreshModernTranslations();timer=p._modernTranslationTimer;p.StopModernTranslations();p.RefreshModernTranslations();
  if(timer.Running||p._modernTranslationTimer!=null||p._translationGeneration!=1)throw new Exception("Unloaded view restarted timer or retained generation");
  p.ViewModel.Chat.Type=new ChatTypeSecret();p.StartModernTranslations();if(p._modernTranslationTimer!=null)throw new Exception("Secret chat started timer");
 }
}
'@
$prefix = $prefix.Replace('/*PRODUCTION_INTERVALS*/', $intervals).Replace('/*PRODUCTION_POLLING*/', $polling)
Add-Type -TypeDefinition ($prefix + $methods + $suffix)
[Probe]::Run()
$markup = [IO.File]::ReadAllText((Join-Path $root 'Views/ChatView.xaml'))
if($markup.Contains('ModernTranslationButton')) {throw 'Persistent translation banner remains'}
$view = [IO.File]::ReadAllText((Join-Path $root 'Views/ChatView.xaml.cs'))
if(!$view.Contains('translation.Click += ModernTranslation_Click;') -or !$view.Contains('Icon = new SymbolIcon(Symbol.World)')) {throw 'Translation menu entry or icon missing'}
if($source.Substring($source.IndexOf('private async void TranslateNextMessage')).Contains('UpdateModernChatTools();')) {throw 'Translation tick rebuilds UI'}
Write-Output 'PASS: disabled/secret chats stay idle; enabled chats use one timer; disable/unload stops it; late updates stay idle; translation moved to menu with icon.'
