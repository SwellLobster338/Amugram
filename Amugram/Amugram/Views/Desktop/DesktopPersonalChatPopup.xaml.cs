// SettingsPersonalChatPopup, Unigram 2738a528, GPL-3.0. Mobile TDLib/cell adapter.
using System;
using System.Collections.ObjectModel;
using System.Linq;
using Amugram.Controls;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopPersonalChatPopup : ContentPopup
    {
        private readonly IProtoService _service;
        private readonly ObservableCollection<Chat> _items = new ObservableCollection<Chat>();
        private bool _closed, _loading;
        public long SelectedChatId { get; private set; }
        public DesktopPersonalChatPopup(IProtoService service, long selectedChatId)
        {
            InitializeComponent(); _service = service; SelectedChatId = selectedChatId;
            Title = LocaleService.Current.GetString("Desktop.EditProfileChannelSelect");
            PrimaryButtonText = Strings.Resources.OK; SecondaryButtonText = Strings.Resources.Cancel;
            IsPrimaryButtonEnabled = false; ScrollingHost.ItemsSource = _items;
            CurrentLocation.UpdateState(selectedChatId == 0, false, true);
            Opened += Load;
            Closed += (sender, args) => _closed = true;
        }
        private async void Load(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            _loading = true;
            try
            {
                var response = await _service.SendAsync(new GetSuitablePersonalChats());
                if (_closed) return;
                if (response is Error error) { ShowError(error.Message); return; }
                if (!(response is Telegram.Td.Api.Chats chats)) return;
                foreach (var id in chats.ChatIds)
                {
                    var chat = _service.GetChat(id) ?? await _service.SendAsync(new GetChat(id)) as Chat;
                    if (_closed) return;
                    if (chat == null) continue;
                    _items.Add(chat);
                }
                ScrollingHost.SelectedItem = _items.FirstOrDefault(chat => chat.Id == SelectedChatId);
                CurrentLocation.UpdateState(SelectedChatId == 0, false, true);
                IsPrimaryButtonEnabled = true;
            }
            catch (Exception ex) { if (!_closed) ShowError(ex.Message); }
            finally { _loading = false; }
        }
        private void CurrentLocation_Click(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            ScrollingHost.SelectedItem = null;
            SelectedChatId = 0;
            CurrentLocation.UpdateState(true, true, true);
        }
        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            foreach (var item in e.RemovedItems)
                if (ScrollingHost.ContainerFromItem(item) is ListViewItem old && old.ContentTemplateRoot is DesktopChatShareCell oldCell) oldCell.UpdateState(false, true, false);
            foreach (var item in e.AddedItems)
            {
                if (item is Chat chat)
                {
                    if (!_loading) SelectedChatId = chat.Id;
                    CurrentLocation.UpdateState(false, true, true);
                    if (ScrollingHost.ContainerFromItem(item) is ListViewItem row && row.ContentTemplateRoot is DesktopChatShareCell cell) cell.UpdateState(true, true, false);
                }
            }
        }
        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue || !(args.Item is Chat chat)) return;
            if (args.ItemContainer.ContentTemplateRoot is DesktopChatShareCell cell)
            {
                cell.UpdateChat(_service, chat);
                cell.UpdateState(chat.Id == SelectedChatId, false, false);
                args.Handled = true;
            }
        }
        private void ShowError(string message) { Error.Text = message; Error.Visibility = Visibility.Visible; }
    }
}
