using System;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Amugram.Collections;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.Foundation;
using Windows.UI.Xaml.Data;

namespace Amugram.ViewModels.Settings
{
    public class SettingsStickersTrendingViewModel : TLViewModelBase, IHandle<UpdateTrendingStickerSets>
    {
        public SettingsStickersTrendingViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = new ItemsCollection(protoService);
            Aggregator.Subscribe(this);
        }

        public ItemsCollection Items { get; }

        public void Handle(UpdateTrendingStickerSets update)
        {
            if (update.StickerType is StickerTypeRegular && update.StickerSets != null)
                BeginOnUIThread(() => Items.ApplyPrefix(update.StickerSets));
        }

        public class ItemsCollection : MvxObservableCollection<StickerSetInfo>, ISupportIncrementalLoading
        {
            private const int PageSize = 24;
            private readonly IProtoService _proto;
            private int _offset;
            private int _generation;
            private bool _hasMore = true;
            private bool _loading;
            private bool _failed;
            private bool _loaded;

            public ItemsCollection(IProtoService proto) => _proto = proto;

            public bool HasMoreItems => _hasMore && !_failed;
            public bool IsInitialLoading => _loading && Count == 0;
            public bool IsLoadingMore => _loading && Count > 0;
            public bool IsEmpty => _loaded && !_loading && !_failed && Count == 0;
            public bool ShowInitialError => _failed && Count == 0;
            public bool ShowMoreError => _failed && Count > 0;

            public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
            {
                return AsyncInfo.Run(async token =>
                {
                    if (_loading || !HasMoreItems) return new LoadMoreItemsResult();
                    var generation = _generation;
                    _loading = true;
                    NotifyState();
                    try
                    {
                        uint added = 0;
                        do
                        {
                            var result = await _proto.SendAsync(new GetTrendingStickerSets(new StickerTypeRegular(), _offset, PageSize));
                            if (generation != _generation || token.IsCancellationRequested) return new LoadMoreItemsResult();
                            if (!(result is TrendingStickerSets page) || page.Sets == null)
                            {
                                _failed = true;
                                return new LoadMoreItemsResult();
                            }

                            _loaded = true;
                            // TDLib may return fewer than PageSize before reaching TotalCount.
                            var position = _offset;
                            _offset += page.Sets.Count;
                            _hasMore = page.Sets.Count > 0 && _offset < page.TotalCount;
                            foreach (var set in page.Sets)
                            {
                                if (set != null && Place(set, position)) added++;
                                position++;
                            }
                            if (!_hasMore)
                                while (Count > _offset) RemoveAt(Count - 1);
                        } while (added == 0 && _hasMore);
                        return new LoadMoreItemsResult { Count = added };
                    }
                    catch (Exception ex)
                    {
                        if (generation == _generation && !token.IsCancellationRequested)
                        {
                            Logs.Logger.Warning(Logs.Target.API, ex.Message);
                            _failed = true;
                        }
                        return new LoadMoreItemsResult();
                    }
                    finally
                    {
                        if (generation == _generation)
                        {
                            _loading = false;
                            NotifyState();
                        }
                    }
                });
            }

            public void ApplyPrefix(TrendingStickerSets prefix)
            {
                if (prefix.Sets == null) return;
                var unchanged = prefix.TotalCount > 0 && prefix.Sets.Count <= Count && prefix.Sets.Select((set, index) => set != null && this[index].Id == set.Id).All(match => match);
                if (unchanged)
                {
                    _hasMore = _offset < prefix.TotalCount;
                    NotifyState();
                    return;
                }
                _generation++;
                _loading = false;
                _failed = false;
                _loaded = true;
                var position = 0;
                foreach (var set in prefix.Sets)
                {
                    if (set != null) Place(set, position);
                    position++;
                }
                _offset = prefix.Sets.Count;
                _hasMore = _offset > 0 && _offset < prefix.TotalCount;
                if (!_hasMore)
                    while (Count > _offset) RemoveAt(Count - 1);
                NotifyState();
            }

            private bool Place(StickerSetInfo set, int position)
            {
                var index = -1;
                for (var i = 0; i < Count; i++)
                    if (this[i].Id == set.Id) { index = i; break; }
                if (index == position) return false;
                if (index >= 0)
                {
                    Move(index, Math.Min(position, Count - 1));
                    return false;
                }
                Insert(Math.Min(position, Count), set);
                return true;
            }

            public async Task RetryAsync()
            {
                if (!_failed || _loading) return;
                _failed = false;
                NotifyState();
                await LoadMoreItemsAsync(PageSize);
            }

            private void NotifyState()
            {
                RaisePropertyChanged(nameof(HasMoreItems));
                RaisePropertyChanged(nameof(IsInitialLoading));
                RaisePropertyChanged(nameof(IsLoadingMore));
                RaisePropertyChanged(nameof(IsEmpty));
                RaisePropertyChanged(nameof(ShowInitialError));
                RaisePropertyChanged(nameof(ShowMoreError));
            }
        }
    }
}
