$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreateStoryPopup.cs'))
$start = $source.IndexOf('public override bool TryGoBack()')
$open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
while ($depth -gt 0) {
    if ($source[$end] -eq '{') { $depth++ }
    if ($source[$end] -eq '}') { $depth-- }
    $end++
}
$method = $source.Substring($start, $end - $start)
$probe = @'
using System;
using System.Collections.Generic;
public enum Visibility {Visible,Collapsed}
public class ToolHost {public object Content;public Visibility Visibility=Visibility.Collapsed;}
public class Ink {public bool IsHitTestVisible;}public class Entities {public bool IsHitTestVisible;public object Selected;public void Deselect(){Selected=null;}}
public class Feature {public virtual bool TryGoBack()=>false;}
public class StoryEditorProbe:Feature {
 readonly ToolHost _tools=new ToolHost();
 object _selectedTool;
 readonly Ink _ink=new Ink(); readonly Entities _entities=new Entities();
METHOD
 public static void Run(){
  var view=new StoryEditorProbe();
  if(view.TryGoBack())throw new Exception("Hidden tool consumed navigation back");
  var tool=new object();view._tools.Content=tool;view._selectedTool=tool;
  view._tools.Visibility=Visibility.Visible;view._ink.IsHitTestVisible=true;
  if(!view.TryGoBack())throw new Exception("Back did not close the tool sheet");
  if(view._tools.Content!=null||view._selectedTool!=null||view._tools.Visibility!=Visibility.Collapsed||view._ink.IsHitTestVisible)
   throw new Exception("Closed sheet retained content, selection or touch ink");
  if(view.TryGoBack())throw new Exception("Second back cannot navigate away");
  view._entities.Selected=new object();view._entities.IsHitTestVisible=true;
  if(!view.TryGoBack()||view._entities.Selected!=null||view._entities.IsHitTestVisible)throw new Exception("Back did not dismiss selected object");
  view._tools.Content=new object();view._tools.Visibility=Visibility.Visible;
  if(!view.TryGoBack()||view._tools.Content!=null)throw new Exception("Reopened sheet cannot close");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHOD', $method)
[StoryEditorProbe]::Run()
Write-Output 'PASS: actual editor back: close sheet, release content/selection/ink, second back navigates, reopened sheet closes.'

$closeStart = $source.IndexOf('private void CloseEditor()')
$copyStart = $source.IndexOf('private async Task<StorageFile> CopySelectedMediaAsync(')
if ($closeStart -lt 0 -or $copyStart -lt 0) { throw 'Story editor close/copy cleanup methods are missing.' }
function Extract-Block([int]$start) {
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) {
        if ($source[$end] -eq '{') { $depth++ }
        if ($source[$end] -eq '}') { $depth-- }
        $end++
    }
    return $source.Substring($start, $end - $start)
}
$closeEditor = Extract-Block $closeStart
$copySelected = Extract-Block $copyStart
$disposeStart = $source.IndexOf('private void DisposeRenderCancellation(')
if ($disposeStart -lt 0) { throw 'Render cancellation disposal method is missing.' }
$disposeCancellation = Extract-Block $disposeStart
$prepareStart = $source.IndexOf('private async Task<StorageFile> PrepareAsync(bool mute)')
$prepareMedia = Extract-Block $prepareStart
if (-not $prepareMedia.Contains('AsTask(cancellation.Token)') -or -not $prepareMedia.Contains('DisposeRenderCancellation(cancellation);')) {
    throw 'Story render does not dispose its cancellation source in the render finally block.'
}
if (-not $source.Contains('Closed += (s, e) => CloseEditor();') -or
    -not $source.Contains('selected = await CopySelectedMediaAsync(selected, selectionVersion);')) {
    throw 'Popup close/copy cleanup is not connected to its production call sites.'
}

$lifetimeProbe = @'
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
namespace Windows.Storage {
 public enum StorageDeleteOption { Default, PermanentDelete }
 public sealed class StorageFolder { }
 public sealed class ApplicationData { public static ApplicationData Current = new ApplicationData(); public StorageFolder TemporaryFolder = new StorageFolder(); }
 public sealed class StorageFile {
  public static TaskCompletionSource<StorageFile> PendingCopy;
  public static StorageFile LastCopy;
  public static int CopyCalls;
  public string FileType = ".mp4";
  public int DeleteCount;
  public Task<StorageFile> CopyAsync(StorageFolder folder, string name) {
   CopyCalls++;
   if (PendingCopy != null) return PendingCopy.Task;
   LastCopy = new StorageFile(); return Task.FromResult(LastCopy);
  }
  public Task DeleteAsync(StorageDeleteOption option) { DeleteCount++; return Task.CompletedTask; }
 }
}
namespace StoryMediaLifetime {
 using Windows.Storage;
 public sealed class Probe {
  public bool IsClosed;
  public bool _publishing, _postStoryStarted, _postStorySucceeded;
  public int _mediaSelectionVersion;
  public CancellationTokenSource _renderCancellation;
  public HashSet<StorageFile> _temporaryMediaFiles = new HashSet<StorageFile>();
  public void Close() { IsClosed = true; CloseEditor(); }
  public void Reopen() { IsClosed = false; }
  public void ReplaceSelection() { _mediaSelectionVersion++; }
  public Task CleanupTemporaryMediaAsync() { return Task.CompletedTask; }
  public Task<StorageFile> CopySelected(StorageFile file, int version) { return CopySelectedMediaAsync(file, version); }
  public void DisposeRender(CancellationTokenSource cancellation) { DisposeRenderCancellation(cancellation); }
  CLOSE_EDITOR
  COPY_SELECTED
  DISPOSE_RENDER
 }
 public static class TestEntry {
  static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
  public static void Run() {
   StorageFile.PendingCopy = null; StorageFile.LastCopy = null; StorageFile.CopyCalls = 0;
   var active = new Probe();
   var accepted = active.CopySelected(new StorageFile(), 0).GetAwaiter().GetResult();
   Assert(accepted != null && ReferenceEquals(accepted, StorageFile.LastCopy) && accepted.DeleteCount == 0, "Active selected media copy was discarded.");
   var copyCalls = StorageFile.CopyCalls;
   var alreadyClosed = new Probe(); alreadyClosed.IsClosed = true;
   Assert(alreadyClosed.CopySelected(new StorageFile(), 0).GetAwaiter().GetResult() == null && StorageFile.CopyCalls == copyCalls, "An already-closed editor still started a file copy.");

   var cancelled = new Probe();
   var cancellation = new CancellationTokenSource(); var token = cancellation.Token; cancelled._renderCancellation = cancellation;
   var orphan = new StorageFile(); var pending = new TaskCompletionSource<StorageFile>(); StorageFile.PendingCopy = pending;
   var copy = cancelled.CopySelected(new StorageFile(), 0);
   cancelled.Close(); cancelled.Reopen(); pending.SetResult(orphan); StorageFile.PendingCopy = null;
   Assert(copy.GetAwaiter().GetResult() == null && orphan.DeleteCount == 1, "A picker copy finishing after close/reopen was retained instead of deleted.");
   Assert(token.IsCancellationRequested, "Closing the editor did not cancel the active render token.");
   cancelled.DisposeRender(cancellation);
   Assert(cancelled._renderCancellation == null, "Completed render cancellation source was retained by the popup.");
   var disposed = false; try { var unused = cancellation.Token; } catch (ObjectDisposedException) { disposed = true; }
   Assert(disposed, "Render cancellation source was not disposed after its render completed.");

   var replaced = new Probe();
   orphan = new StorageFile(); pending = new TaskCompletionSource<StorageFile>(); StorageFile.PendingCopy = pending;
   copy = replaced.CopySelected(new StorageFile(), 0);
   replaced.ReplaceSelection(); pending.SetResult(orphan); StorageFile.PendingCopy = null;
   Assert(copy.GetAwaiter().GetResult() == null && orphan.DeleteCount == 1, "A superseded picker copy was not deleted.");
  }
 }
}
'@
$lifetimeCode = $lifetimeProbe.Replace('CLOSE_EDITOR', $closeEditor).Replace('COPY_SELECTED', $copySelected).Replace('DISPOSE_RENDER', $disposeCancellation)
Add-Type -TypeDefinition $lifetimeCode -ErrorAction Stop
[StoryMediaLifetime.TestEntry]::Run()
Write-Output 'PASS: actual popup close invalidates pending media selection, cancels render, deletes stale copied files, and releases completed render cancellation sources.'
