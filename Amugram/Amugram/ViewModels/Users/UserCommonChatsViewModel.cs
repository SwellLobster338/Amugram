using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Services;
using Windows.Foundation;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Users
{
    public class UserCommonChatsViewModel : TLViewModelBase
    {
        public UserCommonChatsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            if (parameter is long chatId)
            {
                var chat = CacheService.GetChat(chatId);
                var user = chat != null ? CacheService.GetUser(chat) : CacheService.GetUser(chatId);
                if (user == null)
                {
                    return Task.CompletedTask;
                }

                Items = new ItemsCollection(ProtoService, user.Id);
                RaisePropertyChanged(() => Items);
            }

            return Task.CompletedTask;
        }

        public ItemsCollection Items { get; private set; }

        public class ItemsCollection : MvxObservableCollection<Chat>, ISupportIncrementalLoading
        {
            private const int PageSize = 20;
            private readonly IProtoService _protoService;
            private readonly long _userId;
            private long _nextOffset;
            private bool _hasMoreItems = true;
            private bool _isLoading;
            private bool _loadFailed;
            private bool _loaded;

            public ItemsCollection(IProtoService protoService, long userId)
            {
                _protoService = protoService;
                _userId = userId;
            }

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
                        var response = await _protoService.SendAsync(new GetGroupsInCommon(_userId, _nextOffset, PageSize));
                        if (!(response is Telegram.Td.Api.Chats chats))
                        {
                            _loadFailed = true;
                            _hasMoreItems = false;
                            return new LoadMoreItemsResult();
                        }

                        _loaded = true;
                        if (chats.ChatIds.Count > 0)
                        {
                            _nextOffset = chats.ChatIds[chats.ChatIds.Count - 1];
                        }
                        _hasMoreItems = chats.ChatIds.Count == PageSize;

                        var added = 0;
                        foreach (var id in chats.ChatIds)
                        {
                            var chat = _protoService.GetChat(id)
                                ?? await _protoService.SendAsync(new GetChat(id)) as Chat;
                            if (chat != null && !this.Any(x => x.Id == id))
                            {
                                Add(chat);
                                added++;
                            }
                        }

                        RaisePropertyChanged(nameof(HasItems));
                        RaisePropertyChanged(nameof(ShowInitialError));
                        RaisePropertyChanged(nameof(ShowMoreError));

                        return new LoadMoreItemsResult { Count = (uint)added };
                    }
                    catch (System.Exception ex)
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

            public Task RetryAsync()
            {
                if (!_loadFailed || _isLoading) return Task.CompletedTask;
                _loadFailed = false;
                _hasMoreItems = true;
                RaisePropertyChanged(nameof(LoadFailed));
                RaisePropertyChanged(nameof(HasMoreItems));
                RaisePropertyChanged(nameof(ShowInitialError));
                RaisePropertyChanged(nameof(ShowMoreError));
                LoadMoreItemsAsync(PageSize);
                return Task.CompletedTask;
            }
        }
    }
}
