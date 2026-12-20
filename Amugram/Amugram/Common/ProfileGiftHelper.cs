using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;

namespace Amugram.Common
{
    public static class ProfileGiftHelper
    {
        // Public profiles can omit ReceivedGiftId. An absent management ID is not an identity.
        public static bool Add(IList<ReceivedGift> items, ReceivedGift gift)
        {
            if (gift == null) return false;
            if (!string.IsNullOrEmpty(gift.ReceivedGiftId) && items.Any(x => x.ReceivedGiftId == gift.ReceivedGiftId)) return false;
            items.Add(gift);
            return true;
        }
    }
}
