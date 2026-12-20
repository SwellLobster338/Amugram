using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Drawers;
using Amugram.Services;
using Amugram.ViewModels.Drawers;
using Amugram.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Amugram.Views.Popups
{
    // Mobile adaptation of Unigram CreateChecklistPopup: rich title, reorderable
    // individual tasks, remove controls and permissions below the task list.
    public sealed class ChecklistPopup : ContentPopup
    {
        private sealed class TaskEditor
        {
            internal int Id;
            internal FormattedTextBox Text;
        }
        private readonly IProtoService _service;
        private readonly Func<InputChecklist, Task<BaseObject>> _save;
        private readonly FormattedTextBox _title = new FormattedTextBox();
        private readonly ObservableCollection<Grid> _rows = new ObservableCollection<Grid>();
        private readonly ToggleSwitch _mark = new ToggleSwitch();
        private readonly ToggleSwitch _add = new ToggleSwitch();
        private readonly TextBlock _error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(24, 8, 24, 8) };
        private readonly Button _addTask = new Button();
        private Flyout _emojiFlyout;
        private EmojiDrawer _emojiDrawer;
        private FormattedTextBox _emojiTarget;
        private int _emojiSelectionStart, _emojiSelectionEnd;
        private int _nextTaskId;
        private bool _saving, _closed;
        private static string Label(string key) => LocaleService.Current.GetString("Additional." + key);

        public ChecklistPopup(IProtoService service, Func<InputChecklist, Task<BaseObject>> save, Checklist original = null)
        {
            _service = service; _save = save;
            Title = Label(original == null ? "BackportText109" : "BackportText110");
            PrimaryButtonText = Strings.Resources.Save; SecondaryButtonText = Strings.Resources.Cancel;
            _title.PlaceholderText = Label("BackportText104");
            if (original != null) _title.SetText(original.Title);
            _mark.Header = Label("BackportText106");
            _add.Header = Label("BackportText107");
            _mark.Style = _add.Style = Application.Current.Resources["CheckButtonStyle"] as Style;
            _mark.IsOn = original?.OthersCanMarkTasksAsDone ?? false;
            _add.IsOn = original?.OthersCanAddTasks ?? false;
            _nextTaskId = original?.Tasks.Select(task => task.Id).DefaultIfEmpty(0).Max() ?? 0;
            if (original != null) foreach (var task in original.Tasks) AddTask(task.Id, task.Text);
            if (_rows.Count == 0) AddTask(++_nextTaskId, null);
            var header = new StackPanel();
            var titleRow = new Grid { Margin = new Thickness(24, 8, 24, 8) };
            titleRow.ColumnDefinitions.Add(new ColumnDefinition());
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            titleRow.Children.Add(_title);
            var titleEmoji = CreateEmojiButton(_title);
            Grid.SetColumn(titleEmoji, 1); titleRow.Children.Add(titleEmoji);
            header.Children.Add(titleRow);
            header.Children.Add(new TextBlock { Text = Label("ChecklistTasks"), Margin = new Thickness(24, 16, 24, 0) });
            var footer = new StackPanel();
            _addTask.Content = Label("ChecklistAddTask"); _addTask.MinHeight = 44;
            _addTask.Margin = new Thickness(24, 8, 24, 8);
            _addTask.Style = Application.Current.Resources["EmptyButtonStyle"] as Style;
            _addTask.Click += (sender, args) =>
            {
                if (_rows.Count >= Limit("checklist_task_count_max", 30)) return;
                AddTask(++_nextTaskId, null);
                ((TaskEditor)_rows.Last().Tag).Text.Focus(FocusState.Keyboard);
            };
            footer.Children.Add(_addTask); footer.Children.Add(_mark); footer.Children.Add(_add); footer.Children.Add(_error);
            var items = new ListView { ItemsSource = _rows, Header = header, Footer = footer,
                SelectionMode = ListViewSelectionMode.None, CanDragItems = true, CanReorderItems = true, AllowDrop = true,
                MaxHeight = Math.Max(200, Window.Current.Bounds.Height - 180) };
            var container = new Style(typeof(ListViewItem));
            container.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            container.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            items.ItemContainerStyle = container;
            Content = items;
            PrimaryButtonClick += async (sender, args) =>
            {
                var deferral = args.GetDeferral();
                try { args.Cancel = !await SaveAsync(); }
                finally { deferral.Complete(); }
            };
            Closed += (sender, args) =>
            {
                _closed = true;
                DetachEmojiPicker();
            };
        }
        public Task ShowQueuedAsync(Amugram.Navigation.Services.INavigationService navigation = null)
            => MessageDialogExtensions.ShowQueuedAsync(this);

        private void AddTask(int id, FormattedText value)
        {
            var row = new Grid { Margin = new Thickness(24, 8, 24, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            row.Children.Add(new FontIcon { Glyph = "\uE9F6", FontSize = 16, VerticalAlignment = VerticalAlignment.Center });
            var text = new FormattedTextBox { PlaceholderText = Label("ChecklistTaskPlaceholder") };
            if (value != null) text.SetText(value);
            Grid.SetColumn(text, 1); row.Children.Add(text);
            var emoji = CreateEmojiButton(text);
            Grid.SetColumn(emoji, 2); row.Children.Add(emoji);
            var remove = new GlyphButton { Glyph = "\uE711", MinHeight = 44, MinWidth = 44,
                Style = Application.Current.Resources["EmptyButtonStyle"] as Style };
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(remove, Strings.Resources.Delete);
            remove.Click += (sender, args) => _rows.Remove(row);
            Grid.SetColumn(remove, 3); row.Children.Add(remove);
            row.Tag = new TaskEditor { Id = id, Text = text };
            _rows.Add(row);
        }
        private GlyphButton CreateEmojiButton(FormattedTextBox target)
        {
            var button = new GlyphButton { Glyph = "\uE76E", MinHeight = 44, MinWidth = 44,
                Style = Application.Current.Resources["EmptyButtonStyle"] as Style,
                Tag = target, AllowFocusOnInteraction = false };
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(button, Strings.Resources.Emoji);
            button.Click += Emoji_Click;
            return button;
        }
        private void Emoji_Click(object sender, RoutedEventArgs args)
        {
            if (_closed || !(sender is GlyphButton button) || !(button.Tag is FormattedTextBox target)) return;
            _emojiTarget = target;
            CaptureEmojiSelection(target);
            if (_emojiFlyout == null)
            {
                var width = Math.Max(240, Math.Min(320, Window.Current.Bounds.Width - 32));
                _emojiDrawer = new EmojiDrawer { Width = width, Height = 360,
                    DataContext = StickerDrawerViewModel.GetForCurrentView(_service.SessionId) };
                _emojiDrawer.SetView(StickersPanelMode.Mobile);
                _emojiDrawer.ItemClick += Emoji_ItemClick;
                _emojiDrawer.CustomEmojiClick += Emoji_CustomEmojiClick;
                _emojiFlyout = new Flyout { Content = _emojiDrawer, Placement = FlyoutPlacementMode.Top };
                _emojiFlyout.Closed += EmojiFlyout_Closed;
            }
            _emojiDrawer.Activate();
            _emojiFlyout.ShowAt(button);
        }
        private void CaptureEmojiSelection(FormattedTextBox target)
        {
            var selection = target.Document.Selection;
            _emojiSelectionStart = Math.Min(selection.StartPosition, selection.EndPosition);
            _emojiSelectionEnd = Math.Max(selection.StartPosition, selection.EndPosition);
        }
        private void Emoji_ItemClick(object sender, ItemClickEventArgs args)
        {
            if (args.ClickedItem is EmojiData emoji) InsertEmoji(emoji.Value, null);
            else if (args.ClickedItem is string value) InsertEmoji(value, null);
        }
        private void Emoji_CustomEmojiClick(long id, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            var entity = new TextEntity(0, value.Length, new TextEntityTypeCustomEmoji(id));
            InsertEmoji(value, new[] { entity });
        }
        private void InsertEmoji(string value, IList<TextEntity> entities)
        {
            var target = _emojiTarget;
            if (_closed || target == null || string.IsNullOrEmpty(value)) return;
            var length = target.Document.Selection.StoryLength - 1;
            var start = Math.Max(0, Math.Min(_emojiSelectionStart, length));
            var end = Math.Max(start, Math.Min(_emojiSelectionEnd, length));
            target.Document.Selection.SetRange(start, end);
            target.InsertText(value, entities);
            target.Focus(FocusState.Programmatic);
            CaptureEmojiSelection(target);
        }
        private void EmojiFlyout_Closed(object sender, object args)
        {
            _emojiDrawer?.Deactivate();
            _emojiTarget = null;
        }
        private void DetachEmojiPicker()
        {
            if (_emojiFlyout != null)
            {
                _emojiFlyout.Closed -= EmojiFlyout_Closed;
                _emojiFlyout.Hide();
            }
            if (_emojiDrawer != null)
            {
                _emojiDrawer.ItemClick -= Emoji_ItemClick;
                _emojiDrawer.CustomEmojiClick -= Emoji_CustomEmojiClick;
                _emojiDrawer.Deactivate();
            }
            _emojiTarget = null;
            _emojiDrawer = null;
            _emojiFlyout = null;
        }
        private int Limit(string name, int fallback)
        {
            var value = _service.Options.TryGetValue<long>(name, out var configured) ? configured : fallback;
            return (int)Math.Max(1, Math.Min(value, int.MaxValue));
        }
        internal static FormattedText FilterEntities(FormattedText formatted)
        {
            return new FormattedText(formatted.Text, formatted.Entities.Where(entity => entity.Type is TextEntityTypeBold
                || entity.Type is TextEntityTypeItalic || entity.Type is TextEntityTypeUnderline || entity.Type is TextEntityTypeStrikethrough
                || entity.Type is TextEntityTypeSpoiler || entity.Type is TextEntityTypeCustomEmoji || entity.Type is TextEntityTypeDateTime).ToArray());
        }
        private async Task<bool> SaveAsync()
        {
            if (_saving || _closed) return false;
            var title = FilterEntities(_title.GetFormattedText());
            var tasks = _rows.Select(row => (TaskEditor)row.Tag)
                .Select(row => new InputChecklistTask(row.Id, FilterEntities(row.Text.GetFormattedText())))
                .Where(task => !string.IsNullOrWhiteSpace(task.Text.Text)).ToArray();
            if (string.IsNullOrWhiteSpace(title.Text) || title.Text.Length > Limit("checklist_title_length_max", 255)
                || tasks.Length == 0 || tasks.Length > Limit("checklist_task_count_max", 30)
                || tasks.Any(task => task.Text.Text.Contains("\n") || task.Text.Text.Contains("\r") || task.Text.Text.Length > Limit("checklist_task_text_length_max", 100)))
            {
                _error.Text = Label("BackportText118") + Limit("checklist_task_count_max", 30)
                    + Label("BackportText119") + Limit("checklist_task_text_length_max", 100) + ".";
                return false;
            }
            _saving = true; IsPrimaryButtonEnabled = false;
            try
            {
                var result = await _save(new InputChecklist(title, tasks, _add.IsOn, _mark.IsOn));
                if (_closed) return false;
                if (result is Message || result is Ok) return true;
                _error.Text = result is Error error ? error.Message : Label("BackportText122");
                return false;
            }
            catch (Exception ex) { if (!_closed) _error.Text = ex.Message; return false; }
            finally { _saving = false; IsPrimaryButtonEnabled = true; }
        }
    }
}
