using Telegram.Td.Api;

namespace Amugram.ViewModels.Delegates
{
    public interface IFileDelegate : IViewModelDelegate
    {
        void UpdateFile(File file);
    }
}
