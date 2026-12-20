using System.Collections.Generic;
using System.Threading.Tasks;
using Unigram.Collections;
using Unigram.Common;
using Unigram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Navigation;

namespace Unigram.ViewModels
{
    public class ChatsNearbyViewModel : TLViewModelBase
    {
        public ChatsNearbyViewModel(
            IProtoService protoService,
            ICacheService cacheService,
            ISettingsService settingsService,
            IEventAggregator aggregator,
            ILocationService locationService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Users = new MvxObservableCollection<object>();
            Chats = new MvxObservableCollection<object>();

            IsUsersEmpty = true;
            LoadMoreCommand = new RelayCommand(() => { });
            OpenChatCommand = new RelayCommand<object>(_ => { });
        }

        public MvxObservableCollection<object> Users { get; }

        public MvxObservableCollection<object> Chats { get; }

        public bool IsUsersEmpty { get; set; }

        public RelayCommand<object> OpenChatCommand { get; }

        public RelayCommand LoadMoreCommand { get; }

        public string LoadMoreLabel => null;

        public Visibility LoadMoreVisibility => Visibility.Collapsed;

        public override Task OnNavigatedToAsync(
            object parameter,
            NavigationMode mode,
            IDictionary<string, object> state)
        {
            return Task.CompletedTask;
        }
    }
}