$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreateStoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Method([string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production method has no body: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $source.Length -and $depth -gt 0) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    return $source.Substring($start, $index - $start)
}

$tryGoBack = Extract-Method 'public override bool TryGoBack()'
$closeEditor = Extract-Method 'private void CloseEditor()'
$completePost = Extract-Method 'private void CompletePostStory(BaseObject response)'
$cleanup = Extract-Method 'private async Task CleanupTemporaryMediaAsync()'
$copySelected = Extract-Method 'private async Task<StorageFile> CopySelectedMediaAsync(StorageFile selected, int selectionVersion)'
$disposeCancellation = Extract-Method 'private void DisposeRenderCancellation(CancellationTokenSource cancellation)'

if (-not $source.Contains('Closed += (s, e) => CloseEditor();')) {
    throw 'Popup close is not wired to the editor lifecycle.'
}
if ($source -notmatch 'var postStory = await Service\.SendAsync\(new PostStory\([\s\S]*?CompletePostStory\(postStory\);\s*Hide\(\);') {
    throw 'PostStory response is not checked before closing the editor.'
}
if ($source -notmatch 'if \(_postStorySucceeded \|\| \(IsClosed && !_postStoryStarted\)\) await CleanupTemporaryMediaAsync\(\);') {
    throw 'Closed/cancelled or successfully posted media is not cleaned after the active publish operation ends.'
}
if (-not $source.Contains('if (_publishing || (_postStoryStarted && !_postStorySucceeded)) return;')) {
    throw 'Cleanup could delete local media while TDLib may still need it for a pending upload retry.'
}
$schemaPath = Join-Path $PSScriptRoot '../../../../TDLib-1.8.67/td/generate/scheme/td_api.tl'
$postStorySchema = 'postStory chat_id:int53 content:InputStoryContent areas:inputStoryAreas caption:formattedText privacy_settings:StoryPrivacySettings album_ids:vector<int32> active_period:int32 from_story_full_id:storyFullId is_posted_to_chat_page:Bool protect_content:Bool = Story;'
if (-not (Test-Path $schemaPath) -or -not ([IO.File]::ReadAllText($schemaPath).Contains($postStorySchema))) {
    throw 'The post-success cleanup guard is not matched to the pinned TDLib Story response.'
}

$fixture = @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Controls;
using Amugram.Strings;
using Telegram.Td.Api;
using Windows.Storage;

namespace Telegram.Td.Api {
 public class BaseObject { }
 public class Error : BaseObject { public string Message; public Error(string message) { Message = message; } }
 public class Story : BaseObject { }
}
namespace Amugram.Controls {
 public class DesktopImageCropperState { }
}
namespace Amugram.Controls.DesktopMedia {
 public class SmoothPathBuilder { }
}
namespace Amugram.Strings {
 public static class Resources { public static string ErrorOccurred = "Operation failed"; }
}
namespace Windows.UI.Xaml {
 public enum Visibility { Visible, Collapsed }
}
namespace Windows.Storage {
 public enum StorageDeleteOption { Default, PermanentDelete }
 public sealed class StorageFolder { }
 public sealed class ApplicationData {
  public static ApplicationData Current = new ApplicationData();
  public StorageFolder TemporaryFolder = new StorageFolder();
 }
 public sealed class StorageFile {
  public static TaskCompletionSource<StorageFile> PendingCopy;
  public static StorageFile LastCopy;
  public static int CopyCalls;
  public string FileType = ".jpg";
  public int DeleteCount;
  public Task<StorageFile> CopyAsync(StorageFolder folder, string name) {
   CopyCalls++;
   if (PendingCopy != null) return PendingCopy.Task;
   LastCopy = new StorageFile(); return Task.FromResult(LastCopy);
  }
  public Task DeleteAsync(StorageDeleteOption option) { DeleteCount++; return Task.CompletedTask; }
 }
}
namespace StoryPopupLifecycle {
 using Amugram.Controls.DesktopMedia;
 using Windows.Storage;
 using Windows.UI.Xaml;
 public static class Strings { public static class Resources { public static string ErrorOccurred = "Operation failed"; } }
 public class FeaturePopup { public virtual bool TryGoBack() { return false; } }
 public sealed class Image { public object Source; }
 public sealed class Tools { public object Content; public Visibility Visibility = Visibility.Collapsed; }
 public sealed class Ink { public bool IsHitTestVisible; public SmoothPathBuilder[] Strokes = new SmoothPathBuilder[0]; }
 public sealed class Entities {
  public object Selected; public bool IsHitTestVisible; public void Deselect() { Selected = null; }
  public void Clear() { Selected = null; }
 }
 public sealed class EditorHistory { public int ResetCount; public void Reset() { ResetCount++; } }
 public sealed class StoryPopupProbe : FeaturePopup {
  public bool IsClosed, _editing, _publishing, _postStoryStarted, _postStorySucceeded;
  public int _mediaSelectionVersion;
  public CancellationTokenSource _renderCancellation;
  public readonly HashSet<StorageFile> _temporaryMediaFiles = new HashSet<StorageFile>();
  public readonly SemaphoreSlim _timelineLoadGate = new SemaphoreSlim(1, 1);
  public StorageFile _file, _sourceFile, _music;
  public DesktopImageCropperState _photoCropState;
  public TimeSpan _videoDuration;
  public double _preparedCoverFrameTimestamp;
  public readonly Image _image = new Image();
  public readonly List<Image> _trimImages = new List<Image>();
  public readonly Ink _ink = new Ink();
  public readonly Entities _entities = new Entities();
  public readonly EditorHistory _editorHistory = new EditorHistory();
  public Tools _tools = new Tools();
  public object _selectedTool;
  public int UpdateDrawingHistoryCalls;
  public void Close() { IsClosed = true; CloseEditor(); }
  public void Reopen() { IsClosed = false; }
  public void ReplaceSelection() { _mediaSelectionVersion++; }
  public void UpdateDrawingHistory() { UpdateDrawingHistoryCalls++; }
  public void DisposeRender(CancellationTokenSource source) { DisposeRenderCancellation(source); }
 public Task Cleanup() { return CleanupTemporaryMediaAsync(); }
  public Task<StorageFile> CopySelected(StorageFile file, int version) { return CopySelectedMediaAsync(file, version); }
  public void FinishPost(BaseObject response) { CompletePostStory(response); }
  TRY_GO_BACK
  CLOSE_EDITOR
  COMPLETE_POST
  CLEANUP
  COPY_SELECTED
  DISPOSE_CANCELLATION
 }
 public static class Tests {
  private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
  public static void Run() { RunAsync().GetAwaiter().GetResult(); }
  private static async Task RunAsync() {
   StorageFile.PendingCopy = null; StorageFile.LastCopy = null; StorageFile.CopyCalls = 0;

   var back = new StoryPopupProbe();
   Check(!back.TryGoBack(), "Back consumed navigation when no tool/object was open.");
   back._tools.Content = new object(); back._selectedTool = back._tools.Content;
   back._tools.Visibility = Visibility.Visible; back._ink.IsHitTestVisible = true;
   Check(back.TryGoBack() && back._tools.Content == null && back._selectedTool == null &&
       back._tools.Visibility == Visibility.Collapsed && !back._ink.IsHitTestVisible,
       "Back did not release an open editor tool sheet.");
   Check(!back.TryGoBack(), "Second Back did not return control to page navigation.");
   back._entities.Selected = new object(); back._entities.IsHitTestVisible = true;
   Check(back.TryGoBack() && back._entities.Selected == null && !back._entities.IsHitTestVisible,
       "Back did not dismiss a selected story entity.");

   var active = new StoryPopupProbe();
   var accepted = await active.CopySelected(new StorageFile(), 0);
   Check(accepted != null && ReferenceEquals(accepted, StorageFile.LastCopy), "Active picker copy was rejected.");
   var calls = StorageFile.CopyCalls;
   var alreadyClosed = new StoryPopupProbe { IsClosed = true };
   Check(await alreadyClosed.CopySelected(new StorageFile(), 0) == null && StorageFile.CopyCalls == calls,
       "Closed popup started another file copy.");

   var pendingPopup = new StoryPopupProbe();
   var pendingCopy = new TaskCompletionSource<StorageFile>();
   StorageFile.PendingCopy = pendingCopy;
   var copyTask = pendingPopup.CopySelected(new StorageFile(), 0);
   var orphan = new StorageFile();
   var render = new CancellationTokenSource(); var renderToken = render.Token;
   pendingPopup._renderCancellation = render;
   pendingPopup.Close(); pendingPopup.Reopen();
   pendingCopy.SetResult(orphan); StorageFile.PendingCopy = null;
   Check(await copyTask == null && orphan.DeleteCount == 1, "Late picker copy survived close/reopen.");
   Check(renderToken.IsCancellationRequested, "Closing did not cancel the active render token.");
   pendingPopup.DisposeRender(render);
   Check(pendingPopup._renderCancellation == null, "Disposed render token source remained attached.");
   var disposed = false; try { var unused = render.Token; } catch (ObjectDisposedException) { disposed = true; }
   Check(disposed, "Completed render cancellation source was not disposed.");

   var superseded = new StoryPopupProbe();
   pendingCopy = new TaskCompletionSource<StorageFile>(); StorageFile.PendingCopy = pendingCopy;
   copyTask = superseded.CopySelected(new StorageFile(), 0); orphan = new StorageFile();
   superseded.ReplaceSelection(); pendingCopy.SetResult(orphan); StorageFile.PendingCopy = null;
   Check(await copyTask == null && orphan.DeleteCount == 1, "Superseded media selection retained its late copy.");

   var rejected = new StoryPopupProbe { _postStoryStarted = true };
   var tdlibRejected = false;
   try { rejected.FinishPost(new Error("STORY_REJECTED")); }
   catch (InvalidOperationException ex) { tdlibRejected = ex.Message == "STORY_REJECTED"; }
   Check(tdlibRejected && !rejected._postStoryStarted && !rejected._postStorySucceeded,
       "Definite TDLib rejection did not return the draft to retryable cleanup state.");

   var unexpected = new StoryPopupProbe { _postStoryStarted = true };
   var unexpectedHandled = false;
   try { unexpected.FinishPost(null); }
   catch (InvalidOperationException ex) { unexpectedHandled = ex.Message == "Operation failed"; }
   Check(unexpectedHandled && !unexpected._postStoryStarted && !unexpected._postStorySucceeded,
       "Unexpected TDLib response was treated as successful publication.");

   var uncertain = new StoryPopupProbe { _postStoryStarted = true };
   var uncertainFile = new StorageFile(); uncertain._temporaryMediaFiles.Add(uncertainFile);
   await uncertain.Cleanup();
   Check(uncertainFile.DeleteCount == 0 && uncertain._temporaryMediaFiles.Contains(uncertainFile),
       "Cleanup removed input files while a submitted TDLib upload could still need them.");

   var posted = new StoryPopupProbe { _postStoryStarted = true };
   posted.FinishPost(new Story());
   var postedSource = new StorageFile(); var generated = new StorageFile();
   posted._temporaryMediaFiles.Add(postedSource); posted._temporaryMediaFiles.Add(generated);
   posted._file = posted._sourceFile = postedSource; posted._music = new StorageFile();
   posted._photoCropState = new DesktopImageCropperState(); posted._videoDuration = TimeSpan.FromSeconds(7);
   posted._preparedCoverFrameTimestamp = 2; posted._image.Source = new object();
   posted._trimImages.Add(new Image { Source = new object() }); posted._ink.Strokes = new[] { new SmoothPathBuilder() };
   posted._entities.Selected = new object();
   await posted.Cleanup();
   Check(posted._postStorySucceeded == false && posted._postStoryStarted == false &&
       posted._temporaryMediaFiles.Count == 0 && postedSource.DeleteCount == 1 && generated.DeleteCount == 1,
       "Successful story did not release its temporary source/render files exactly once.");
   Check(posted._file == null && posted._sourceFile == null && posted._music == null && posted._photoCropState == null &&
       posted._videoDuration == TimeSpan.Zero && posted._preparedCoverFrameTimestamp == 0 && posted._image.Source == null &&
       posted._trimImages[0].Source == null && posted._ink.Strokes.Length == 0 && posted._entities.Selected == null,
       "Successful cleanup retained media, preview or editing references.");

   var cancelled = new StoryPopupProbe();
   var cancelFile = new StorageFile(); cancelled._temporaryMediaFiles.Add(cancelFile);
   var cancelSource = new CancellationTokenSource(); var cancelToken = cancelSource.Token;
   cancelled._renderCancellation = cancelSource;
   cancelled.Close();
   Check(cancelToken.IsCancellationRequested && cancelFile.DeleteCount == 1 && cancelled._temporaryMediaFiles.Count == 0,
       "Close did not invalidate active render and clean an unposted draft.");
  }
 }
}
'@

$fixture = $fixture.Replace('TRY_GO_BACK', $tryGoBack)
$fixture = $fixture.Replace('CLOSE_EDITOR', $closeEditor)
$fixture = $fixture.Replace('COMPLETE_POST', $completePost)
$fixture = $fixture.Replace('CLEANUP', $cleanup)
$fixture = $fixture.Replace('COPY_SELECTED', $copySelected)
$fixture = $fixture.Replace('DISPOSE_CANCELLATION', $disposeCancellation)
Add-Type -TypeDefinition $fixture -Language CSharp -ErrorAction Stop
[StoryPopupLifecycle.Tests]::Run()
Write-Output 'PASS: production story editor Back, close/copy cancellation, late-copy deletion, render token disposal, TDLib post result handling, retry-safe retention, and success cleanup executed under C# 7.3 mocks only.'
