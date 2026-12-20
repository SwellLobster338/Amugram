using Telegram.Td.Api;
using Amugram.Services;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings.Privacy
{
    public class SettingsPrivacyShowStatusViewModel : SettingsPrivacyViewModelBase
    {
        public SettingsPrivacyShowStatusViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator, new UserPrivacySettingShowStatus())
        {
        }

        private bool _hideReadDate, _readDateLoaded, _previousHideReadDate;
        public bool HideReadDate { get => _hideReadDate; set => Set(ref _hideReadDate, value); }
        public bool IsReadDateLoaded { get => _readDateLoaded; private set => Set(ref _readDateLoaded, value); }
        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            await base.OnNavigatedToAsync(parameter, mode, state);
            IsReadDateLoaded = false;
            var response = await ProtoService.SendAsync(new GetReadDatePrivacySettings());
            if (response is ReadDatePrivacySettings settings)
            {
                _previousHideReadDate = HideReadDate = !settings.ShowReadDate;
                IsReadDateLoaded = true;
            }
        }
        public override async Task<BaseObject> SendAsync()
        {
            var result = await base.SendAsync();
            if (!(result is Ok) || !IsReadDateLoaded || _previousHideReadDate == HideReadDate) return result;
            result = await ProtoService.SendAsync(new SetReadDatePrivacySettings(new ReadDatePrivacySettings(!HideReadDate)));
            if (result is Ok) _previousHideReadDate = HideReadDate;
            return result;
        }
    }
}
