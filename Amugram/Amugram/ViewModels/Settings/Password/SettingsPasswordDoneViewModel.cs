using Amugram.Common;
using Amugram.Services;
using Amugram.Views.Settings;

namespace Amugram.ViewModels.Settings.Password
{
    public class SettingsPasswordDoneViewModel : TLViewModelBase
    {
        public SettingsPasswordDoneViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute);
        }

        public RelayCommand SendCommand { get; }
        private void SendExecute()
        {
            NavigationService.Navigate(typeof(SettingsPasswordPage));
        }
    }
}
