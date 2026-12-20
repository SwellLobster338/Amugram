using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;

namespace Amugram.Common
{
    internal static class Forwarding
    {
        internal sealed class Batch
        {
            internal long FromChatId;
            internal List<long> MessageIds;
        }

        internal static List<Batch> Batches(IEnumerable<Message> messages)
        {
            var result = new List<Batch>();
            foreach (var source in messages.Where(m => m != null).GroupBy(m => m.ChatId))
            {
                var ids = source.Select(m => m.Id).Where(id => id > 0).Distinct().OrderBy(id => id).ToArray();
                for (int offset = 0; offset < ids.Length; offset += 100)
                    result.Add(new Batch { FromChatId = source.Key, MessageIds = ids.Skip(offset).Take(100).ToList() });
            }
            return result;
        }

        internal static async Task SendAsync(Func<Function, Task<BaseObject>> send, long chatId, MessageTopic topic,
            IEnumerable<Message> messages, MessageSendOptions options, bool copy, bool removeCaption)
        {
            foreach (var batch in Batches(messages))
            {
                var response = await send(new ForwardMessages(chatId, topic, batch.FromChatId, batch.MessageIds, options, copy || removeCaption, removeCaption));
                if (response is Error error) throw new InvalidOperationException(error.Message);
            }
        }
    }
}
