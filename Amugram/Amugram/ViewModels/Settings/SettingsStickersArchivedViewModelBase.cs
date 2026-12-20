using System;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Services;
using Windows.Foundation;
using Windows.UI.Xaml.Data;

namespace Amugram.ViewModels.Settings
{
    public abstract class SettingsStickersArchivedViewModelBase : TLViewModelBase
    {
        public SettingsStickersArchivedViewModelBase(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, bool masks)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = new ItemsCollection(protoService, masks);
        }

        public ItemsCollection Items { get; private set; }

        public class ItemsCollection : MvxObservableCollection<StickerSetInfo>, ISupportIncrementalLoading
        {
            private const int PageSize = 20;
            private readonly IProtoService _protoService;
            private readonly bool _masks;
            private long _nextOffset;
            private bool _hasMoreItems = true;
            private bool _isLoading;
            private bool _loadFailed;
            private bool _loaded;

            public ItemsCollection(IProtoService protoService, bool masks)
            {
                _protoService = protoService;
                _masks = masks;
            }

            //public override async Task<IList<TLMessagesStickerSet>> LoadDataAsync()
            //{
            //    var offset = Count == 0 ? 0 : this[Count - 1].Set.Id;
            //    var limit = 15;
            //    var masks = _type == StickerType.Mask;

            //    var response = await _protoService.GetArchivedStickersAsync(offset, limit, masks);
            //    if (response.IsSucceeded)
            //    {
            //        return response.Result.Sets.Select(x =>
            //        {
            //            if (x is TLStickerSetMultiCovered multi)
            //            {
            //                return new TLMessagesStickerSet
            //                {
            //                    Set = multi.Set,
            //                    Documents = multi.Covers
            //                };
            //            }
            //            else if (x is TLStickerSetCovered single)
            //            {
            //                return new TLMessagesStickerSet
            //                {
            //                    Set = single.Set,
            //                    Documents = new TLVector<TLDocumentBase> { single.Cover }
            //                };
            //            }

            //            return null;
            //        }).ToList();
            //    }

            //    return new TLMessagesStickerSet[0];
            //}

            public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
            {
                return AsyncInfo.Run(async token =>
                {
                    if (_isLoading || !_hasMoreItems)
                    {
                        return new LoadMoreItemsResult();
                    }

                    _isLoading = true;
                    _loadFailed = false;
                    RaisePropertyChanged(nameof(IsLoading));
                    RaisePropertyChanged(nameof(IsInitialLoading));
                    RaisePropertyChanged(nameof(IsLoadingMore));
                    RaisePropertyChanged(nameof(LoadFailed));
                    RaisePropertyChanged(nameof(IsEmpty));

                    try
                    {
                        var response = await _protoService.SendAsync(new GetArchivedStickerSets(
                            _masks ? (StickerType)new StickerTypeMask() : new StickerTypeRegular(), _nextOffset, PageSize));
                        if (!(response is StickerSets stickerSets))
                        {
                            _loadFailed = true;
                            _hasMoreItems = false;
                            return new LoadMoreItemsResult();
                        }

                        _loaded = true;
                        if (stickerSets.Sets.Count > 0)
                        {
                            _nextOffset = stickerSets.Sets[stickerSets.Sets.Count - 1].Id;
                        }
                        _hasMoreItems = stickerSets.Sets.Count == PageSize;

                        var added = 0;
                        foreach (var set in stickerSets.Sets)
                        {
                            if (set != null && !this.Any(x => x.Id == set.Id))
                            {
                                Add(set);
                                added++;
                            }
                        }

                        RaisePropertyChanged(nameof(HasItems));
                        RaisePropertyChanged(nameof(ShowInitialError));
                        RaisePropertyChanged(nameof(ShowMoreError));
                        return new LoadMoreItemsResult { Count = (uint)added };
                    }
                    catch (Exception ex)
                    {
                        Logs.Logger.Warning(Logs.Target.API, ex.Message);
                        _loadFailed = true;
                        _hasMoreItems = false;
                        return new LoadMoreItemsResult();
                    }
                    finally
                    {
                        _isLoading = false;
                        RaisePropertyChanged(nameof(IsLoading));
                        RaisePropertyChanged(nameof(IsInitialLoading));
                        RaisePropertyChanged(nameof(IsLoadingMore));
                        RaisePropertyChanged(nameof(LoadFailed));
                        RaisePropertyChanged(nameof(IsEmpty));
                        RaisePropertyChanged(nameof(HasItems));
                        RaisePropertyChanged(nameof(ShowInitialError));
                        RaisePropertyChanged(nameof(ShowMoreError));
                        RaisePropertyChanged(nameof(HasMoreItems));
                    }
                });
            }

            public bool IsLoading => _isLoading;
            public bool IsInitialLoading => _isLoading && Count == 0;
            public bool IsLoadingMore => _isLoading && Count > 0;
            public bool LoadFailed => _loadFailed;
            public bool IsEmpty => _loaded && !_isLoading && !_loadFailed && Count == 0;
            public bool HasItems => Count > 0;
            public bool ShowInitialError => _loadFailed && Count == 0;
            public bool ShowMoreError => _loadFailed && Count > 0;
            public bool HasMoreItems => _hasMoreItems && !_loadFailed;

            public async Task RetryAsync()
            {
                if (!_loadFailed || _isLoading) return;
                _loadFailed = false;
                _hasMoreItems = true;
                RaisePropertyChanged(nameof(LoadFailed));
                RaisePropertyChanged(nameof(HasMoreItems));
                RaisePropertyChanged(nameof(ShowInitialError));
                RaisePropertyChanged(nameof(ShowMoreError));
                await LoadMoreItemsAsync(PageSize);
            }
        }
    }
}
