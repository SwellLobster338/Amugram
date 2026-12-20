using System;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls.Messages.Content
{
    public sealed class ChecklistContent : Amugram.Controls.MobileStackPanel, IContent
    {
        public MessageViewModel Message { get; private set; }
        private bool _busy;
        private int _version;
        public ChecklistContent(MessageViewModel message)
        {
            MaxWidth = 280; MinWidth = 200; ItemSpacing = 5;
            Margin = new Thickness(10, 6, 10, 6);
            UpdateMessage(message);
        }
        public bool IsValid(MessageContent content, bool primary) => content is MessageChecklist;
        public void UpdateMessage(MessageViewModel message)
        {
            Message = message; ++_version;
            Children.Clear();
            if (!(message.Content is MessageChecklist checklist)) return;
            Children.Add(new TextBlock { Text = checklist.List.Title?.Text, FontWeight = Windows.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            foreach (var task in checklist.List.Tasks)
            {
                var done = task.CompletionDate != 0;
                var check = new CheckBox
                {
                    Content = new TextBlock { Text = task.Text.Text, TextWrapping = TextWrapping.Wrap },
                    IsChecked = done, IsEnabled = checklist.List.CanMarkTasksAsDone && !_busy
                };
                check.Click += async (s, e) =>
                {
                    if (_busy) { check.IsChecked = done; return; }
                    _busy = true;
                    var version = _version;
                    var current = Message;
                    foreach (var control in Children.OfType<CheckBox>()) control.IsEnabled = false;
                    try
                    {
                        var response = await current.ProtoService.SendAsync(new MarkChecklistTasksAsDone(current.ChatId, current.Id,
                            check.IsChecked == true ? new[] { task.Id } : new int[0],
                            check.IsChecked == false ? new[] { task.Id } : new int[0]));
                        if (version != _version) return;
                        if (response is Error error)
                        {
                            check.IsChecked = done;
                            Children.Add(new TextBlock { Text = error.Message, TextWrapping = TextWrapping.Wrap });
                        }
                        else
                        {
                            var refreshed = await current.ProtoService.SendAsync(new GetMessage(current.ChatId, current.Id)) as Message;
                            if (refreshed != null && version == _version) { current.UpdateWith(refreshed); UpdateMessage(current); }
                        }
                    }
                    catch (Exception ex)
                    {
                        if (version == _version) { check.IsChecked = done; Children.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap }); }
                    }
                    finally
                    {
                        _busy = false;
                        if (Message.Content is MessageChecklist latest)
                            foreach (var control in Children.OfType<CheckBox>()) control.IsEnabled = latest.List.CanMarkTasksAsDone;
                    }
                };
                Children.Add(check);
            }
            var completed = checklist.List.Tasks.Count(x => x.CompletionDate != 0);
            var total = checklist.List.Tasks.Count;
            Children.Add(new TextBlock
            {
                Text = string.Format(Amugram.Services.LocaleService.Current.GetString("Additional.ChecklistProgress"), completed, total),
                FontSize = 12,
                Opacity = 0.6
            });
        }
    }
}
