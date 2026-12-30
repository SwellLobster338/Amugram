$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ChecklistPopup.cs'))
function Method([string]$marker){
 $start=$source.IndexOf($marker);if($start-lt 0){throw $marker};$open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$filter=Method 'internal static FormattedText FilterEntities('
$save=Method 'private async Task<bool> SaveAsync()'
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
class BaseObject{}class Message:BaseObject{}class Ok:BaseObject{}class Error:BaseObject{public string Message;}
class TextEntityType{}class TextEntityTypeBold:TextEntityType{}class TextEntityTypeItalic:TextEntityType{}class TextEntityTypeUnderline:TextEntityType{}class TextEntityTypeStrikethrough:TextEntityType{}class TextEntityTypeSpoiler:TextEntityType{}class TextEntityTypeCustomEmoji:TextEntityType{}class TextEntityTypeDateTime:TextEntityType{}class TextEntityTypeCode:TextEntityType{}class TextEntityTypeTextUrl:TextEntityType{}
class TextEntity{public TextEntityType Type;}
class FormattedText{public string Text;public TextEntity[] Entities;public FormattedText(string t,TextEntity[] e){Text=t;Entities=e;}}
class InputChecklistTask{public int Id;public FormattedText Text;public InputChecklistTask(int id,FormattedText t){Id=id;Text=t;}}
class InputChecklist{public FormattedText Title;public InputChecklistTask[] Tasks;public bool Add,Mark;public InputChecklist(FormattedText t,InputChecklistTask[] tasks,bool add,bool mark){Title=t;Tasks=tasks;Add=add;Mark=mark;}}
class Editor{public FormattedText Value;public FormattedText GetFormattedText()=>Value;}
class TaskEditor{public int Id;public Editor Text;}
class Row{public object Tag;}class Toggle{public bool IsOn=false;}class LabelControl{public string Text;}
class Harness{
 public bool _saving=false,_closed=false,IsPrimaryButtonEnabled=true;public Editor _title=new Editor();public Toggle _add=new Toggle(),_mark=new Toggle();public LabelControl _error=new LabelControl();
 public List<Row> _rows=new List<Row>();public Func<InputChecklist,Task<BaseObject>> _save;
 int Limit(string n,int fallback)=>fallback;static string Label(string key)=>key;
 public Task<bool> Save()=>SaveAsync();
'@
$tests=@'
}
public static class ChecklistTests{
 static FormattedText Text(string t,params TextEntity[] e)=>new FormattedText(t,e);
 public static void Run(){RunAsync().GetAwaiter().GetResult();}
 static async Task RunAsync(){
  var bold=new TextEntity{Type=new TextEntityTypeBold()};var code=new TextEntity{Type=new TextEntityTypeCode()};var link=new TextEntity{Type=new TextEntityTypeTextUrl()};
  var original=Text("Task",bold,code,link);var filtered=Harness.FilterEntities(original);
  if(filtered.Entities.Length!=1||filtered.Entities[0]!=bold||original.Entities.Length!=3)throw new Exception("Entity filtering/source immutability failed");
  var h=new Harness();h._title.Value=Text("Title",bold);h._rows.Add(new Row{Tag=new TaskEditor{Id=7,Text=new Editor{Value=original}}});h._rows.Add(new Row{Tag=new TaskEditor{Id=3,Text=new Editor{Value=Text("Second")}}});
  h._rows.Add(new Row{Tag=new TaskEditor{Id=8,Text=new Editor{Value=Text(" ")}}});
  var pending=new TaskCompletionSource<BaseObject>();InputChecklist sent=null;int calls=0;h._save=c=>{calls++;sent=c;return pending.Task;};
  var task=h.Save();if(await h.Save()||calls!=1||sent.Tasks.Length!=2||sent.Tasks[0].Id!=7||sent.Tasks[1].Id!=3||sent.Title.Entities[0]!=bold||sent.Tasks[0].Text.Entities[0]!=bold)throw new Exception("Order, stable IDs, formatting or duplicate guard failed");
  pending.SetResult(new Ok());if(!await task||!h.IsPrimaryButtonEnabled)throw new Exception("Successful save not completed");
  h._save=c=>Task.FromResult<BaseObject>(new Error{Message="PREMIUM_ACCOUNT_REQUIRED"});if(await h.Save()||h._error.Text!="PREMIUM_ACCOUNT_REQUIRED")throw new Exception("Premium rejection hidden");
  h._title.Value=Text("");calls=0;h._save=c=>{calls++;return Task.FromResult<BaseObject>(new Ok());};if(await h.Save()||calls!=0)throw new Exception("Invalid title sent");
 }
}
'@
Add-Type -TypeDefinition ($stub+$filter+$save+$tests)
[ChecklistTests]::Run()
'PASS: actual checklist save preserves row order/stable IDs/rich formatting, filters unsupported entities, skips blank tasks, blocks duplicate/invalid submissions and exposes mocked Premium rejection without purchases.'
