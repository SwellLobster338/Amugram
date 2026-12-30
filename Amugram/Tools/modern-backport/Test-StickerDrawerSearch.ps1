$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Drawers/StickerDrawerViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Method([string]$Signature) {
    $start = $source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find method signature: $Signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for: $Signature" }
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed method body: $Signature"
}

$findStickers = Extract-Method 'public async void FindStickers(string query)'
$handleRecent = Extract-Method 'public void Handle(UpdateRecentStickers update)'
$sameStickerIds = Extract-Method 'private static bool HasSameStickerIds('
$addUniqueSets = Extract-Method 'private void AddUniqueSets('
$addEmojiStickers = Extract-Method 'private void AddEmojiStickers('
$groupStickerRefresh = Extract-Method 'public async void UpdateSupergroupFullInfo('

$searchStart = $source.IndexOf('public class SearchStickerSetsCollection :', [StringComparison]::Ordinal)
if ($searchStart -lt 0) { throw 'SearchStickerSetsCollection was not found.' }
$searchEnd = $source.IndexOf("`n    }", $source.IndexOf('private void AddEmojiStickers(', $searchStart), [StringComparison]::Ordinal)
if ($searchEnd -lt 0) { throw 'Could not isolate SearchStickerSetsCollection source for reset assertions.' }
$searchText = $source.Substring($searchStart, $searchEnd - $searchStart)
if ($searchText -match '\.(Reset|ReplaceWith)\s*\(') { throw 'Sticker search still resets/replaces the whole results collection.' }
if ($searchText -notmatch 'Add\(set\)') { throw 'Sticker set search no longer incrementally adds unique results.' }
if ($searchText -notmatch '_emojiStickerIds\.Add\(sticker\.Id\)') { throw 'Emoji sticker IDs are not tracked across search phases.' }
if ($searchText -notmatch 'MaxEmojiStickerResults\s*=\s*200') { throw 'Emoji search no longer has a 200-item collection bound.' }
if ($searchText -notmatch 'EmojiStickersPerRequest\s*=\s*50') { throw 'Emoji searches no longer bound each request to fifty stickers.' }
if ($searchText -notmatch 'Math\.Min\(EmojiStickersPerRequest, remaining\)') { throw 'Emoji API requests do not honor the remaining collection budget.' }
if ($groupStickerRefresh -notmatch 'Interlocked\.Increment\(ref _groupStickerRequestGeneration\)') { throw 'Group sticker requests do not get a fresh generation.' }
if ([regex]::Matches($groupStickerRefresh, 'generation != Volatile\.Read\(ref _groupStickerRequestGeneration\)').Count -lt 2) { throw 'Stale group sticker replies are not rejected both after await and inside UI dispatch.' }

$fixture = @'
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Linq.Expressions;
using Amugram.Common;
using Telegram.Td.Api;
using Windows.UI.ViewManagement;

namespace Amugram.Common
{
    public static class Constants { public const int TypingTimeout = 90; }
    public static class TdExtensions
    {
        public static StickerSetInfo CreateLegacyStickerSetInfo(long id, string title, string name, bool official, IList<Sticker> stickers) => new StickerSetInfo { Id = id, Title = title, Name = name, Covers = stickers };
        public static StickerSet CreateLegacyStickerSet(long id, string title, string name, bool official, IList<Sticker> stickers, Emojis[] emojis) => new StickerSet { Id = id, Title = title, Name = name, Stickers = stickers, Covers = stickers };
    }
}
namespace Windows.UI.ViewManagement
{
    public sealed class InputLanguageInfo { public string LanguageTag = "en-US"; }
    public sealed class TextServicesInfo { public InputLanguageInfo InputLanguage = new InputLanguageInfo(); }
    public static class CoreTextServicesManager { public static TextServicesInfo GetForCurrentView() => new TextServicesInfo(); }
}
namespace Telegram.Td.Api
{
    public sealed class Sticker { public long Id; }
    public sealed class Stickers { public IList<Sticker> StickersValue; public Stickers(IList<Sticker> values) { StickersValue = values; } }
    public sealed class UpdateRecentStickers { public bool IsAttached; }
    public sealed class GetRecentStickers { public bool IsAttached; public GetRecentStickers(bool attached) { IsAttached = attached; } }
    public sealed class Emojis { }
    public sealed class StickerSet { public long Id; public string Title, Name; public IList<Sticker> Stickers, Covers; }
    public sealed class StickerSetInfo { public long Id; public string Title, Name; public IList<Sticker> Covers; }
}
namespace Amugram.ViewModels.Drawers
{
    public interface IEventAggregator { }
    public static class Logs
    {
        public enum Target { API }
        public static class Logger { public static void Error(Target target, string message, string context) { } }
    }
    public sealed class ProtoService
    {
        public object Response;
        public int Calls;
        public void Send(object request, Action<object> callback) { Calls++; callback(Response); }
    }
    public class MvxObservableCollection<T> : Collection<T> { }
    public sealed class StickerViewModel
    {
        public long Id { get; }
        public StickerViewModel(Sticker sticker) { Id = sticker.Id; }
    }
    public sealed class StickerSetViewModel
    {
        public long Id { get; }
        public IList<StickerViewModel> Stickers { get; set; }
        public int UpdateCalls { get; private set; }
        public int ResetCalls { get; private set; }
        public StickerSetViewModel(ProtoService proto, IEventAggregator aggregator, StickerSetInfo info) { Id = info.Id; Stickers = (info.Covers ?? new List<Sticker>()).Select(x => new StickerViewModel(x)).ToList(); }
        public StickerSetViewModel(ProtoService proto, IEventAggregator aggregator, StickerSet set) { Id = set.Id; Stickers = (set.Stickers ?? new List<Sticker>()).Select(x => new StickerViewModel(x)).ToList(); }
        public StickerSetViewModel(ProtoService proto, IEventAggregator aggregator, StickerSet set, IList<Sticker> covers) { Id = set.Id; Stickers = (covers ?? new List<Sticker>()).Select(x => new StickerViewModel(x)).ToList(); }
        public StickerSetViewModel(ProtoService proto, IEventAggregator aggregator, StickerSetInfo info, StickerSet set) { Id = set.Id; Stickers = (set.Stickers ?? new List<Sticker>()).Select(x => new StickerViewModel(x)).ToList(); }
        public void Update(IEnumerable<Sticker> stickers, bool raise) { UpdateCalls++; if (raise) ResetCalls++; Stickers = stickers.Select(x => new StickerViewModel(x)).ToList(); }
    }
    public sealed class SearchStickerSetsCollection : MvxObservableCollection<StickerSetViewModel>
    {
        private const int MaxEmojiStickerResults = 200;
        private readonly HashSet<long> _stickerSetIds = new HashSet<long>();
        private readonly HashSet<long> _emojiStickerIds = new HashSet<long>();
        private readonly ProtoService _protoService;
        private readonly IEventAggregator _aggregator;
        private readonly CancellationToken _token;
        public string Query { get; }
        public int PhaseZeroLoads { get; private set; }
        public SearchStickerSetsCollection(ProtoService proto, IEventAggregator aggregator, bool masks, string query, string language, CancellationToken token)
        { _protoService = proto; _aggregator = aggregator; Query = query; _token = token; }
        public Task LoadMoreItemsAsync(uint phase) { if (phase == 0 && !_token.IsCancellationRequested) PhaseZeroLoads++; return Task.CompletedTask; }
        public void AddSetsForTest(IEnumerable<StickerSetViewModel> sets) => AddUniqueSets(sets);
        public void AddEmojiForTest(string emoji, Stickers stickers) => AddEmojiStickers(emoji, stickers);
'@ + "`n" + $addUniqueSets + "`n" + $addEmojiStickers + @'
    }
    public sealed class StickerDrawerProbe
    {
        private CancellationTokenSource _stickerSearchCancellation;
        private SearchStickerSetsCollection _searchStickers;
        public readonly ProtoService ProtoService = new ProtoService();
        public readonly IEventAggregator Aggregator = null;
        public readonly MvxObservableCollection<StickerSetViewModel> SavedStickers = new MvxObservableCollection<StickerSetViewModel>();
        public readonly StickerSetViewModel _favoriteSet = new StickerSetViewModel(new ProtoService(), null, new StickerSetInfo());
        public readonly StickerSetViewModel _recentSet = new StickerSetViewModel(new ProtoService(), null, new StickerSetInfo());
        public SearchStickerSetsCollection SearchStickers
        {
            get => _searchStickers;
            set { Set(ref _searchStickers, value); RaisePropertyChanged(() => Stickers); }
        }
        public MvxObservableCollection<StickerSetViewModel> Stickers => SearchStickers ?? SavedStickers;
        private bool Set<T>(ref T field, T value) { field = value; return true; }
        private void RaisePropertyChanged<T>(Expression<Func<T>> property) { }
        private void BeginOnUIThread(Action action) => action();
        __FIND_STICKERS__
        __HANDLE_RECENT__
        __SAME_STICKER_IDS__
    }
    public static class StickerDrawerRegression
    {
        private static Sticker S(long id) => new Sticker { Id = id };
        private static StickerSetViewModel Set(long id) => new StickerSetViewModel(new ProtoService(), null, new StickerSet { Id = id, Stickers = new List<Sticker>() });
        public static async Task Run()
        {
            var drawer = new StickerDrawerProbe();
            drawer.FindStickers("alpha");
            var alpha = drawer.SearchStickers;
            await Task.Delay(15);
            if (alpha.PhaseZeroLoads != 0) throw new Exception("Sticker search did not debounce input.");
            drawer.FindStickers("beta");
            var beta = drawer.SearchStickers;
            await Task.Delay(150);
            if (alpha.PhaseZeroLoads != 0 || beta.PhaseZeroLoads != 1) throw new Exception("An obsolete query loaded or the latest query was lost.");
            drawer.FindStickers("gamma");
            var gamma = drawer.SearchStickers;
            drawer.FindStickers("   ");
            await Task.Delay(150);
            if (gamma.PhaseZeroLoads != 0 || drawer.SearchStickers != null) throw new Exception("Clearing the query did not cancel its pending request.");

            var results = new SearchStickerSetsCollection(drawer.ProtoService, null, false, "sets", "en-US", CancellationToken.None);
            results.AddSetsForTest(new[] { Set(11), Set(11), Set(12), Set(0), Set(-1), null });
            if (results.Count != 2 || results[0].Id != 11 || results[1].Id != 12) throw new Exception("Duplicate sticker-set search results were retained.");
            results.AddEmojiForTest("😀", new Stickers(new List<Sticker> { S(1), S(2) }));
            results.AddEmojiForTest("😃", new Stickers(new List<Sticker> { S(2), S(3) }));
            if (results.Count != 4 || results[2].Stickers.Count != 2 || results[3].Stickers.Count != 1 || results[3].Stickers[0].Id != 3)
                throw new Exception("Emoji sticker results were not deduplicated across search phases.");

            var boundedResults = new SearchStickerSetsCollection(drawer.ProtoService, null, false, "emoji", "en-US", CancellationToken.None);
            boundedResults.AddEmojiForTest("😀", new Stickers(Enumerable.Range(1, 260).Select(x => S(x)).ToList()));
            boundedResults.AddEmojiForTest("😃", new Stickers(Enumerable.Range(261, 60).Select(x => S(x)).ToList()));
            if (boundedResults.Sum(set => set.Stickers.Count) != 200)
                throw new Exception("Emoji result accumulation exceeded the 200-sticker memory bound.");

            drawer._favoriteSet.Stickers = new List<StickerViewModel> { new StickerViewModel(S(2)) };
            var recent = new List<Sticker> { S(2), null, S(1) };
            for (var id = 3; id <= 28; id++) recent.Add(S(id));
            drawer.ProtoService.Response = new Stickers(recent);
            drawer.Handle(new UpdateRecentStickers { IsAttached = false });
            if (drawer.ProtoService.Calls != 1 || drawer._recentSet.Stickers.Count != 20 || drawer._recentSet.Stickers.Any(x => x.Id == 2))
                throw new Exception("Recent stickers were not kept separate from favorites or were not capped at twenty.");
            if (drawer._recentSet.Stickers[0].Id != 1 || drawer._recentSet.Stickers.Any(x => x == null))
                throw new Exception("Recent sticker order/null filtering was not preserved.");
            var updates = drawer._recentSet.UpdateCalls;
            var resets = drawer._recentSet.ResetCalls;
            drawer.Handle(new UpdateRecentStickers { IsAttached = false });
            if (drawer._recentSet.UpdateCalls != updates || drawer._recentSet.ResetCalls != resets)
                throw new Exception("An identical recent-sticker result rebuilt the observable collection.");
            drawer.Handle(new UpdateRecentStickers { IsAttached = true });
            if (drawer.ProtoService.Calls != 2) throw new Exception("Attached recent stickers triggered an unnecessary request.");
        }
    }
}
'@

$fixture = $fixture.Replace('__FIND_STICKERS__', $findStickers).Replace('__HANDLE_RECENT__', $handleRecent).Replace('__SAME_STICKER_IDS__', $sameStickerIds)
Add-Type -TypeDefinition $fixture -Language CSharp
[Amugram.ViewModels.Drawers.StickerDrawerRegression]::Run().GetAwaiter().GetResult() | Out-Null
'PASS: sticker search debounces and cancels stale queries, deduplicates sets and emoji stickers, filters favorites from bounded recent stickers, and avoids rebuilding unchanged collections.'
