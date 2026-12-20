using System;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;

namespace Amugram.Views.Popups
{
    public sealed class ChecklistAddPopup : ModernFeaturePopup
    {
        public ChecklistAddPopup(IProtoService service, long chatId, long messageId, Checklist original) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText099"))
        {
            var input = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText100"), "", true);
            Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText101"), async () =>
            {
                var fresh = await Request(new GetMessage(chatId, messageId)) as Message;
                var latest = (fresh?.Content as MessageChecklist)?.List ?? original;
                var next = latest.Tasks.Select(x => x.Id).DefaultIfEmpty(0).Max();
                var tasks = ModernMessageHelper.ParseTasks(input.Text).Select(x => new InputChecklistTask(++next, x.Text)).ToArray();
                var max = Service.Options.TryGetValue<long>("checklist_task_count_max", out var count) ? count : 30;
                var length = Service.Options.TryGetValue<long>("checklist_task_text_length_max", out var size) ? size : 100;
                if (tasks.Length == 0 || tasks.Length + latest.Tasks.Count > max || tasks.Any(x => x.Text.Text.Length > length)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText102"));
                await Request(new AddChecklistTasks(chatId, messageId, tasks)); input.Text = ""; Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText103");
            });
        }
    }
}
