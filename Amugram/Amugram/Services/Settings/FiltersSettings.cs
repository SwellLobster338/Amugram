using Windows.Storage;

namespace Amugram.Services.Settings
{
    public class FiltersSettings : SettingsServiceBase
    {
        public FiltersSettings(ApplicationDataContainer container = null)
            : base(container)
        {
        }
    }
}
