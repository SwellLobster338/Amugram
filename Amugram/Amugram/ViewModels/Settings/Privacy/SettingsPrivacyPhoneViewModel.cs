using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;

namespace Amugram.ViewModels.Settings.Privacy
{
    public class SettingsPrivacyPhoneViewModel : TLMultipleViewModelBase
    {
        private readonly SettingsPrivacyShowPhoneViewModel _showPhone;
        private readonly SettingsPrivacyAllowFindingByPhoneNumberViewModel _allowFindingByPhoneNumber;

        public SettingsPrivacyPhoneViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, SettingsPrivacyShowPhoneViewModel showPhone, SettingsPrivacyAllowFindingByPhoneNumberViewModel allowFindingByPhoneNumber)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _showPhone = showPhone;
            _allowFindingByPhoneNumber = allowFindingByPhoneNumber;

            Children.Add(showPhone);
            Children.Add(allowFindingByPhoneNumber);

            SendCommand = new RelayCommand(SendExecute);
        }

        public SettingsPrivacyShowPhoneViewModel ShowPhone => _showPhone;
        public string PhoneNumber => "https://t.me/+" + ProtoService.GetUser(ProtoService.Options.MyId)?.PhoneNumber;
        public SettingsPrivacyAllowFindingByPhoneNumberViewModel AllowFindingByPhoneNumber => _allowFindingByPhoneNumber;

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            var response1 = await ShowPhone.SendAsync();
            if (!(response1 is Ok))
            {
                if (response1 is Error firstError)
                {
                    await MessagePopup.ShowAsync(firstError.Message, Strings.Resources.AppName, Strings.Resources.OK, null);
                }
                return;
            }
            var response2 = await AllowFindingByPhoneNumber.SendAsync();
            if (response1 is Ok && response2 is Ok)
            {
                NavigationService.GoBack();
            }
            else if (response2 is Error secondError)
            {
                await MessagePopup.ShowAsync(secondError.Message, Strings.Resources.AppName, Strings.Resources.OK, null);
            }
        }
    }
}
