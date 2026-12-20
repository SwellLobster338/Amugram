// SettingsProfileViewModel, Unigram 2738a528, GPL-3.0. Mobile lifecycle adapter.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.ViewModels;
using Telegram.Td.Api;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views.Desktop
{
    public sealed class DesktopSettingsProfileViewModel : TLViewModelBase
    {
        public event EventHandler ProfileChanged;
        internal User User { get; private set; }
        internal UserFullInfo FullInfo { get; private set; }
        private bool _initialized, _saving;
        private string _firstName = string.Empty, _lastName = string.Empty, _bio = string.Empty;
        public string FirstName { get => _firstName; set { if (Set(ref _firstName, value)) SendCommand.RaiseCanExecuteChanged(); } }
        public string LastName { get => _lastName; set { if (Set(ref _lastName, value)) SendCommand.RaiseCanExecuteChanged(); } }
        public string Bio { get => _bio; set { if (Set(ref _bio, value)) SendCommand.RaiseCanExecuteChanged(); } }
        public int BioMaxLength => (int)Math.Max(1, ProtoService.Options.GetValue<long>("bio_length_max") == 0 ? 70 : ProtoService.Options.GetValue<long>("bio_length_max"));
        private bool _birthdateContacts;
        public bool IsBirthdateContactsOnly { get => _birthdateContacts; private set => Set(ref _birthdateContacts, value); }
        public RelayCommand SendCommand { get; }
        public bool IsEditorEnabled => _initialized && !_saving && !IsLoading;
        private void UpdateEditorState()
        {
            SendCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(IsEditorEnabled));
        }
        public DesktopSettingsProfileViewModel(SettingsViewModel account)
            : base(account.ProtoService, account.CacheService, account.Settings, account.Aggregator)
        {
            SendCommand = new RelayCommand(Send, CanSend);
        }
        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            if (mode != NavigationMode.Back) _initialized = false;
            await RefreshAsync();
            await base.OnNavigatedToAsync(parameter, mode, state);
        }
        internal async Task RefreshAsync(bool force = false)
        {
            IsLoading = true; UpdateEditorState();
            try
            {
                BaseObject me = force ? null : ProtoService.GetUser(ProtoService.Options.MyId);
                if (me == null) me = await ProtoService.SendAsync(new GetMe());
                if (me is Error userError) { await ShowErrorAsync(userError.Message); return; }
                if (!(me is User user)) return;
                BaseObject info = force ? null : ProtoService.GetUserFull(user.Id);
                if (info == null) info = await ProtoService.SendAsync(new GetUserFullInfo(user.Id));
                if (info is Error fullError) { await ShowErrorAsync(fullError.Message); return; }
                if (!(info is UserFullInfo full)) return;
                if (User != null && User.Id != user.Id) _initialized = false;
                User = user; FullInfo = full;
                if (!_initialized)
                {
                    FirstName = user.FirstName; LastName = user.LastName; Bio = full.Bio?.Text ?? string.Empty;
                    _initialized = true;
                }
                ProfileChanged?.Invoke(this, EventArgs.Empty);
                var result = await ProtoService.SendAsync(new GetUserPrivacySettingRules(new UserPrivacySettingShowBirthdate()));
                if (result is UserPrivacySettingRules rules)
                {
                    foreach (var rule in rules.Rules)
                    {
                        if (rule is UserPrivacySettingRuleAllowContacts || rule is UserPrivacySettingRuleAllowAll || rule is UserPrivacySettingRuleRestrictAll)
                        { IsBirthdateContactsOnly = rule is UserPrivacySettingRuleAllowContacts; break; }
                    }
                }
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { IsLoading = false; UpdateEditorState(); }
        }
        private bool CanSend() => _initialized && !_saving && !IsLoading && !string.IsNullOrWhiteSpace(FirstName)
            && FirstName.Length <= 64 && (LastName?.Length ?? 0) <= 64 && (Bio?.Length ?? 0) <= BioMaxLength;
        internal async Task<BaseObject> SaveAsync()
        {
            if (!CanSend()) return new Error(400, Strings.Resources.Loading);
            var first = FirstName; var last = LastName ?? string.Empty; var bio = Bio ?? string.Empty;
            if (first != User.FirstName || last != User.LastName)
            {
                var result = await ProtoService.SendAsync(new SetName(first, last));
                if (!(result is Ok)) return result;
                User.FirstName = first; User.LastName = last;
            }
            if (bio != (FullInfo.Bio?.Text ?? string.Empty))
            {
                var result = await ProtoService.SendAsync(new SetBio(bio));
                if (!(result is Ok)) return result;
                FullInfo.Bio = new FormattedText(bio, new TextEntity[0]);
            }
            return new Ok();
        }
        private async void Send()
        {
            if (!CanSend()) return;
            // SaveAsync validates the draft before the busy flag disables the UI.
            var request = SaveAsync();
            _saving = true; UpdateEditorState();
            try
            {
                var result = await request;
                if (result is Ok) NavigationService.GoBack();
                else if (result is Error error) await ShowErrorAsync(error.Message);
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _saving = false; UpdateEditorState(); }
        }
        internal Task<Windows.UI.Xaml.Controls.ContentDialogResult> ShowErrorAsync(string message)
            => MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK, null);
    }
}
