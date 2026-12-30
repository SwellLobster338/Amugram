$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.Modern.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$start = $source.IndexOf('    internal sealed class ProfileAudioList')
if ($start -lt 0) { throw 'ProfileAudioList was not found.' }
$open = $source.IndexOf('{', $start)
$end = $open + 1
$depth = 1
while ($depth -gt 0 -and $end -lt $source.Length) {
    if ($source[$end] -eq '{') { $depth++ }
    if ($source[$end] -eq '}') { $depth-- }
    $end++
}
if ($depth -ne 0) { throw 'ProfileAudioList braces are unbalanced.' }
$type = $source.Substring($start, $end - $start)

$stub = @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
namespace Telegram.Td.Api { }
namespace Amugram.Common { }
namespace Amugram.Controls { }
namespace Amugram.Views.Popups { }
namespace Windows.ApplicationModel.DataTransfer {
 public enum DataPackageOperation { None, Move }
 public class DataPackage { public Dictionary<string, object> Properties = new Dictionary<string, object>(); public DataPackageOperation RequestedOperation; }
 public class DataPackageView { public Dictionary<string, object> Properties = new Dictionary<string, object>(); }
}
class UIElement { }
class DragStartingEventArgs : EventArgs { public bool Cancel; public Windows.ApplicationModel.DataTransfer.DataPackage Data = new Windows.ApplicationModel.DataTransfer.DataPackage(); }
class TestPoint { public double Y; public TestPoint(double y) { Y=y; } }
class DragEventArgs : EventArgs { public bool Handled=false; public Windows.ApplicationModel.DataTransfer.DataPackageOperation AcceptedOperation=Windows.ApplicationModel.DataTransfer.DataPackageOperation.None; public Windows.ApplicationModel.DataTransfer.DataPackageView DataView=null; public double PositionY=0; public TestPoint GetPosition(UIElement element) { return new TestPoint(PositionY); } }
delegate void DragStartingEventHandler(UIElement sender, DragStartingEventArgs args);
enum Visibility { Visible, Collapsed }
enum Symbol { More, Play }
enum ContentDialogResult { None, Primary }
class Button : UIElement { public object ContextFlyout; public object Content; public object Tag; public Visibility Visibility; public Func<Task> Click; public bool CanDrag, AllowDrop; public double ActualHeight=48; public event DragStartingEventHandler DragStarting; public event EventHandler<DragEventArgs> DragOver, Drop; public void RaiseDragStarting(DragStartingEventArgs e) { DragStarting?.Invoke(this,e); } public void RaiseDragOver(DragEventArgs e) { DragOver?.Invoke(this,e); } public void RaiseDrop(DragEventArgs e) { Drop?.Invoke(this,e); } }
class Label { public Visibility Visibility; public string Text; }
class Panel { public List<object> Children = new List<object>(); }
class MenuFlyout { public List<MenuFlyoutItem> Items = new List<MenuFlyoutItem>(); }
class MenuFlyoutItem { public string Text; public event EventHandler Click; public void Invoke() { if (Click != null) Click(this, EventArgs.Empty); } }
class MessagePopup { public static ContentDialogResult Answer = ContentDialogResult.Primary; public static Task<ContentDialogResult> ShowAsync(string m, string t, string p, string s = null) { return Task.FromResult(Answer); } }
class Options { public long MyId = 42; }
class InputFileId { public int Id; public InputFileId(int id) { Id = id; } }
class InputAudio { public InputFileId File; public InputAudio(InputFileId f, object thumb, int d, string t, string p) { File = f; } }
class AddProfileAudio { public InputAudio Audio; public AddProfileAudio(InputAudio a) { Audio = a; } }
class SetProfileAudioPosition { public int Id, After; public SetProfileAudioPosition(int id, int after) { Id = id; After = after; } }
class RemoveProfileAudio { public int Id; public RemoveProfileAudio(int id) { Id = id; } }
class Ok { }
class Error { public string Message = "mock error"; }
class Audio { public File AudioValue; public string Title, FileName = "track.mp3", Performer; public int Duration; }
class File { public int Id; }
class Message { public long Id, ChatId; public object Content; }
class MessageAudio { public MessageAudio(Audio a, FormattedText f) { } }
class FormattedText { public FormattedText(string t, TextEntity[] e) { } }
class TextEntity { }
class GetUserProfileAudios { public long UserId; public int Offset, Limit; public GetUserProfileAudios(long u, int o, int l) { UserId = u; Offset = o; Limit = l; } }
class Audios { public List<Audio> AudiosValue; public int TotalCount; }
namespace Amugram.Services {
    interface IProtoService { int SessionId { get; } Options Options { get; } }
    interface IPlaybackService { void Enqueue(Message m); void Enqueue(IList<Message> q, Message selected); Guid EnqueueProfileAudio(IList<Message> q, Message selected); bool TryAppendProfileAudioPage(Guid token, IList<Message> q); }
}
class Service : Amugram.Services.IProtoService {
    public int SessionId { get { return 1; } }
    public Options Options { get; set; } = new Options();
    public List<int> QueryOffsets = new List<int>();
    public List<SetProfileAudioPosition> Positions = new List<SetProfileAudioPosition>();
    public List<object> Operations = new List<object>();
    public List<Audio> ServerTracks = new List<Audio>();
    public Func<SetProfileAudioPosition, object> SetReply;
    public Func<GetUserProfileAudios, object> QueryReply;
    public int DelayedOffset = -1;
    public TaskCompletionSource<object> DelayedQuery;
    public TaskCompletionSource<bool> QueryStarted = new TaskCompletionSource<bool>();
    public Task<object> Send(object request) {
        var query = request as GetUserProfileAudios;
        if (query != null) {
            QueryOffsets.Add(query.Offset);
            if (QueryReply != null) {
                var reply = QueryReply(query);
                if (reply != null) return Task.FromResult(reply);
            }
            if (DelayedQuery != null && query.Offset == DelayedOffset) {
                var delayed = DelayedQuery;
                DelayedQuery = null;
                QueryStarted.TrySetResult(true);
                return delayed.Task;
            }
            return Task.FromResult<object>(new Audios { TotalCount = ServerTracks.Count, AudiosValue = ServerTracks.Skip(query.Offset).Take(query.Limit).ToList() });
        }
        var position = request as SetProfileAudioPosition;
        if (position != null) {
            Positions.Add(position);
            var reply = SetReply == null ? (object)new Ok() : SetReply(position);
            if (reply is Error error) throw new InvalidOperationException(error.Message);
            if (reply is Ok) ApplyPosition(position);
            return Task.FromResult(reply);
        }
        var remove = request as RemoveProfileAudio;
        if (remove != null) {
            Operations.Add(remove);
            ServerTracks.RemoveAll(x => x?.AudioValue?.Id == remove.Id);
            return Task.FromResult<object>(new Ok());
        }
        Operations.Add(request);
        return Task.FromResult<object>(new Ok());
    }
    public void ExternalReorder(int id, int after) { ApplyPosition(new SetProfileAudioPosition(id, after)); }
    public void ExternalRemove(int id) { ServerTracks.RemoveAll(x => x?.AudioValue?.Id == id); }
    private void ApplyPosition(SetProfileAudioPosition position) {
        var moving = ServerTracks.FirstOrDefault(x => x.AudioValue.Id == position.Id);
        if (moving == null) throw new Exception("Mock server could not find the moving track.");
        ServerTracks.Remove(moving);
        var target = position.After == 0 ? -1 : ServerTracks.FindIndex(x => x.AudioValue.Id == position.After);
        if (position.After != 0 && target < 0) throw new Exception("Mock server could not find the after track.");
        ServerTracks.Insert(target + 1, moving);
    }
}
class Player : Amugram.Services.IPlaybackService { public void Enqueue(Message m) { } public void Enqueue(IList<Message> q, Message selected) { } public Guid EnqueueProfileAudio(IList<Message> q, Message selected) { return Guid.NewGuid(); } public bool TryAppendProfileAudioPage(Guid token, IList<Message> q) { return true; } }
class TLContainer { public static TLContainer Current = new TLContainer(); public Player Player = new Player(); public T Resolve<T>(int id) { return (T)(object)Player; } }
static class Strings {
    public static class Resources { public static string Delete { get { return "Delete"; } } public static string Cancel { get { return "Cancel"; } } public static string OK { get { return "OK"; } } public static string SharedMusicTab { get { return "Music"; } } public static string Loading { get { return "Loading"; } } public static string Retry { get { return "Retry"; } } }
    public static class Additional { public static Loader Resource = new Loader(); }
    public class Loader { public string GetString(string key) { return key; } }
}
class ModernFeaturePopup {
    public string Title;
    protected Amugram.Services.IProtoService Service;
    public Panel Panel = new Panel();
    public Label Status = new Label();
    protected bool IsClosed;
    public event EventHandler Opened;
    public ModernFeaturePopup(Amugram.Services.IProtoService s, string title) { Service = s; Title = title; }
    protected Button Action(Symbol symbol, string label, Func<Task> click) { var b = new Button { Content = label, Click = click }; Panel.Children.Add(b); return b; }
    protected async Task<object> Request(object request) {
        var result = await ((Service)Service).Send(request);
        if (result is Error error) throw new InvalidOperationException(error.Message);
        return result;
    }
    public void Close() { IsClosed = true; }
    public void Open() { if (Opened != null) Opened(this, EventArgs.Empty); }
}
namespace Windows.UI.Xaml { }
'@

$checks = @'
public static class ProfileMusicOrderingProbe {
    private static Audio Audio(int id) { return new Audio { AudioValue = new File { Id = id }, Title = "Track " + id, Performer = "Artist", Duration = 125 }; }
    private static ProfileAudioList Create(Service service) { var p = new ProfileAudioList(service, 42, Audio(1)); Load(p).GetAwaiter().GetResult(); return p; }
    private static Task Load(ProfileAudioList p) { return (Task)typeof(ProfileAudioList).GetMethod("LoadAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null).Invoke(p, null); }
    private static Task Move(ProfileAudioList p, int fileId, int direction) { return (Task)typeof(ProfileAudioList).GetMethod("MoveAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(p, new object[] { fileId, direction }); }
    private static List<int> VisibleIds(ProfileAudioList p) {
        var list = (List<Message>)typeof(ProfileAudioList).GetField("_tracks", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(p);
        return list.Select(x => (int)-x.Id).ToList();
    }
    private static int Offset(ProfileAudioList p) { return (int)typeof(ProfileAudioList).GetField("_offset", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(p); }
    private static Button TrackButtonAt(ProfileAudioList p, int index) { return p.Panel.Children.OfType<Button>().Where(x => x.ContextFlyout != null).ElementAt(index); }
    private static int DropAfter(ProfileAudioList p, int movingId, int targetId, int movingPosition, int targetPosition, bool afterTarget) { return (int)typeof(ProfileAudioList).GetMethod("GetDropAfterFileId", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(p, new object[] { movingId, targetId, movingPosition, targetPosition, afterTarget }); }
    private static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
    private static List<Audio> Tracks(params int[] ids) { return ids.Select(Audio).ToList(); }
    public static async Task Run() {
        var service = new Service { ServerTracks = Tracks(1, 2, 3) };
        var list = Create(service);
        Assert(Offset(list) == 3 && VisibleIds(list).SequenceEqual(new[] { 1, 2, 3 }), "Initial seed was duplicated or server offset was not preserved.");
        var third = TrackButtonAt(list, 2);
        Assert(third.CanDrag && third.AllowDrop && (int)third.Tag == 3, "Owner track row is not a draggable drop target with its file identity.");
        var dragStart = new DragStartingEventArgs(); third.RaiseDragStarting(dragStart);
        Assert(!dragStart.Cancel && dragStart.Data.Properties.ContainsKey("Amugram.ProfileAudioFileId") && (int)dragStart.Data.Properties["Amugram.ProfileAudioFileId"] == 3 && dragStart.Data.RequestedOperation == Windows.ApplicationModel.DataTransfer.DataPackageOperation.Move, "Drag did not carry the selected profile track as an internal move.");
        Assert(DropAfter(list, 3, 1, 2, 0, false) == 0, "Dropping before the first track should move to the beginning.");
        Assert(DropAfter(list, 1, 3, 0, 2, false) == 2, "Dropping before a later track should use its predecessor after removal.");
        Assert(DropAfter(list, 1, 3, 0, 2, true) == 3, "Dropping after a later track should use that track as predecessor.");
        Assert(DropAfter(list, 3, 1, 2, 0, true) == 1, "Dropping after an earlier track should use it as predecessor.");
        var thirdMenu = (MenuFlyout)third.ContextFlyout;
        Assert(thirdMenu.Items.Count == 5 && thirdMenu.Items[2].Text == "ProfileMusicMoveUp" && thirdMenu.Items[3].Text == "ProfileMusicMoveDown", "Owner menu is missing localized movement actions.");
        thirdMenu.Items[2].Invoke();
        Assert(service.Positions.Count == 1 && service.Positions[0].Id == 3 && service.Positions[0].After == 1, "Move up did not use the full server predecessor index.");
        Assert(VisibleIds(list).SequenceEqual(new[] { 1, 3, 2 }), "Successful Ok response did not refresh the server order.");
        var second = TrackButtonAt(list, 2);
        ((MenuFlyout)second.ContextFlyout).Items[1].Invoke();
        Assert(service.Positions.Count == 2 && service.Positions[1].Id == 2 && service.Positions[1].After == 0, "Existing Move first action was not preserved.");
        Assert(VisibleIds(list).SequenceEqual(new[] { 2, 1, 3 }), "Move first did not refresh after Ok.");

        var dragService = new Service { ServerTracks = Tracks(1, 2, 3) };
        var dragList = Create(dragService);
        var dragData = new Windows.ApplicationModel.DataTransfer.DataPackageView();
        dragData.Properties["Amugram.ProfileAudioFileId"] = 1;
        var dragOver = new DragEventArgs { DataView = dragData };
        TrackButtonAt(dragList, 2).RaiseDragOver(dragOver);
        Assert(dragOver.AcceptedOperation == Windows.ApplicationModel.DataTransfer.DataPackageOperation.Move, "Track rows did not accept a valid owner reorder drag.");
        var drop = new DragEventArgs { DataView = dragData, PositionY = 0 };
        TrackButtonAt(dragList, 2).RaiseDrop(drop);
        Assert(drop.Handled && dragService.Positions.Count == 1 && dragService.Positions[0].Id == 1 && dragService.Positions[0].After == 2, "Drop-before-target did not issue TDLib position after the target's predecessor.");
        Assert(VisibleIds(dragList).SequenceEqual(new[] { 2, 1, 3 }), "Successful drag reorder did not reload authoritative server order.");

        var noOpDragService = new Service { ServerTracks = Tracks(1, 2, 3) };
        var noOpDragList = Create(noOpDragService);
        var noOpData = new Windows.ApplicationModel.DataTransfer.DataPackageView();
        noOpData.Properties["Amugram.ProfileAudioFileId"] = 1;
        var noOpDrop = new DragEventArgs { DataView = noOpData, PositionY = 0 };
        TrackButtonAt(noOpDragList, 1).RaiseDrop(noOpDrop);
        Assert(noOpDrop.Handled && noOpDragService.Positions.Count == 0 && VisibleIds(noOpDragList).SequenceEqual(new[] { 1, 2, 3 }),
            "Dropping a track before its current successor sent an unnecessary server reorder.");

        var afterTargetService = new Service { ServerTracks = Tracks(1, 2, 3, 4) };
        var afterTargetList = Create(afterTargetService);
        var afterTargetData = new Windows.ApplicationModel.DataTransfer.DataPackageView();
        afterTargetData.Properties["Amugram.ProfileAudioFileId"] = 4;
        var afterTargetDrop = new DragEventArgs { DataView = afterTargetData, PositionY = 48 };
        TrackButtonAt(afterTargetList, 1).RaiseDrop(afterTargetDrop);
        Assert(afterTargetDrop.Handled && afterTargetService.Positions.Count == 1 &&
            afterTargetService.Positions[0].Id == 4 && afterTargetService.Positions[0].After == 2 &&
            VisibleIds(afterTargetList).SequenceEqual(new[] { 1, 2, 4, 3 }),
            "Drop-after-target did not preserve the authoritative server order.");

        var beginningService = new Service { ServerTracks = Tracks(1, 2, 3) };
        var beginningList = Create(beginningService);
        var beginningData = new Windows.ApplicationModel.DataTransfer.DataPackageView();
        beginningData.Properties["Amugram.ProfileAudioFileId"] = 3;
        var beginningDrop = new DragEventArgs { DataView = beginningData, PositionY = 0 };
        TrackButtonAt(beginningList, 0).RaiseDrop(beginningDrop);
        Assert(beginningDrop.Handled && beginningService.Positions.Count == 1 &&
            beginningService.Positions[0].Id == 3 && beginningService.Positions[0].After == 0 &&
            VisibleIds(beginningList).SequenceEqual(new[] { 3, 1, 2 }),
            "Drop-before-first did not move the track to the start.");

        try {
            var queryGate = new TaskCompletionSource<object>();
            var delayed = new Service { ServerTracks = Tracks(1, 2, 3), DelayedOffset = 0,
                DelayedQuery = queryGate };
            var delayedList = new ProfileAudioList(delayed, 42, null);
            var pendingLoad = Load(delayedList);
            await delayed.QueryStarted.Task;
            var pendingMove = Move(delayedList, 3, -1);
            Assert(delayed.Positions.Count == 0, "Mutation bypassed the active first-page request.");
            await Load(delayedList);
            var rejectedMove = Move(delayedList, 2, -1);
            await rejectedMove;
            Assert(delayed.QueryOffsets.SequenceEqual(new[] { 0 }) && delayed.Positions.Count == 0,
                "Concurrent load or second mutation was not rejected while the first load/mutation was active.");
            queryGate.TrySetResult(new Audios { TotalCount = delayed.ServerTracks.Count, AudiosValue = delayed.ServerTracks.ToList() });
            await Task.WhenAll(pendingLoad, pendingMove);
            Assert(delayed.Positions.Count == 1 && delayed.Positions[0].Id == 3 && delayed.Positions[0].After == 1,
                "Mutation did not resume against the loaded full server index.");
            Assert(delayed.ServerTracks.Select(x => x.AudioValue.Id).SequenceEqual(new[] { 1, 3, 2 }) &&
                VisibleIds(delayedList).SequenceEqual(new[] { 1, 3, 2 }) &&
                delayed.QueryOffsets.SequenceEqual(new[] { 0, 0 }),
                "Successful mutation after the delayed load did not fetch and display the authoritative server order.");
        } catch (Exception ex) { throw new Exception("Delayed load/mutation scenario failed: " + ex, ex); }

        var refreshError = new Service { ServerTracks = Tracks(1, 2, 3) };
        refreshError.QueryReply = query => query.Offset == 0 && refreshError.QueryOffsets.Count == 2 ? (object)new Error() : null;
        var refreshErrorList = Create(refreshError);
        await Move(refreshErrorList, 3, -1);
        Assert(refreshError.Positions.Count == 1 && refreshError.ServerTracks.Select(x => x.AudioValue.Id).SequenceEqual(new[] { 1, 3, 2 }),
            "Refresh-error scenario did not confirm the reorder before the failed reload.");
        var moreField = typeof(ProfileAudioList).GetField("_more", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var retryButton = (Button)moreField.GetValue(refreshErrorList);
        var statusField = typeof(ModernFeaturePopup).GetField("Status", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        var status = (Label)statusField.GetValue(refreshErrorList);
        Assert(Offset(refreshErrorList) == 0 && VisibleIds(refreshErrorList).Count == 0 &&
            retryButton.Visibility == Visibility.Visible && (string)retryButton.Content == "Retry" && status.Visibility == Visibility.Visible,
            "Failed post-Ok refresh left an empty popup without visible error status and Retry.");
        await retryButton.Click();
        Assert(refreshError.QueryOffsets.SequenceEqual(new[] { 0, 0, 0 }) &&
            VisibleIds(refreshErrorList).SequenceEqual(new[] { 1, 3, 2 }) && status.Visibility == Visibility.Collapsed,
            "Retry after a failed post-Ok refresh did not reload and display the authoritative server order.");

        var failed = new Service { ServerTracks = Tracks(1, 2, 3), SetReply = x => new Error() };
        var failedList = Create(failed);
        TrackButtonAt(failedList, 2).ContextFlyout.AsMenu().Items[2].Invoke();
        Assert(failed.Positions.Count == 1 && failed.ServerTracks.Select(x => x.AudioValue.Id).SequenceEqual(new[] { 1, 2, 3 }), "Failed server response changed remote order.");
        Assert(VisibleIds(failedList).SequenceEqual(new[] { 1, 2, 3 }) && Offset(failedList) == 3, "Failed response changed local order or pagination state.");

        var unconfirmed = new Service { ServerTracks = Tracks(1, 2, 3), SetReply = x => new object() };
        var unconfirmedList = Create(unconfirmed);
        var queryCount = unconfirmed.QueryOffsets.Count;
        TrackButtonAt(unconfirmedList, 2).ContextFlyout.AsMenu().Items[2].Invoke();
        Assert(unconfirmed.Positions.Count == 1 && unconfirmed.QueryOffsets.Count == queryCount, "A non-Ok reply was treated as a successful move and refreshed the list.");
        Assert(VisibleIds(unconfirmedList).SequenceEqual(new[] { 1, 2, 3 }), "An unconfirmed move changed local track order.");

        var ids = Enumerable.Range(1, 22).ToArray();
        var paged = new Service { ServerTracks = Tracks(ids) };
        var pagedList = Create(paged);
        Assert(Offset(pagedList) == 20 && paged.QueryOffsets.SequenceEqual(new[] { 0 }), "First page did not use the raw server count.");
        var twentieth = TrackButtonAt(pagedList, 19);
        ((MenuFlyout)twentieth.ContextFlyout).Items[3].Invoke();
        Assert(paged.Positions.Count == 1 && paged.Positions[0].Id == 20 && paged.Positions[0].After == 21, "Move down at a page boundary did not load/use the next server index.");
        Assert(paged.QueryOffsets.Contains(20) && VisibleIds(pagedList)[19] == 21 && VisibleIds(pagedList)[20] == 20, "Boundary move did not retain/reload the complete loaded range.");
        var countBeforeBoundary = paged.Positions.Count;
        ((MenuFlyout)TrackButtonAt(pagedList, 0).ContextFlyout).Items[2].Invoke();
        ((MenuFlyout)TrackButtonAt(pagedList, 21).ContextFlyout).Items[3].Invoke();
        Assert(paged.Positions.Count == countBeforeBoundary, "Move actions sent a request beyond the first/last boundary.");

        var pageError = new Service { ServerTracks = Tracks(Enumerable.Range(1, 22).ToArray()),
            QueryReply = query => query.Offset == 20 ? (object)new Error() : null };
        var pageErrorList = Create(pageError);
        var orderBeforeError = VisibleIds(pageErrorList).ToArray();
        var mutationCountBeforeError = pageError.Positions.Count;
        await Move(pageErrorList, 20, 1);
        Assert(pageError.QueryOffsets.SequenceEqual(new[] { 0, 20 }), "Move did not encounter the injected next-page error.");
        Assert(pageError.Positions.Count == mutationCountBeforeError &&
            pageError.ServerTracks.Select(x => x.AudioValue.Id).SequenceEqual(Enumerable.Range(1, 22)),
            "Failed next-page load still sent a reorder request or changed server order.");
        Assert(Offset(pageErrorList) == 20 && VisibleIds(pageErrorList).SequenceEqual(orderBeforeError),
            "Failed next-page load changed the local order or pagination index.");

        // A cached profile-row seed can become stale while the popup is unopened:
        // another client reorders, removes, and reorders the list before this fetch.
        var staleSeedService = new Service { ServerTracks = Tracks(1, 2, 3, 4, 5) };
        staleSeedService.ExternalReorder(3, 0);
        staleSeedService.ExternalRemove(1);
        staleSeedService.ExternalReorder(2, 0);
        var staleSeedList = new ProfileAudioList(staleSeedService, 42, Audio(1));
        Assert(VisibleIds(staleSeedList).SequenceEqual(new[] { 1 }), "The stale cached seed was not present before the popup's authoritative load.");
        await Load(staleSeedList);
        Assert(Offset(staleSeedList) == 4 && VisibleIds(staleSeedList).SequenceEqual(new[] { 2, 3, 4, 5 }),
            "Offset-zero server data did not replace the stale cache seed and rebuild server positions.");
        await Move(staleSeedList, 4, -1);
        Assert(staleSeedService.Positions.Last().Id == 4 && staleSeedService.Positions.Last().After == 2 &&
            staleSeedService.ServerTracks.Select(x => x.AudioValue.Id).SequenceEqual(new[] { 2, 4, 3, 5 }) &&
            VisibleIds(staleSeedList).SequenceEqual(new[] { 2, 4, 3, 5 }),
            "First reorder after stale-seed replacement used the wrong server neighbor.");
        MessagePopup.Answer = ContentDialogResult.Primary;
        ((MenuFlyout)TrackButtonAt(staleSeedList, 1).ContextFlyout).Items[4].Invoke();
        Assert(staleSeedService.Operations.OfType<RemoveProfileAudio>().Any(x => x.Id == 4) &&
            staleSeedService.ServerTracks.Select(x => x.AudioValue.Id).SequenceEqual(new[] { 2, 3, 5 }) &&
            VisibleIds(staleSeedList).SequenceEqual(new[] { 2, 3, 5 }),
            "Delete after stale-seed replacement did not update and reload the authoritative list.");
        await Move(staleSeedList, 5, -1);
        Assert(staleSeedService.Positions.Last().Id == 5 && staleSeedService.Positions.Last().After == 2 &&
            staleSeedService.ServerTracks.Select(x => x.AudioValue.Id).SequenceEqual(new[] { 2, 5, 3 }) &&
            VisibleIds(staleSeedList).SequenceEqual(new[] { 2, 5, 3 }),
            "Reorder after delete did not use the refreshed full server index.");

        var otherService = new Service { Options = new Options { MyId = 99 }, ServerTracks = Tracks(1, 2) };
        var other = Create(otherService);
        Assert(((MenuFlyout)TrackButtonAt(other, 0).ContextFlyout).Items.Count == 1, "Other users received owner reorder/delete actions.");

        MessagePopup.Answer = ContentDialogResult.None;
        var removeCount = service.Operations.Count;
        ((MenuFlyout)TrackButtonAt(list, 0).ContextFlyout).Items[4].Invoke();
        Assert(service.Operations.Count == removeCount, "Cancelled delete sent a request.");
    }
}
static class MenuTestExtensions { public static MenuFlyout AsMenu(this object value) { return (MenuFlyout)value; } }
'@

Add-Type -TypeDefinition ($stub + $type + $checks)
try { [void][ProfileMusicOrderingProbe]::Run().GetAwaiter().GetResult() }
catch {
    throw $_.Exception
}

foreach ($language in @('en', 'ru')) {
    $resourcePath = Join-Path $PSScriptRoot "../../Amugram/Strings/$language/Additional.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
    foreach ($key in @('ProfileMusicMoveUp', 'ProfileMusicMoveDown')) {
        if (@($resources.root.data | Where-Object { $_.name -eq $key }).Count -ne 1) { throw "$language resource $key is missing or duplicated." }
    }
}

'PASS: production ProfileAudioList logic serializes delayed loads and mutations, retries failed post-Ok refreshes, replaces stale cache seeds, and preserves authoritative order.'
