using Amugram.Services;
using Amugram.Services.Factories;

namespace Amugram.ViewModels
{
    public class DialogPinnedViewModel : DialogViewModel
    {
        public DialogPinnedViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, ILocationService locationService, INotificationsService pushService, IPlaybackService playbackService, IVoIPService voipService, INetworkService networkService, IMessageFactory messageFactory)
            : base(protoService, cacheService, settingsService, aggregator, locationService, pushService, playbackService, voipService, networkService, messageFactory)
        {
        }

        public override DialogType Type => DialogType.Pinned;
    }
}
