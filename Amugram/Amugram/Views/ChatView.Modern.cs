using System;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Views.Popups;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views
{
    public sealed partial class ChatView
    {
        private void AddModernFeature(MenuFlyout flyout, string label, Func<Task> action)
        {
            var item = new MenuFlyoutItem { Text = label, Icon = new SymbolIcon(Symbol.Edit) };
            item.Click += async (s, e) =>
            {
                try { await action(); }
                catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, "Ошибка", Strings.Resources.OK); }
            };
            flyout.Items.Add(item);
        }

        private void AddModernMessageFeatures(MenuFlyout flyout, Amugram.ViewModels.MessageViewModel message, MessageProperties properties)
        {
            if ((message.Content is MessageVoiceNote || message.Content is MessageVideoNote) && properties?.CanRecognizeSpeech == true)
                AddModernFeature(flyout, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText329"), async () =>
                {
                    var result = await ViewModel.ProtoService.SendAsync(new RecognizeSpeech(message.ChatId, message.Id));
                    if (result is Error error) throw new InvalidOperationException(error.Message);
                });
            if (!(message.Content is MessageChecklist checklist)) return;
            if (properties?.CanBeEdited == true)
                AddModernFeature(flyout, "Изменить чек-лист", async () => await new ChecklistPopup(ViewModel.ProtoService,
                    value => ViewModel.ProtoService.SendAsync(new EditMessageChecklist(message.ChatId, message.Id, message.ReplyMarkup, value)), checklist.List).ShowQueuedAsync(ViewModel.NavigationService));
            if (properties?.CanAddTasks == true && properties.CanBeEdited != true)
                AddModernFeature(flyout, "Добавить задачи", async () =>
                {
                    await new ChecklistAddPopup(ViewModel.ProtoService, message.ChatId, message.Id, checklist.List).ShowQueuedAsync(ViewModel.NavigationService);
                });
        }
    }
}
