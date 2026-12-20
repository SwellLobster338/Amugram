// Privacy voice/gift models, Unigram 2738a528, GPL-3.0. Mobile lifecycle adapter.
using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Controls;
using Amugram.Common;
using Amugram.Services;
using Amugram.Views.Desktop;
using Telegram.Td.Api;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings.Privacy
{
    public sealed class DesktopPrivacyBirthdateViewModel : SettingsPrivacyViewModelBase
    {
        public DesktopPrivacyBirthdateViewModel(IProtoService proto, ICacheService cache, ISettingsService settings, IEventAggregator aggregator)
            : base(proto, cache, settings, aggregator, new UserPrivacySettingShowBirthdate()) { }
        private bool _canSetBirthdate, _settingBirthdate;
        private Birthdate _birthdate;
        public bool CanSetBirthdate { get => _canSetBirthdate; private set => Set(ref _canSetBirthdate, value); }
        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            await base.OnNavigatedToAsync(parameter, mode, state);
            var response = await ProtoService.SendAsync(new GetUserFullInfo(ProtoService.Options.MyId));
            if (response is UserFullInfo full) { _birthdate = full.Birthdate; CanSetBirthdate = _birthdate == null; }
        }
        public async void SetBirthdate()
        {
            if (_settingBirthdate) return;
            _settingBirthdate = true;
            try
            {
                var popup = new DesktopBirthdatePopup(_birthdate);
                if (await popup.ShowQueuedAsync() != ContentDialogResult.Primary) return;
                var response = await ProtoService.SendAsync(new SetBirthdate(popup.Value));
                if (response is Ok) { _birthdate = popup.Value; CanSetBirthdate = false; }
                else if (response is Error error) await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK, null);
            }
            catch (System.Exception ex) { await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK, null); }
            finally { _settingBirthdate = false; }
        }
    }

    public class DesktopPrivacyVoiceViewModel : SettingsPrivacyViewModelBase
    {
        public DesktopPrivacyVoiceViewModel(IProtoService proto, ICacheService cache, ISettingsService settings, IEventAggregator aggregator)
            : base(proto, cache, settings, aggregator, new UserPrivacySettingAllowPrivateVoiceAndVideoNoteMessages()) { }
        public bool IsPremium => ProtoService.GetUser(ProtoService.Options.MyId)?.IsPremium == true;
        public async void Enable()
        {
            if (!IsPremium) await MessagePopup.ShowAsync(LocaleService.Current.GetString("Desktop.UnlockPremium"), LocaleService.Current.GetString("Desktop.TelegramPremium"), Strings.Resources.OK, null);
        }
        public override Task<BaseObject> SendAsync()
        {
            if (!IsPremium && SelectedItem != PrivacyValue.AllowAll)
                return Task.FromResult<BaseObject>(new Error(400, LocaleService.Current.GetString("Desktop.UnlockPremium")));
            return base.SendAsync();
        }
    }

    public class DesktopPrivacyGiftsViewModel : SettingsPrivacyViewModelBase
    {
        public DesktopPrivacyGiftsViewModel(IProtoService proto, ICacheService cache, ISettingsService settings, IEventAggregator aggregator)
            : base(proto, cache, settings, aggregator, new UserPrivacySettingAutosaveGifts()) { }
        public bool IsPremium => ProtoService.GetUser(ProtoService.Options.MyId)?.IsPremium == true;
        private GiftSettings _cached;
        private bool _loaded;
        public bool IsGiftSettingsLoaded { get => _loaded; private set => Set(ref _loaded, value); }
        private bool _showIcon, _limited, _unlimited, _unique, _channels, _premium;
        public bool ShowIcon { get => _showIcon; set => Set(ref _showIcon, value); }
        public bool AllowLimited { get => _limited; set => Set(ref _limited, value); }
        public bool AllowUnlimited { get => _unlimited; set => Set(ref _unlimited, value); }
        public bool AllowUnique { get => _unique; set => Set(ref _unique, value); }
        public bool AllowFromChannels { get => _channels; set => Set(ref _channels, value); }
        public bool AllowPremium { get => _premium; set => Set(ref _premium, value); }
        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            await base.OnNavigatedToAsync(parameter, mode, state);
            IsGiftSettingsLoaded = false;
            var response = await ProtoService.SendAsync(new GetUserFullInfo(ProtoService.Options.MyId));
            if (response is UserFullInfo full && full.GiftSettings?.AcceptedGiftTypes != null)
            {
                _cached = full.GiftSettings;
                ShowIcon = _cached.ShowGiftButton;
                AllowLimited = _cached.AcceptedGiftTypes.LimitedGifts;
                AllowUnlimited = _cached.AcceptedGiftTypes.UnlimitedGifts;
                AllowUnique = _cached.AcceptedGiftTypes.UpgradedGifts;
                AllowFromChannels = _cached.AcceptedGiftTypes.GiftsFromChannels;
                AllowPremium = _cached.AcceptedGiftTypes.PremiumSubscription;
                IsGiftSettingsLoaded = true;
            }
        }
        private async Task<bool> CanChangeAsync()
        {
            if (!IsGiftSettingsLoaded) return false;
            if (IsPremium) return true;
            await MessagePopup.ShowAsync(LocaleService.Current.GetString("Desktop.UnlockPremium"), LocaleService.Current.GetString("Desktop.TelegramPremium"), Strings.Resources.OK, null);
            return false;
        }
        public async void ChangeAllowLimited() { if (await CanChangeAsync()) AllowLimited = !AllowLimited; }
        public async void ChangeAllowUnlimited() { if (await CanChangeAsync()) AllowUnlimited = !AllowUnlimited; }
        public async void ChangeAllowUnique() { if (await CanChangeAsync()) AllowUnique = !AllowUnique; }
        public async void ChangeAllowFromChannels() { if (await CanChangeAsync()) AllowFromChannels = !AllowFromChannels; }
        public async void ChangeAllowPremium() { if (await CanChangeAsync()) AllowPremium = !AllowPremium; }
        internal GiftSettings GetSettings()
        {
            return new GiftSettings
            {
                ShowGiftButton = ShowIcon,
                // Preserve the server's protected values on an ordinary account.
                AcceptedGiftTypes = IsPremium ? new AcceptedGiftTypes
                {
                    LimitedGifts = AllowLimited, UnlimitedGifts = AllowUnlimited,
                    UpgradedGifts = AllowUnique, GiftsFromChannels = AllowFromChannels,
                    PremiumSubscription = AllowPremium
                } : _cached.AcceptedGiftTypes
            };
        }
        public override async Task<BaseObject> SendAsync()
        {
            if (!IsGiftSettingsLoaded || _cached == null) return new Error(400, Strings.Resources.Loading);
            var desired = GetSettings();
            var types = _cached.AcceptedGiftTypes;
            var next = desired.AcceptedGiftTypes;
            if (_cached.ShowGiftButton != desired.ShowGiftButton || types.LimitedGifts != next.LimitedGifts
                || types.UnlimitedGifts != next.UnlimitedGifts || types.UpgradedGifts != next.UpgradedGifts
                || types.GiftsFromChannels != next.GiftsFromChannels || types.PremiumSubscription != next.PremiumSubscription)
            {
                var result = await ProtoService.SendAsync(new SetGiftSettings(desired));
                if (!(result is Ok)) return result;
                _cached = desired;
            }
            return await base.SendAsync();
        }
    }
}
