// SettingsArchivePopup, Unigram 2738a528. GPL-3.0.
// Keep the server model so a Mobile edit cannot reset unrelated settings.
using System;
using Amugram.Controls;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopArchivePopup : ContentPopup
    {
        private readonly IProtoService _service;
        private ArchiveChatListSettings _settings;
        private readonly bool _canArchive;
        private bool _closed;
        public DesktopArchivePopup(IProtoService service, ICacheService cache)
        {
            InitializeComponent();
            _service = service;
            Title = Label("ArchiveSettings");
            PrimaryButtonText = Strings.Resources.Done;
            SecondaryButtonText = Strings.Resources.Cancel;
            _canArchive = service.GetUser(service.Options.MyId)?.IsPremium == true || service.Options.CanArchiveAndMuteNewChatsFromUnknownUsers;
            NewChatsLock.Visibility = _canArchive ? Visibility.Collapsed : Visibility.Visible;
            UnmutedChats.IsEnabled = ChatsFromFolders.IsEnabled = NewChats.IsEnabled = IsPrimaryButtonEnabled = false;
            Opened += Load;
            Closed += (sender, args) => _closed = true;
        }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private async void Load(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            try
            {
                var response = await _service.SendAsync(new GetArchiveChatListSettings());
                if (_closed) return;
                if (response is Error error) { ShowError(error.Message); return; }
                _settings = response as ArchiveChatListSettings;
                if (_settings == null) return;
                UnmutedChats.IsChecked = _settings.KeepUnmutedChatsArchived;
                ChatsFromFolders.IsChecked = _settings.KeepChatsFromFoldersArchived;
                NewChats.IsChecked = _settings.ArchiveAndMuteNewChatsFromUnknownUsers;
                UnmutedChats.IsEnabled = ChatsFromFolders.IsEnabled = IsPrimaryButtonEnabled = true;
                NewChats.IsEnabled = _canArchive;
            }
            catch (Exception ex) { if (!_closed) ShowError(ex.Message); }
        }
        private async void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            args.Cancel = true;
            if (_settings == null) return;
            var deferral = args.GetDeferral();
            IsPrimaryButtonEnabled = UnmutedChats.IsEnabled = ChatsFromFolders.IsEnabled = NewChats.IsEnabled = false;
            try
            {
                _settings.KeepUnmutedChatsArchived = UnmutedChats.IsChecked == true;
                _settings.KeepChatsFromFoldersArchived = ChatsFromFolders.IsChecked == true;
                if (_canArchive) _settings.ArchiveAndMuteNewChatsFromUnknownUsers = NewChats.IsChecked == true;
                var response = await _service.SendAsync(new SetArchiveChatListSettings(_settings));
                if (response is Ok) args.Cancel = false;
                else if (response is Error error) ShowError(error.Message);
            }
            catch (Exception ex) { ShowError(ex.Message); }
            finally
            {
                IsPrimaryButtonEnabled = UnmutedChats.IsEnabled = ChatsFromFolders.IsEnabled = true;
                NewChats.IsEnabled = _canArchive;
                deferral.Complete();
            }
        }
        private void ShowError(string message) { Error.Text = message; Error.Visibility = Visibility.Visible; }
        private void NewChats_Click(object sender, RoutedEventArgs e) { }
    }
}
