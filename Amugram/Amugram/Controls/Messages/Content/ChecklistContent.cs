using System;
using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls.Messages.Content
{
    public sealed class ChecklistContent : Amugram.Controls.MobileStackPanel, IContent
    {
        private readonly List<CheckBox> _taskChecks = new List<CheckBox>();
        private Border _card;
        private StackPanel _taskRows;
        private TextBlock _permissionHint;
        private TextBlock _status;
        private bool _busy;
        private bool _markingUnavailable;
        private int _version;

        public MessageViewModel Message { get; private set; }

        public ChecklistContent(MessageViewModel message)
        {
            MaxWidth = 320;
            MinWidth = 200;
            Margin = new Thickness(8, 6, 8, 6);
            BuildCard();
            UpdateMessage(message);
        }

        public bool IsValid(MessageContent content, bool primary) => content is MessageChecklist;

        private void BuildCard()
        {
            var content = new Amugram.Controls.MobileStackPanel
            {
                ItemSpacing = 4,
                Orientation = Orientation.Vertical
            };

            _taskRows = new StackPanel { Orientation = Orientation.Vertical };
            _permissionHint = new TextBlock
            {
                Text = Amugram.Services.LocaleService.Current.GetString("Additional.ChecklistReadOnly"),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Opacity = 0.72,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 3, 0, 0)
            };
            _status = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["SystemControlErrorTextForegroundBrush"],
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 3, 0, 0)
            };

            content.Children.Add(_taskRows);
            content.Children.Add(_permissionHint);
            content.Children.Add(new Border
            {
                Height = 1,
                Background = (Brush)Application.Current.Resources["MessageHeaderBorderBrush"],
                Opacity = 0.35,
                Margin = new Thickness(0, 3, 0, 0)
            });
            _card = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = (Brush)Application.Current.Resources["MessageHeaderBorderBrush"],
                Background = (Brush)Application.Current.Resources["MessageBackgroundBrush"],
                Padding = new Thickness(12, 10, 12, 10),
                Child = content
            };
            // Footer controls are kept separate from task rows so updates can replace the rows safely.
            content.Children.Add(_status);
            Children.Add(_card);
        }

        public void UpdateMessage(MessageViewModel message)
        {
            if (message == null) return;
            if (Message == null || Message.ChatId != message.ChatId || Message.Id != message.Id)
            {
                _markingUnavailable = false;
            }

            Message = message;
            var version = ++_version;
            _status.Text = string.Empty;
            _status.Visibility = Visibility.Collapsed;
            _taskRows.Children.Clear();
            _taskChecks.Clear();
            if (!(message.Content is MessageChecklist checklist)) return;

            var title = new TextBlock
            {
                Text = checklist.List.Title?.Text ?? string.Empty,
                FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                FontSize = 16,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 5)
            };
            _taskRows.Children.Add(title);

            var canMark = checklist.List.CanMarkTasksAsDone && !_markingUnavailable;
            foreach (var task in checklist.List.Tasks)
            {
                var done = task.CompletionDate != 0;
                var check = new CheckBox
                {
                    Content = new TextBlock { Text = task.Text?.Text ?? string.Empty, TextWrapping = TextWrapping.Wrap },
                    IsChecked = done,
                    IsEnabled = canMark && !_busy,
                    MinHeight = 40,
                    Padding = new Thickness(0, 6, 0, 6),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                };
                check.Click += async (s, e) =>
                {
                    if (_busy || !canMark) { check.IsChecked = done; return; }
                    _busy = true;
                    var operationVersion = _version;
                    var current = Message;
                    SetTaskChecksEnabled(false);
                    try
                    {
                        var response = await current.ProtoService.SendAsync(new MarkChecklistTasksAsDone(current.ChatId, current.Id,
                            check.IsChecked == true ? new[] { task.Id } : new int[0],
                            check.IsChecked == false ? new[] { task.Id } : new int[0]));
                        if (operationVersion != _version) return;
                        if (response is Error error)
                        {
                            check.IsChecked = done;
                            ShowError(error.Message);
                        }
                        else
                        {
                            var refreshed = await current.ProtoService.SendAsync(new GetMessage(current.ChatId, current.Id)) as Message;
                            if (refreshed != null && operationVersion == _version)
                            {
                                current.UpdateWith(refreshed);
                                UpdateMessage(current);
                            }
                        }
                    }
                    catch
                    {
                        if (operationVersion == _version)
                        {
                            check.IsChecked = done;
                            ShowError("Additional.ChecklistActionFailed");
                        }
                    }
                    finally
                    {
                        _busy = false;
                        if (Message?.Content is MessageChecklist latest)
                        {
                            var enabled = latest.List.CanMarkTasksAsDone && !_markingUnavailable;
                            SetTaskChecksEnabled(enabled);
                            _permissionHint.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
                        }
                    }
                };
                _taskChecks.Add(check);
                _taskRows.Children.Add(check);
            }

            var completed = checklist.List.Tasks.Count(x => x.CompletionDate != 0);
            var total = checklist.List.Tasks.Count;
            var progress = new TextBlock
            {
                Text = string.Format(Amugram.Services.LocaleService.Current.GetString("Additional.ChecklistProgress"), completed, total),
                FontSize = 12,
                Opacity = 0.7,
                Margin = new Thickness(0, 1, 0, 0)
            };
            _taskRows.Children.Add(progress);
            _permissionHint.Visibility = canMark ? Visibility.Collapsed : Visibility.Visible;
        }

        private void SetTaskChecksEnabled(bool enabled)
        {
            foreach (var control in _taskChecks) control.IsEnabled = enabled;
        }

        private void ShowError(string error)
        {
            if (string.Equals(error, "PREMIUM_ACCOUNT_REQUIRED", StringComparison.Ordinal))
            {
                _markingUnavailable = true;
                _permissionHint.Visibility = Visibility.Visible;
                _status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.ChecklistPremiumRequired");
            }
            else if (string.Equals(error, "CHECKLIST_TASKS_NOT_ALLOWED", StringComparison.Ordinal)
                || string.Equals(error, "CHAT_ADMIN_REQUIRED", StringComparison.Ordinal)
                || string.Equals(error, "CHAT_WRITE_FORBIDDEN", StringComparison.Ordinal))
            {
                _markingUnavailable = true;
                _permissionHint.Visibility = Visibility.Visible;
                _status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.ChecklistMarkForbidden");
            }
            else
            {
                _status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.ChecklistActionFailed");
            }
            _status.Visibility = Visibility.Visible;
        }
    }
}
