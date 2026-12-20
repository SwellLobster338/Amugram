// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// BusinessGreet/AwayPage and their view models, Unigram 2738a528.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessMessagesView : UserControl, IDesktopFeatureView
    {
        public UIElement HeaderAction => Done;
        private readonly IProtoService _service;
        private readonly Action _saved;
        private readonly Func<ModernFeaturePopup, Task> _open;
        private readonly bool _away;
        private readonly DesktopBusinessRecipientModes _recipientModes = new DesktopBusinessRecipientModes(false);
        private bool _loaded, _loading, _busy, _visible;
        private int _shortcut;
        private DateTimeOffset _start = DateTimeOffset.Now, _end = DateTimeOffset.Now.AddDays(1);
        private BusinessRecipients _recipients = new BusinessRecipients(new long[0], new long[0], false, false, false, false, true);
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public DesktopBusinessMessagesView(IProtoService service, bool away, Action saved, Func<ModernFeaturePopup, Task> open)
        {
            InitializeComponent(); _service = service; _away = away; _saved = saved; _open = open;
            Header.Text = Label(away ? "BusinessAway" : "BusinessGreet");
            TextBlockHelper.SetMarkdown(Info, Label(away ? "BusinessAwayInfo" : "BusinessGreetInfo"));
            Enabled.Content = Label(away ? "BusinessAwaySend" : "BusinessGreetSend");
            Animation.Source = new Uri(away ? "ms-appx:///Assets/Animations/DesktopBusinessAway.tgs" : "ms-appx:///Assets/Animations/DesktopBusinessGreet.tgs");
            ScheduleRoot.Visibility = OfflineRoot.Visibility = away ? Visibility.Visible : Visibility.Collapsed;
            PeriodRoot.Visibility = away ? Visibility.Collapsed : Visibility.Visible;
            RecipientsInfo.Text = Label("BusinessGreetRecipientsInfo");
            for (int index = 0; index < 4; index++)
            {
                PeriodTicks.ColumnDefinitions.Add(new ColumnDefinition());
                var tick = new TextBlock { Text = Locale.Declension("Days", (index + 1) * 7), FontSize = 12, HorizontalAlignment = index == 0 ? HorizontalAlignment.Left : index == 3 ? HorizontalAlignment.Right : HorizontalAlignment.Center };
                Grid.SetColumn(tick, index); PeriodTicks.Children.Add(tick);
            }
            Loaded += OnLoaded;
            Unloaded += (s, e) => { _visible = false; Animation.Pause(); };
        }
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            _visible = true;
            if (_loading) return;
            if (_loaded) { await ReloadRepliesAsync(); UpdateControls(); return; }
            _loading = true;
            try
            {
                var full = await _service.SendAsync(new GetUserFullInfo(_service.Options.MyId)) as UserFullInfo;
                if (full == null) return;
                if (_away)
                {
                    var settings = full.BusinessInfo?.AwayMessageSettings;
                    Enabled.IsChecked = settings != null; _shortcut = settings?.ShortcutId ?? 0;
                    _recipients = CloneRecipients(settings?.Recipients ?? _recipients);
                    Offline.IsChecked = settings?.OfflineOnly ?? false;
                    Always.IsChecked = settings == null || settings.Schedule is BusinessAwayMessageScheduleAlways;
                    Outside.IsChecked = settings?.Schedule is BusinessAwayMessageScheduleOutsideOfOpeningHours;
                    Custom.IsChecked = settings?.Schedule is BusinessAwayMessageScheduleCustom;
                    if (settings?.Schedule is BusinessAwayMessageScheduleCustom schedule)
                    { _start = DateTimeOffset.FromUnixTimeSeconds(schedule.StartDate).ToLocalTime(); _end = DateTimeOffset.FromUnixTimeSeconds(schedule.EndDate).ToLocalTime(); }
                }
                else
                {
                    var settings = full.BusinessInfo?.GreetingMessageSettings;
                    Enabled.IsChecked = settings != null; _shortcut = settings?.ShortcutId ?? 0;
                    _recipients = CloneRecipients(settings?.Recipients ?? _recipients);
                    Period.Value = Math.Max(0, Math.Min(3, (settings?.InactivityDays ?? 7) / 7 - 1));
                }
                Exclude.IsChecked = _recipients.ExcludeSelected; Include.IsChecked = !_recipients.ExcludeSelected;
                await ReloadRepliesAsync(); _loaded = true;
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _loading = false; UpdateControls(); }
        }
        private async Task ReloadRepliesAsync()
        {
            try
            {
                await _service.SendAsync(new LoadQuickReplyShortcuts());
                if (_shortcut == 0) _shortcut = _service.ModernFeatures.QuickReplies.Values.FirstOrDefault(x => x.Name == (_away ? "away" : "hello"))?.Id ?? 0;
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
        }
        private void Option_Click(object sender, RoutedEventArgs e)
        {
            if (_loaded && !_busy && (sender == Include || sender == Exclude))
                _recipients = _recipientModes.Switch(_recipients, Exclude.IsChecked == true);
            UpdateControls();
        }
        private void Period_Changed(object sender, RangeBaseValueChangedEventArgs e) { if (Details != null) UpdateControls(); }
        private void UpdateControls()
        {
            if (Details == null) return;
            Enabled.IsEnabled = _loaded && !_busy;
            Details.Visibility = Enabled.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            Details.IsHitTestVisible = _loaded && !_busy;
            CustomRoot.Visibility = _away && Custom.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            var shortcut = _service?.ModernFeatures.QuickReplies.Values.FirstOrDefault(x => x.Id == _shortcut);
            Reply.Content = shortcut == null ? Label(_away ? "BusinessAwayCreate" : "BusinessGreetCreate") : "/" + shortcut.Name;
            Reply.Description = shortcut == null ? null : shortcut.MessageCount.ToString();
            Start.Badge = _start.LocalDateTime.ToString("g"); End.Badge = _end.LocalDateTime.ToString("g");
            var exclude = Exclude.IsChecked == true;
            RecipientRoot.Header = Label(exclude ? "BusinessChatsExcluded" : "BusinessChatsIncluded");
            AddRecipients.Content = Label(exclude ? "BusinessChatsExcludedAdd" : "BusinessChatsIncludedAdd");
            Recipients.Children.Clear();
            foreach (var id in _recipients.ChatIds)
            {
                var button = new DesktopSettingsButton { Content = _service.GetChat(id)?.Title ?? id.ToString(), Badge = "×" };
                button.Click += (s, e) => { _recipients.ChatIds = _recipients.ChatIds.Where(x => x != id).ToArray(); UpdateControls(); };
                Recipients.Children.Add(button);
            }
            foreach (var category in new[] { "ExistingChats", "NewChats", "Contacts", "NonContacts" })
            {
                bool selected = category == "ExistingChats" ? _recipients.SelectExistingChats : category == "NewChats" ? _recipients.SelectNewChats : category == "Contacts" ? _recipients.SelectContacts : _recipients.SelectNonContacts;
                if (!selected) continue;
                var button = new DesktopSettingsButton { Content = CategoryLabel(category), Badge = "×" };
                button.Click += (s, e) => { SetCategory(_recipients, category, false); UpdateControls(); };
                Recipients.Children.Add(button);
            }
            Done.IsEnabled = _loaded && !_busy;
        }
        internal static void SetCategory(BusinessRecipients recipients, string category, bool value)
        {
            if (category == "ExistingChats") recipients.SelectExistingChats = value;
            else if (category == "NewChats") recipients.SelectNewChats = value;
            else if (category == "Contacts") recipients.SelectContacts = value;
            else recipients.SelectNonContacts = value;
        }
        internal static BusinessRecipients CloneRecipients(BusinessRecipients source)
            => new BusinessRecipients(source.ChatIds.ToArray(), source.ExcludedChatIds.ToArray(), source.SelectExistingChats,
                source.SelectNewChats, source.SelectContacts, source.SelectNonContacts, source.ExcludeSelected);
        internal static string CategoryLabel(string category)
            => LocaleService.Current.GetString("Desktop.Filter" + category);

        internal static async Task<BusinessRecipients> PickRecipientsAsync(IProtoService service, BusinessRecipients original, bool excluded, bool showCategories)
        {
            var draft = CloneRecipients(original);
            var panel = new StackPanel();
            var categories = new Dictionary<string, DesktopSettingsCheckBox>();
            if (showCategories)
            {
                foreach (var category in new[] { "ExistingChats", "NewChats", "Contacts", "NonContacts" })
                {
                    var check = new DesktopSettingsCheckBox
                    {
                        Content = CategoryLabel(category), HorizontalAlignment = HorizontalAlignment.Stretch,
                        Padding = new Thickness(12),
                        IsChecked = category == "ExistingChats" ? draft.SelectExistingChats : category == "NewChats" ? draft.SelectNewChats : category == "Contacts" ? draft.SelectContacts : draft.SelectNonContacts
                    };
                    categories.Add(category, check); panel.Children.Add(check);
                }
            }
            var popup = SharePopup.GetForCurrentView();
            popup.ViewModel.Title = Label("BusinessRecipients");
            popup.PrimaryButtonText = Strings.Resources.Done;
            popup.Header = panel;
            var ids = excluded ? draft.ExcludedChatIds : draft.ChatIds;
            if (await popup.PickAsync(ids.ToArray(), Amugram.Collections.SearchChatsType.Private, allowEmptySelection: true) != ContentDialogResult.Primary) return null;
            foreach (var category in categories) SetCategory(draft, category.Key, category.Value.IsChecked == true);
            var selected = popup.ViewModel.SelectedItems.Where(x => x.Type is ChatTypePrivate && x.Id != service.Options.MyId).Select(x => x.Id).Distinct().ToArray();
            SetRecipientChatIds(draft, selected, excluded);
            return draft;
        }

        internal static void SetRecipientChatIds(BusinessRecipients draft, IEnumerable<long> selectedIds, bool excluded)
        {
            var selected = selectedIds.Distinct().ToArray();
            if (excluded)
            {
                draft.ExcludedChatIds = selected;
                draft.ChatIds = draft.ChatIds.Except(selected).ToArray();
            }
            else
            {
                draft.ChatIds = selected;
                draft.ExcludedChatIds = draft.ExcludedChatIds.Except(selected).ToArray();
            }
        }

        private async void Reply_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !_loaded) return;
            _busy = true; UpdateControls();
            try
            {
                var shortcut = _service.ModernFeatures.QuickReplies.Values.FirstOrDefault(x => x.Id == _shortcut);
                await _open(new QuickReplyEditorPopup(_service, shortcut, 0, _away ? "away" : "hello"));
                await ReloadRepliesAsync();
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        private async void Recipients_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !_loaded) return;
            _busy = true; UpdateControls();
            try
            {
                var selected = await PickRecipientsAsync(_service, _recipients, false, true);
                if (selected != null && _visible) _recipients = selected;
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        private async void Start_Click(object sender, RoutedEventArgs e) => await ChooseDateAsync(true);
        private async void End_Click(object sender, RoutedEventArgs e) => await ChooseDateAsync(false);
        private async Task ChooseDateAsync(bool start)
        {
            if (_busy) return;
            _busy = true; UpdateControls();
            try
            {
                var value = start ? _start : _end;
                var date = new CalendarDatePicker { Date = value, MinDate = DateTimeOffset.Now.Date, MaxDate = DateTimeOffset.Now.AddYears(1), Margin = new Thickness(0, 12, 0, 12), HorizontalAlignment = HorizontalAlignment.Stretch };
                var time = new TimePicker { Time = value.TimeOfDay, Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Stretch };
                var panel = new StackPanel(); panel.Children.Add(date); panel.Children.Add(time);
                var popup = new ContentPopup { Title = Label(start ? "BusinessAwayScheduleCustomStart" : "BusinessAwayScheduleCustomEnd"), Content = panel, PrimaryButtonText = Strings.Resources.OK, SecondaryButtonText = Strings.Resources.Cancel };
                popup.PrimaryButtonClick += (s, e) => { if (!date.Date.HasValue || new DateTimeOffset(date.Date.Value.Date.Add(time.Time)) <= DateTimeOffset.Now) e.Cancel = true; };
                if (await MessageDialogExtensions.ShowQueuedAsync(popup) != ContentDialogResult.Primary || !_visible || !date.Date.HasValue) return;
                value = new DateTimeOffset(date.Date.Value.Date.Add(time.Time));
                if (start) { _start = value; if (_end <= _start) _end = _start.AddDays(1); } else _end = value;
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        private async void Done_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !Done.IsEnabled) return;
            if (Enabled.IsChecked == true && _shortcut == 0) { await ShowErrorAsync(Label(_away ? "BusinessAwayCreate" : "BusinessGreetCreate")); return; }
            if (_away && Custom.IsChecked == true && _end <= _start) { await ShowErrorAsync(Label("BusinessAwayScheduleCustomEnd")); return; }
            _busy = true; UpdateControls();
            try
            {
                _recipients.ExcludeSelected = Exclude.IsChecked == true;
                BaseObject result;
                if (_away)
                {
                    BusinessAwayMessageSchedule schedule = Custom.IsChecked == true ? (BusinessAwayMessageSchedule)new BusinessAwayMessageScheduleCustom((int)_start.ToUnixTimeSeconds(), (int)_end.ToUnixTimeSeconds()) : Outside.IsChecked == true ? new BusinessAwayMessageScheduleOutsideOfOpeningHours() : (BusinessAwayMessageSchedule)new BusinessAwayMessageScheduleAlways();
                    result = await _service.SendAsync(new SetBusinessAwayMessageSettings(Enabled.IsChecked == true ? new BusinessAwayMessageSettings(_shortcut, _recipients, schedule, Offline.IsChecked == true) : null));
                }
                else result = await _service.SendAsync(new SetBusinessGreetingMessageSettings(Enabled.IsChecked == true ? new BusinessGreetingMessageSettings(_shortcut, _recipients, ((int)Period.Value + 1) * 7) : null));
                if (result is Ok) { if (_visible) _saved(); }
                else await ShowErrorAsync((result as Error)?.Message ?? Label("ErrorOccurred"));
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        private Task ShowErrorAsync(string message) => !_visible ? Task.CompletedTask : MessagePopup.ShowAsync(message, Header.Text, Strings.Resources.OK);
    }
    // Desktop keeps independent draft lists for both recipient modes. Only the
    // selected mode is sent to TDLib; switching the radio must not move its flags.
    internal sealed class DesktopBusinessRecipientModes
    {
        private readonly bool _bot;
        private BusinessRecipients _other;
        public DesktopBusinessRecipientModes(bool bot) { _bot = bot; }
        internal BusinessRecipients Switch(BusinessRecipients current, bool exclude)
        {
            if (current.ExcludeSelected == exclude) return current;
            var next = _other ?? new BusinessRecipients(new long[0], new long[0], false, false, false, false, exclude);
            _other = DesktopBusinessMessagesView.CloneRecipients(current);
            next = DesktopBusinessMessagesView.CloneRecipients(next);
            next.ExcludeSelected = exclude;
            // Bots always have two explicit chat lists, independent of the mode.
            if (_bot)
            {
                next.ChatIds = current.ChatIds.ToArray();
                next.ExcludedChatIds = current.ExcludedChatIds.ToArray();
            }
            return next;
        }
    }
}
