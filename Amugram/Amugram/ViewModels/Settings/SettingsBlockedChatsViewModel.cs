using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.Views.Popups;
using Windows.Foundation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsBlockedChatsViewModel : TLViewModelBase, IDelegable<IFileDelegate>, IHandle<UpdateFile>
    {
        public IFileDelegate Delegate { get; set; }

        public SettingsBlockedChatsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = new ItemsCollection(protoService);

            BlockCommand = new RelayCommand(BlockExecute);
            UnblockCommand = new RelayCommand<MessageSender>(UnblockExecute);
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            Aggregator.Subscribe(this);
            return Task.CompletedTask;
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            Aggregator.Unsubscribe(this);
            return Task.CompletedTask;
        }

        public void Handle(UpdateFile update)
        {
            BeginOnUIThread(() => Delegate?.UpdateFile(update.File));
        }

        public ObservableCollection<MessageSender> Items { get; private set; }

        private bool _changingBlockList;
        public RelayCommand BlockCommand { get; }
        private async void BlockExecute()
        {
            if (_changingBlockList) return;
            _changingBlockList = true;
            try
            {
                var selected = await SharePopup.PickChatAsync(Strings.Resources.BlockUser);
                if (selected == null) return;
                MessageSender sender = selected.Type is ChatTypePrivate privata
                    ? (MessageSender)new MessageSenderUser(privata.UserId)
                    : new MessageSenderChat(selected.Id);
                var result = await ProtoService.SendAsync(new SetMessageSenderBlockList(sender, new BlockListMain()));
                if (result is Error error)
                {
                    await ShowErrorAsync(error.Message);
                    return;
                }
                if (!Items.Any(item => SameSender(item, sender))) Items.Insert(0, sender);
            }
            catch (System.Exception exception) { await ShowErrorAsync(exception); }
            finally { _changingBlockList = false; }
        }

        private static async Task ShowErrorAsync(System.Exception exception)
        {
            await ShowErrorAsync(exception.Message);
        }

        private static async Task ShowErrorAsync(string message)
        {
            await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK, null);
        }
        private static bool SameSender(MessageSender first, MessageSender second)
        {
            if (first is MessageSenderUser a && second is MessageSenderUser b) return a.UserId == b.UserId;
            if (first is MessageSenderChat c && second is MessageSenderChat d) return c.ChatId == d.ChatId;
            return false;
        }

        public RelayCommand<MessageSender> UnblockCommand { get; }
        private async void UnblockExecute(MessageSender sender)
        {
            if (_changingBlockList || sender == null) return;
            _changingBlockList = true;
            try
            {
                var confirm = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureUnblockContact, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                if (confirm != ContentDialogResult.Primary) return;
                var result = await ProtoService.SendAsync(new SetMessageSenderBlockList(sender, null));
                if (result is Error error)
                {
                    await ShowErrorAsync(error.Message);
                    return;
                }
                Items.Remove(sender);
            }
            catch (System.Exception exception) { await ShowErrorAsync(exception); }
            finally { _changingBlockList = false; }
        }
        public class ItemsCollection : MvxObservableCollection<MessageSender>, ISupportIncrementalLoading
        {
            private readonly IProtoService _protoService;
            private bool _hasMoreItems = true;

            public ItemsCollection(IProtoService protoService)
            {
                _protoService = protoService;
            }

            public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
            {
                return AsyncInfo.Run(async task =>
                {
                    var response = await _protoService.SendAsync(new GetBlockedMessageSenders(new BlockListMain(), Count, 20));
                    if (response is MessageSenders chats)
                    {
                        _hasMoreItems = chats.Senders.Count >= 20;
                        foreach (var sender in chats.Senders)
                        {
                            Add(sender);
                        }

                        return new LoadMoreItemsResult { Count = (uint)chats.Senders.Count };
                    }

                    return new LoadMoreItemsResult();
                });
            }

            public bool HasMoreItems => _hasMoreItems;
        }
    }
}
