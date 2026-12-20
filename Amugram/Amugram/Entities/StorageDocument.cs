using Windows.Storage;

namespace Amugram.Entities
{
    public class StorageDocument : StorageMedia
    {
        public StorageDocument(StorageFile file)
            : base(file, null)
        {
        }
    }
}
