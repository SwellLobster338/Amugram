$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Navigation/WindowContext.cs'))
$start=$source.IndexOf('public static WindowContext Default()');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$prefix=@'
using System;using System.Collections.Generic;using System.Linq;
public class BootStrapper {public static BootStrapper Current=new BootStrapper();public bool IsMainWindowCreated;}
public static class CoreApplication {public static Window MainView {get{throw new Exception("Background MainView access");}}}
public class Window {public Window CoreWindow {get{throw new Exception("Background CoreWindow access");}}public object Dispatcher {get{throw new Exception("Background Dispatcher access");}}}
public class WindowContext {
 public bool IsInMainView;public Window Window=new Window();public static List<WindowContext> ActiveWrappers=new List<WindowContext>();
'@
$suffix=@'
 public static void Run(){
  if(Default()!=null)throw new Exception("Window not initialized");
  BootStrapper.Current.IsMainWindowCreated=true;
  if(Default()!=null)throw new Exception("Empty wrapper list");
  var secondary=new WindowContext();var main=new WindowContext{IsInMainView=true};ActiveWrappers.Add(secondary);ActiveWrappers.Add(main);
  System.Threading.Tasks.Parallel.For(0,10000,i=>{if(Default()!=main)throw new Exception("Wrong main window");});
  ActiveWrappers.Remove(main);if(Default()!=secondary)throw new Exception("Fallback wrapper lost");
  BootStrapper.Current.IsMainWindowCreated=false;if(Default()!=null)throw new Exception("Uninitialized window selected");
 }
}
'@
Add-Type -TypeDefinition ($prefix+$method+$suffix)
[WindowContext]::Run()
Write-Output 'PASS: main wrapper selected across 10000 background lookups without touching CoreWindow/Window/Dispatcher; uninitialized, empty and secondary fallback supported.'
