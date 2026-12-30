$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/ChatsViewModel.cs'))
$start=$source.IndexOf('private readonly Dictionary<int, ItemsCollection> _folderItems')
$end=$source.IndexOf('public class ItemsCollection',$start)
$methods=$source.Substring($start,$end-$start)
$stub=@'
using System;using System.Collections.Generic;using System.Linq;
public class ChatList{}public class ChatListMain:ChatList{}public class ChatListArchive:ChatList{}public class ChatListFolder:ChatList{public int ChatFolderId;}
public class Events {public HashSet<object> Active=new HashSet<object>();public void Unsubscribe(object o){Active.Remove(o);}}
public class ItemsCollection {public ChatList ChatList;public ItemsCollection(object p,Events a,object v,ChatList l,bool cached=false){ChatList=l;a.Active.Add(this);}}
public class Probe {
 public object ProtoService=new object();public Events Aggregator=new Events();public ItemsCollection Items;
 public Probe(){Items=new ItemsCollection(ProtoService,Aggregator,this,new ChatListMain());}
 private void RaisePropertyChanged(System.Linq.Expressions.Expression<Func<object>> f){}
'@
$checks=@'
 public static void Run(){
  var p=new Probe();var main=p.Items;var a=new ChatListFolder{ChatFolderId=2};var b=new ChatListFolder{ChatFolderId=3};
  var rowsA=p.GetFolderItems(a);var rowsB=p.GetFolderItems(b);
  p.SetFilter(a);p.SetFilter(b);p.SetFilter(a);
  if(p.Items!=rowsA || p.GetFolderItems(b)!=rowsB || p.GetFolderItems(new ChatListMain())!=main || p.Aggregator.Active.Count!=3)throw new Exception("Swipe recreated collection/subscription");
  if(p.GetFolderItems(new ChatListArchive())==main)throw new Exception("Archive aliases main collection");
  p.PruneFolderItems(new ChatList[]{new ChatListMain(),a});
  if(p.Aggregator.Active.Contains(rowsB) || !p.Aggregator.Active.Contains(rowsA) || p.Aggregator.Active.Count!=2)throw new Exception("Deleted folder subscription retained");
  p.ReleaseFolderItems();if(p.Aggregator.Active.Count!=0)throw new Exception("Disposal retained subscriptions");
 }
}
'@
Add-Type -TypeDefinition ($stub+$methods+$checks)
[Probe]::Run()
'PASS: actual collections retained across folder switches; distinct archive, removed-folder unsubscribe and complete disposal.'
