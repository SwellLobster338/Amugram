// SettingsPrivacyShowPhotoPage / IProfilePhotoService workflow, Unigram 2738a528.
// GPL-3.0. Reuses the retained Mobile media generation and ARM video pipeline.
using System;
using System.Linq;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Settings.Privacy
{
    public sealed partial class SettingsPrivacyShowPhotoPage : IHandle<UpdateUserFullInfo>, IHandle<UpdateFile>
    {
        private ChatPhoto _publicPhoto;
        private int _publicFileId;
        private bool _publicActive, _publicBusy;
        private static string PublicLabel(string key) => LocaleService.Current.GetString("Desktop." + key);
        private void InitializePublicPhoto()
        {
            Loaded += async (sender, args) =>
            {
                _publicActive = true; ViewModel.Aggregator.Subscribe(this);
                try { await LoadPublicPhotoAsync(); }
                catch (Exception ex) { if (_publicActive) await PublicErrorAsync(ex.Message); }
            };
            Unloaded += (sender, args) => { _publicActive = false; ViewModel.Aggregator.Unsubscribe(this); };
        }
        private async Task LoadPublicPhotoAsync()
        {
            var result = await ViewModel.ProtoService.SendAsync(new GetUserFullInfo(ViewModel.ProtoService.Options.MyId));
            if (!_publicActive) return;
            if (result is UserFullInfo full) UpdatePublicPhoto(full.PublicPhoto);
            else if (result is Error error) await PublicErrorAsync(error.Message);
        }
        private void UpdatePublicPhoto(ChatPhoto photo)
        {
            _publicPhoto = photo;
            var size = photo?.Sizes?.OrderBy(item => item.Width).FirstOrDefault(item => item.Width >= 28) ?? photo?.Sizes?.FirstOrDefault();
            _publicFileId = size?.Photo?.Id ?? 0;
            RemovePhotoPhoto.Source = size == null ? null : PlaceholderHelper.GetBitmap(ViewModel.ProtoService, size.Photo, 28, 28);
            RemovePhotoPhoto.Visibility = RemovePhoto.Visibility = photo == null ? Visibility.Collapsed : Visibility.Visible;
            UpdatePhoto.Content = PublicLabel(photo == null ? "SetPhotoForRest" : "UpdatePhotoForRest");
        }
        public async void Handle(UpdateUserFullInfo update)
        {
            if (!_publicActive || update.UserId != ViewModel.ProtoService.Options.MyId) return;
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => { if (_publicActive) UpdatePublicPhoto(update.UserFullInfo.PublicPhoto); });
        }
        public async void Handle(UpdateFile update)
        {
            if (!_publicActive || update.File.Id != _publicFileId || !update.File.Local.IsDownloadingCompleted) return;
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (_publicActive && update.File.Id == _publicFileId)
                    RemovePhotoPhoto.Source = PlaceholderHelper.GetBitmap(ViewModel.ProtoService, update.File, 28, 28);
            });
        }
        private void PublicBusy(bool value)
        {
            _publicBusy = value; UpdatePhoto.IsEnabled = RemovePhoto.IsEnabled = !value;
        }
        private async void SetPublicPhoto_Click(object sender, RoutedEventArgs e)
        {
            if (_publicBusy) return;
            PublicBusy(true);
            try
            {
                var media = await DesktopProfilePhotoService.PickAsync();
                if (media == null || !_publicActive) return;
                var result = await DesktopProfilePhotoService.SetAsync(ViewModel.ProtoService, media, true);
                if (!_publicActive) return;
                if (result is Error error) await PublicErrorAsync(error.Message);
                else if (result is Ok) await LoadPublicPhotoAsync();
            }
            catch (Exception ex) { if (_publicActive) await PublicErrorAsync(ex.Message); }
            finally { PublicBusy(false); }
        }
        private async void RemovePublicPhoto_Click(object sender, RoutedEventArgs e)
        {
            if (_publicBusy || _publicPhoto == null) return;
            PublicBusy(true);
            try
            {
                var photo = _publicPhoto;
                if (await MessagePopup.ShowAsync(PublicLabel("RemovePhotoForRestDescription"), PublicLabel("RemovePublicPhoto"), PublicLabel("Remove"), Strings.Resources.Cancel) != ContentDialogResult.Primary || !_publicActive) return;
                var result = await ViewModel.ProtoService.SendAsync(new DeleteProfilePhoto(photo.Id));
                if (!_publicActive) return;
                if (result is Error error) await PublicErrorAsync(error.Message);
                else if (result is Ok) await LoadPublicPhotoAsync();
            }
            catch (Exception ex) { if (_publicActive) await PublicErrorAsync(ex.Message); }
            finally { PublicBusy(false); }
        }
        private Task<ContentDialogResult> PublicErrorAsync(string message)
            => MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK, null);
    }
}
