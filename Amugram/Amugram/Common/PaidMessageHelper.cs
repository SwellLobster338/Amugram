using System;
using Telegram.Td.Api;
using Amugram.Services;

namespace Amugram.Common
{
    public static class PaidMessageHelper
    {
        public static long Price(IProtoService service, Chat chat)
        {
            if (chat?.Type is ChatTypePrivate)
                return Math.Max(0, service.GetUserFull(chat)?.OutgoingPaidMessageStarCount
                    ?? service.GetUser(chat)?.PaidMessageStarCount ?? 0);
            if (chat?.Type is ChatTypeSupergroup type)
            {
                var group = service.GetSupergroup(type.SupergroupId);
                if (group == null || group.IsAdministeredDirectMessagesGroup
                    || group.Status is ChatMemberStatusCreator || group.Status is ChatMemberStatusAdministrator) return 0;
                return Math.Max(0, group.PaidMessageStarCount);
            }
            return 0;
        }
        public static long Total(long price, int count) => checked(Math.Max(0, price) * Math.Max(1, count));
    }
}
