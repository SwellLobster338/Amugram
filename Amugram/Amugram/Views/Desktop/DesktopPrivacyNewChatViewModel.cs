// SettingsPrivacyNewChatViewModel, Unigram 2738a528, GPL-3.0.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings.Privacy
{
    public sealed class DesktopPrivacyNewChatViewModel : TLMultipleViewModelBase
    {
        public SettingsPrivacyViewModelBase AllowUnpaidRules { get; }
        private NewChatPrivacySettings _cached;
        private bool _saving;
        private PrivacyValue _selected;
        private int _price = 1;
        private string _badge;
        public DesktopPrivacyNewChatViewModel(IProtoService proto, ICacheService cache, ISettingsService settings, IEventAggregator aggregator)
            : base(proto, cache, settings, aggregator)
        {
            AllowUnpaidRules = new SettingsPrivacyViewModelBase(proto, cache, settings, aggregator, new UserPrivacySettingAllowUnpaidMessages());
            Children.Add(AllowUnpaidRules);
            SendCommand = new RelayCommand(SendExecute, () => _cached != null && !_saving);
        }
        public bool IsPremium => ProtoService.GetUser(ProtoService.Options.MyId)?.IsPremium == true;
        public bool CanSetNewChatPrivacySettings => ProtoService.Options.GetValue<bool>("can_set_new_chat_privacy_settings");
        public PrivacyValue SelectedItem { get => _selected; set => Set(ref _selected, value); }
        public int IncomingPaidMessageStarCount { get => _price; set => Set(ref _price, Math.Max(1, Math.Min(10000, value))); }
        public string Badge { get => _badge; set => Set(ref _badge, value); }
        public RelayCommand SendCommand { get; }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            await base.OnNavigatedToAsync(parameter, mode, state);
            var result = await ProtoService.SendAsync(new GetNewChatPrivacySettings());
            if (result is NewChatPrivacySettings rules)
            {
                _cached = rules;
                SelectedItem = rules.IncomingPaidMessageStarCount > 0 ? PrivacyValue.DisallowAll : rules.AllowNewChatsFromUnknownUsers ? PrivacyValue.AllowAll : PrivacyValue.AllowContacts;
                IncomingPaidMessageStarCount = rules.IncomingPaidMessageStarCount > int.MaxValue ? 10000 : (int)rules.IncomingPaidMessageStarCount;
                Badge = rules.IncomingPaidMessageStarCount > 0 ? Label("ContactsAndFee") : rules.AllowNewChatsFromUnknownUsers ? Strings.Resources.LastSeenEverybody : Label("ContactsAndPremium");
                SendCommand.RaiseCanExecuteChanged();
            }
        }
        public async void Enable()
        {
            if (!CanSetNewChatPrivacySettings) await MessagePopup.ShowAsync(Label("UnlockPremium"), Label("TelegramPremium"), Strings.Resources.OK, null);
        }
        internal NewChatPrivacySettings GetSettings()
        {
            long price = SelectedItem == PrivacyValue.DisallowAll ? IncomingPaidMessageStarCount : 0;
            // Keep an unfamiliar future server value intact when the user did
            // not actually edit it through this version's bounded slider.
            if (price > 0 && _cached != null && _cached.IncomingPaidMessageStarCount > 10000 && price == 10000)
                price = _cached.IncomingPaidMessageStarCount;
            return new NewChatPrivacySettings(SelectedItem != PrivacyValue.AllowContacts, price);
        }
        internal async Task<BaseObject> SaveAsync()
        {
            if (_cached == null) return new Error(400, Strings.Resources.Loading);
            var next = GetSettings();
            bool changed = _cached.AllowNewChatsFromUnknownUsers != next.AllowNewChatsFromUnknownUsers || _cached.IncomingPaidMessageStarCount != next.IncomingPaidMessageStarCount;
            if (changed)
            {
                // Capability comes from TDLib's server option, not a local switch.
                if (!CanSetNewChatPrivacySettings) return new Error(400, Label("UnlockPremium"));
                var result = await ProtoService.SendAsync(new SetNewChatPrivacySettings(next));
                if (!(result is Ok)) return result;
                _cached = next;
            }
            if (SelectedItem == PrivacyValue.DisallowAll && CanSetNewChatPrivacySettings)
                return await AllowUnpaidRules.SendAsync();
            return new Ok();
        }
        private async void SendExecute()
        {
            if (_saving || _cached == null) return;
            _saving = true; SendCommand.RaiseCanExecuteChanged();
            try
            {
                var result = await SaveAsync();
                if (result is Ok) NavigationService.GoBack();
                else if (result is Error error) await MessagePopup.ShowAsync(error.Message, Label("PrivacyMessages"), Strings.Resources.OK, null);
            }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Label("PrivacyMessages"), Strings.Resources.OK, null); }
            finally { _saving = false; SendCommand.RaiseCanExecuteChanged(); }
        }
    }
}
