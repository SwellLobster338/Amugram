using Telegram.Td.Api;

namespace Amugram.ViewModels.Delegates
{
    public interface IBackgroundDelegate : IViewModelDelegate
    {
        void UpdateBackground(Background wallpaper);
    }
}
