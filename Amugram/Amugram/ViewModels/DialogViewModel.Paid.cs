using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Windows.UI.Xaml.Controls;

namespace Amugram.ViewModels
{
    public partial class DialogViewModel
    {
        private sealed class PaidSendApproval
        {
            public long ChatId, Price;
            public int Remaining;
        }
        private readonly ConditionalWeakTable<MessageSendOptions, PaidSendApproval> _paidSendApprovals =
            new ConditionalWeakTable<MessageSendOptions, PaidSendApproval>();

        public Task<MessageSendOptions> PrepareComposerSendAsync(FormattedText text, MessageSendOptions options)
        {
            if (ComposerHeader?.EditingMessage != null) return Task.FromResult(options);
            var count = Math.Max(1, text.Split(Math.Max(1, CacheService.Options.MessageTextLengthMax)).Count());
            return PreparePaidSendAsync(Chat, options, count, false);
        }

        private async Task<MessageSendOptions> PreparePaidSendAsync(Chat chat, MessageSendOptions options, int count = 1, bool consume = true)
        {
            if (chat == null || Chat?.Id != chat.Id) return null;
            options = options ?? TdExtensions.CreateLegacyMessageSendOptions(false, false, null);
            var price = PaidMessageHelper.Price(ProtoService, chat);
            count = Math.Max(1, count);
            var approval = _paidSendApprovals.GetValue(options, key => new PaidSendApproval());
            if (price > 0 && approval.ChatId == chat.Id && approval.Price == price && approval.Remaining >= count)
            {
                if (consume) approval.Remaining -= count;
                options.PaidMessageStarCount = PaidMessageHelper.Total(price, consume ? count : 1);
                return options;
            }
            if (chat.Type is ChatTypePrivate userChat && (price > 0 || ProtoService.GetUser(chat)?.PaidMessageStarCount > 0))
            {
                var result = await ProtoService.SendAsync(new GetUserFullInfo(userChat.UserId));
                if (Chat?.Id != chat.Id) return null;
                if (!(result is UserFullInfo full))
                {
                    await MessagePopup.ShowAsync((result as Error)?.Message ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText525"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText526"), Strings.Resources.OK);
                    return null;
                }
                price = Math.Max(0, full.OutgoingPaidMessageStarCount);
            }
            if (price == 0) { options.PaidMessageStarCount = 0; return options; }
            if (options.SchedulingState != null)
            {
                await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText527"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText526"), Strings.Resources.OK);
                return null;
            }
            if (approval.ChatId != chat.Id || approval.Price != price || approval.Remaining < count)
            {
                var total = PaidMessageHelper.Total(price, count);
                var confirmed = await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText325") + chat.Title + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText528") + price
                    + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText529") + count + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText530") + total + " Stars", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText526"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText531") + total + " Stars", Strings.Resources.Cancel);
                if (confirmed != ContentDialogResult.Primary || Chat?.Id != chat.Id) return null;
                approval.ChatId = chat.Id; approval.Price = price; approval.Remaining = count;
            }
            if (consume) approval.Remaining -= count;
            options.PaidMessageStarCount = PaidMessageHelper.Total(price, consume ? count : 1);
            return options;
        }
    }
}
