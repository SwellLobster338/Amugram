// SettingsProfilePage, Unigram 2738a528, GPL-3.0. Mobile navigation/media adapters.
using System;
using System.Globalization;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.Views.Popups;
using Amugram.Views.Settings;
using Amugram.Views.Settings.Privacy;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopSettingsProfilePage : HostedPage
    {
        public DesktopSettingsProfileViewModel ViewModel => DataContext as DesktopSettingsProfileViewModel;
        private bool _active, _action;
        public DesktopSettingsProfilePage()
        {
            InitializeComponent();
            NavigationCacheMode = Windows.UI.Xaml.Navigation.NavigationCacheMode.Required;
            DataContext = new DesktopSettingsProfileViewModel(TLContainer.Current.Resolve<SettingsViewModel>());
            ViewModel.ProfileChanged += ProfileChanged;
            Loaded += (sender, args) => _active = true;
            Unloaded += (sender, args) => _active = false;
        }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private void ProfileChanged(object sender, EventArgs e)
        {
            var user = ViewModel.User; var full = ViewModel.FullInfo;
            if (user == null || full == null) return;
            // The self chat uses a bookmark avatar for Saved Messages. The profile
            // editor represents the user, so always render the user's actual photo
            // or the regular user placeholder when no photo exists.
            Photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 96);
            PhoneNumber.Badge = ViewModel.Settings.UseTestDC ? "+42 --- --- ----" : Common.PhoneNumber.Format(user.PhoneNumber);
            Username.Badge = string.IsNullOrEmpty(user.GetActiveUsername()) ? Strings.Resources.UsernameEmpty : user.GetActiveUsername();
            var birthday = full.Birthdate;
            Birthdate.Badge = birthday == null ? Label("EditProfileBirthdayAdd") : new DateTime(birthday.Year == 0 ? 2020 : birthday.Year, birthday.Month, birthday.Day).ToString(birthday.Year == 0 ? "m" : "d", CultureInfo.CurrentCulture);
            BirthdateRemove.Visibility = birthday == null ? Visibility.Collapsed : Visibility.Visible;
            PersonalChannel.Badge = ViewModel.ProtoService.GetChat(full.PersonalChatId)?.Title ?? Label("EditProfileChannelAdd");
        }
        private async Task RunAsync(Func<Task> action)
        {
            if (_action) return;
            _action = true;
            try { await action(); }
            catch (Exception ex) { if (_active) await ViewModel.ShowErrorAsync(ex.Message); }
            finally { _action = false; }
        }
        private async void SetPhoto_Click(object sender, RoutedEventArgs e)
        {
            await RunAsync(async () =>
            {
                var media = await DesktopProfilePhotoService.PickAsync();
                if (media == null || !_active) return;
                var result = await DesktopProfilePhotoService.SetAsync(ViewModel.ProtoService, media, false);
                if (result is Error error) await ViewModel.ShowErrorAsync(error.Message);
                else if (_active && result is Ok) await ViewModel.RefreshAsync(true);
            });
        }
        private void ChangePhoneNumber_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(SettingsPhoneIntroPage));
        private void ChangeUsername_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(SettingsUsernamePage));
        private void BioPrivacy_Click(object sender, DesktopTextUrlClickEventArgs e) => Frame.Navigate(typeof(SettingsPrivacyShowBioPage));
        private void BirthdatePrivacy_Click(object sender, DesktopTextUrlClickEventArgs e) => Frame.Navigate(typeof(DesktopPrivacyShowBirthdatePage));
        private string ConvertBirthdateFooter(bool contacts) => Label(contacts ? "EditProfileBirthdayInfoContacts" : "EditProfileBirthdayInfo");
        private async void ChangeBirthdate_Click(object sender, RoutedEventArgs e)
        {
            await RunAsync(async () =>
            {
                if (ViewModel.FullInfo == null) return;
                var popup = new DesktopBirthdatePopup(ViewModel.FullInfo.Birthdate);
                if (await popup.ShowQueuedAsync() != ContentDialogResult.Primary || !_active) return;
                var result = await ViewModel.ProtoService.SendAsync(new SetBirthdate(popup.Value));
                if (result is Error error) await ViewModel.ShowErrorAsync(error.Message);
                else if (_active && result is Ok) await ViewModel.RefreshAsync(true);
            });
        }
        private async void RemoveBirthdate_Click(object sender, RoutedEventArgs e)
        {
            await RunAsync(async () =>
            {
                if (ViewModel.FullInfo?.Birthdate == null) return;
                var confirmation = await MessagePopup.ShowAsync(
                    Label("EditProfileBirthdayRemove"), Label("EditProfileBirthdayTitle"),
                    Strings.Resources.Delete, Strings.Resources.Cancel);
                if (confirmation != ContentDialogResult.Primary || !_active || ViewModel.FullInfo?.Birthdate == null) return;
                var result = await ViewModel.ProtoService.SendAsync(new SetBirthdate(null));
                if (result is Error error) await ViewModel.ShowErrorAsync(error.Message);
                else if (_active && result is Ok) await ViewModel.RefreshAsync(true);
            });
        }
        private async void ChangePersonalChannel_Click(object sender, RoutedEventArgs e)
        {
            await RunAsync(async () =>
            {
                var popup = new DesktopPersonalChatPopup(ViewModel.ProtoService, ViewModel.FullInfo?.PersonalChatId ?? 0);
                if (await popup.ShowQueuedAsync() != ContentDialogResult.Primary || !_active) return;
                var result = await ViewModel.ProtoService.SendAsync(new SetPersonalChat(popup.SelectedChatId));
                if (result is Error error) await ViewModel.ShowErrorAsync(error.Message);
                else if (_active && result is Ok) await ViewModel.RefreshAsync(true);
            });
        }
        private async Task BusinessAsync(int section)
        {
            if (ViewModel.User?.IsPremium != true)
            {
                await new BusinessSettingsPopup(ViewModel.ProtoService).ShowQueuedAsync(ViewModel.NavigationService);
                return;
            }
            var host = new ModernFeaturePopup(ViewModel.ProtoService, Label(section == 0 ? "BusinessHours" : section == 1 ? "BusinessLocation" : "BusinessBots"));
            if (section == 0) host.Content = new DesktopBusinessHoursView(ViewModel.ProtoService, host.Hide);
            else if (section == 1) host.Content = new DesktopBusinessLocationView(ViewModel.ProtoService, host.Hide);
            else host.Content = new DesktopBusinessBotsView(ViewModel.ProtoService, host.Hide);
            await host.ShowQueuedAsync(ViewModel.NavigationService);
        }
        private async void ChangeHours_Click(object sender, RoutedEventArgs e) => await RunAsync(() => BusinessAsync(0));
        private async void ChangeLocation_Click(object sender, RoutedEventArgs e) => await RunAsync(() => BusinessAsync(1));
        private async void ChangeAutomation_Click(object sender, RoutedEventArgs e) => await RunAsync(() => BusinessAsync(2));
        private void LogOut_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(LogOutPage));
    }
}
