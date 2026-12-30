$ErrorActionPreference = 'Stop'

$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsStickersTrendingViewModel.cs'
$baseViewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsStickersViewModelBase.cs'
$schemaMirrorPath = Join-Path $PSScriptRoot 'upstream/td_api.tl'
$tdlibSchemaPath = Join-Path $PSScriptRoot '../../../../TDLib-1.8.67/td/generate/scheme/td_api.tl'
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'

$viewModelSource = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$baseViewModelSource = [IO.File]::ReadAllText((Resolve-Path $baseViewModelPath))
$schemaMirror = [IO.File]::ReadAllText((Resolve-Path $schemaMirrorPath))
$tdlibSchema = [IO.File]::ReadAllText((Resolve-Path $tdlibSchemaPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))

$expectedGetSignature = 'getTrendingStickerSets sticker_type:StickerType offset:int32 limit:int32 = TrendingStickerSets;'
$expectedResponseSignature = 'trendingStickerSets total_count:int32 sets:vector<stickerSetInfo> is_premium:Bool = TrendingStickerSets;'
foreach ($schema in @($schemaMirror, $tdlibSchema)) {
    if (-not $schema.Contains($expectedGetSignature)) { throw 'TDLib schema does not declare the getTrendingStickerSets response as TrendingStickerSets.' }
    if (-not $schema.Contains($expectedResponseSignature)) { throw 'TDLib schema is missing the TrendingStickerSets sets/is_premium payload.' }
}

if ($viewModelSource -notmatch 'result\s+is\s+TrendingStickerSets\s+stickerSets') {
    throw 'The featured-sticker ViewModel does not consume the TDLib TrendingStickerSets response.'
}
if ($viewModelSource -match 'result\s+is\s+StickerSets\s+stickerSets') {
    throw 'The featured-sticker ViewModel still matches the incompatible StickerSets response.'
}
if ($baseViewModelSource -notmatch 'result\s+is\s+TrendingStickerSets\s+stickerSets') {
    throw 'SettingsStickersViewModelBase no longer demonstrates the matching TrendingStickerSets contract.'
}
if ($project -notmatch '<LangVersion>7\.3</LangVersion>') {
    throw 'This project no longer configures C# 7.3; update the compatibility check before relying on it.'
}

# Compile the production ViewModel unchanged against a small TDLib/UI seam, then
# feed its real callback a TrendingStickerSets payload as TDLib 1.8.67 returns.
$fixture = @'
namespace Telegram.Td.Api
{
    using System.Collections.Generic;
    public sealed class StickerTypeRegular { }
    public sealed class GetTrendingStickerSets
    {
        public int Offset { get; private set; }
        public int Limit { get; private set; }
        public GetTrendingStickerSets(StickerTypeRegular stickerType, int offset, int limit) { Offset = offset; Limit = limit; }
    }
    public sealed class StickerSetInfo
    {
        public long Id { get; set; }
        public string Title { get; set; }
    }
    // Kept distinct to catch the former pattern match, which silently ignored this response.
    public sealed class StickerSets { }
    public sealed class TrendingStickerSets
    {
        public IList<StickerSetInfo> Sets { get; private set; }
        public bool IsPremium { get; private set; }
        public TrendingStickerSets(IList<StickerSetInfo> sets, bool isPremium) { Sets = sets; IsPremium = isPremium; }
    }
    public sealed class UpdateTrendingStickerSets { }
}

namespace Amugram.Collections
{
    using System.Collections.ObjectModel;
    using System.Collections.Generic;
    public sealed class MvxObservableCollection<T> : Collection<T>
    {
        public void ReplaceWith(IEnumerable<T> items)
        {
            Clear();
            foreach (var item in items) Add(item);
        }
    }
}

namespace Windows.UI.Xaml.Navigation
{
    public enum NavigationMode { New, Back, Refresh }
}

namespace Amugram.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Navigation;

    public interface IProtoService { void Send(object function, Action<object> callback); }
    public interface ICacheService { }
    public interface ISettingsService { }
    public interface IEventAggregator { void Subscribe(object handler); }
    public interface IHandle<T> { void Handle(T update); }

    public abstract class TLViewModelBase
    {
        protected TLViewModelBase(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
        { ProtoService = protoService; Aggregator = aggregator; }
        public IProtoService ProtoService { get; private set; }
        protected IEventAggregator Aggregator { get; private set; }
        protected void BeginOnUIThread(Action action) { action(); }
        public abstract Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state);
    }
}

namespace TrendingSetsResponseProbe
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Amugram.Services;
    using Amugram.ViewModels.Settings;
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Navigation;

    public sealed class MockProtoService : IProtoService
    {
        public object Response;
        public object LastRequest;
        public void Send(object function, Action<object> callback) { LastRequest = function; callback(Response); }
    }
    public sealed class MockAggregator : IEventAggregator { public void Subscribe(object handler) { } }
    public static class Probe
    {
        public static void Run()
        {
            var service = new MockProtoService
            {
                Response = new TrendingStickerSets(new List<StickerSetInfo>
                {
                    new StickerSetInfo { Id = 101, Title = "First" },
                    new StickerSetInfo { Id = 202, Title = "Second" }
                }, true)
            };
            var viewModel = new SettingsStickersTrendingViewModel(service, null, null, new MockAggregator());
            viewModel.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();

            var request = service.LastRequest as GetTrendingStickerSets;
            if (request == null || request.Offset != 0 || request.Limit != 24) throw new InvalidOperationException("The production request no longer fetches the first 24 featured sets.");
            var response = service.Response as TrendingStickerSets;
            if (response == null || !response.IsPremium) throw new InvalidOperationException("The mock response did not exercise the TDLib is_premium payload.");
            if (viewModel.Items.Count != 2 || viewModel.Items[0].Id != 101 || viewModel.Items[1].Id != 202)
                throw new InvalidOperationException("The production response callback did not populate featured sticker sets.");
        }
    }
}
'@

Add-Type -TypeDefinition ($viewModelSource + "`n" + $fixture) -WarningAction SilentlyContinue
[TrendingSetsResponseProbe.Probe]::Run()
Write-Output 'PASS: TDLib 1.8.67 contract, C# 7.3, production callback populates sets from TrendingStickerSets with is_premium=true.'
