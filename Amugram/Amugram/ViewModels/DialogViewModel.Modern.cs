using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;

namespace Amugram.ViewModels
{
    public partial class DialogViewModel
    {
        public void SetMessageTranslation(long messageId, string source, string language, FormattedText text)
        {
            Handle(messageId, message =>
            {
                if (text != null && message.Content.GetCaption()?.Text != source) return;
                message.TranslationSourceText = source;
                message.TranslationLanguage = language;
                message.TranslatedText = text;
            }, (bubble, message) => bubble.UpdateMessageContent(message));
        }
        public async Task<BaseObject> SendChecklistAsync(InputChecklist checklist)
        {
            var me = await ProtoService.SendAsync(new GetMe()) as User;
            if (me?.IsPremium != true) return new Error(403, "Для создания чек-листов требуется Telegram Premium.");
            var quote = _composerHeader?.ReplyToQuote;
            var replyChatId = _composerHeader?.ReplyToMessage?.ChatId ?? 0;
            return await SendMessageAsync(Chat, GetReply(true), quote, new InputMessageChecklist(checklist), null, replyChatId);
        }
    }
}
