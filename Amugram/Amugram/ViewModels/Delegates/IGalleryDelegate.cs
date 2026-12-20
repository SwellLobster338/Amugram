using Telegram.Td.Api;
using Amugram.ViewModels.Gallery;

namespace Amugram.ViewModels.Delegates
{
    public interface IGalleryDelegate
    {
        void OpenItem(GalleryContent item);
        void OpenFile(GalleryContent item, File file);
    }
}
