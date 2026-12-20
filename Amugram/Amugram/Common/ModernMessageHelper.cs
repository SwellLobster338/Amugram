using System;
using System.Linq;
using Telegram.Td.Api;

namespace Amugram.Common
{
    public static class ModernMessageHelper
    {
        public static string Summary(MessageContent content)
        {
            switch (content)
            {
                case MessageChecklist checklist:
                    return "☑ " + (checklist.List?.Title?.Text ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText111"));
                case MessageChecklistTasksDone done:
                    return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText521") + (done.MarkedAsDoneTaskIds?.Count ?? 0) + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText522") + (done.MarkedAsNotDoneTaskIds?.Count ?? 0);
                case MessageChecklistTasksAdded added:
                    return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText523") + (added.Tasks?.Count ?? 0);
                case MessageGift gift:
                    return gift.Gift == null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText173") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText244") + gift.Gift.StarCount + " Stars";
                case MessageUpgradedGift gift:
                    return gift.Gift == null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText281") : gift.Gift.Title + " #" + gift.Gift.Number;
                case MessagePaidMedia paid:
                    return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText524") + paid.StarCount + " Stars";
                case MessageStory _:
                    return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText429");
                default:
                    return null;
            }
        }

        public static FormattedText Text(string value) => new FormattedText(value ?? string.Empty, new TextEntity[0]);

        // Preserve task IDs when editing; allocating positional IDs again loses completion state.
        public static InputChecklistTask[] ParseTasks(string text, Checklist original = null)
        {
            var lines = (text ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            var existing = original?.Tasks?.ToList();
            var next = existing?.Select(x => x.Id).DefaultIfEmpty(0).Max() ?? 0;
            return lines.Select(line =>
            {
                var match = existing?.FirstOrDefault(x => x.Text.Text == line);
                if (match != null) existing.Remove(match);
                return new InputChecklistTask(match?.Id ?? ++next, Text(line));
            }).ToArray();
        }
    }
}
