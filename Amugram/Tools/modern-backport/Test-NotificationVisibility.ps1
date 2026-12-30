$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/WindowContext.cs'))
$start=$source.IndexOf('        public bool IsChatOpen(')
$end=$source.IndexOf('        #region UI',$start)
$method=$source.Substring($start,$end-$start)
$stub=@'
using System;
public enum CoreWindowActivationMode{ActivatedInForeground,Deactivated}
public class ChatPage{}
public class Window{public bool Visible=true;}
public class Dispatcher{public T Dispatch<T>(Func<T> f)=>f();}
public class Service{public Type CurrentPageType=typeof(ChatPage);public object CurrentPageParam=9L;}
public class Services{public Service Service=new Service();public Service GetByFrameId(string id)=>Service;}
public class VisibilityProbe{
 private Window _window=new Window();public Dispatcher Dispatcher=new Dispatcher();public Services NavigationServices=new Services();public CoreWindowActivationMode ActivationMode=CoreWindowActivationMode.ActivatedInForeground;
'@
$test=@'
 public static void Run(){
  var p=new VisibilityProbe();if(!p.IsChatOpen(0,9))throw new Exception("Visible active chat not detected");
  p._window.Visible=false;if(p.IsChatOpen(0,9))throw new Exception("Hidden chat suppresses incoming notification");
  p._window.Visible=true;p.ActivationMode=CoreWindowActivationMode.Deactivated;if(p.IsChatOpen(0,9))throw new Exception("Inactive window suppresses incoming notification");
  p.ActivationMode=CoreWindowActivationMode.ActivatedInForeground;if(p.IsChatOpen(0,10))throw new Exception("Wrong chat suppresses incoming notification");
  p.NavigationServices.Service=null;if(p.IsChatOpen(0,9))throw new Exception("Missing frame suppresses incoming notification");
 }
}
'@
Add-Type -TypeDefinition ($stub+$method+$test)
[VisibilityProbe]::Run()
'PASS: actual open-chat check suppresses only the visible active conversation; hidden/stale-active, inactive and other chats permit notifications.'
