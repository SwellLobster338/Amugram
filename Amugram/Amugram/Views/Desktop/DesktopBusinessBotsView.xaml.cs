// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// BusinessBotsPage/ViewModel, Unigram 2738a528; Mobile service/search adapter.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessBotsView : UserControl, IDesktopFeatureView
    {
        public UIElement HeaderAction => Done;
        private readonly IProtoService _service;
        private readonly Action _saved;
        private readonly DesktopBusinessRecipientModes _recipientModes = new DesktopBusinessRecipientModes(true);
        private CheckBox[][] _groups;
        private CheckBox[] _rights;
        private BusinessRecipients _recipients = BusinessSettingsPopup.AllRecipients();
        private long _botId, _originalBotId;
        private bool _loaded, _loading, _visible, _busy, _updating;
        private CancellationTokenSource _search;
        private int _searchVersion;
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public DesktopBusinessBotsView(IProtoService service, Action saved)
        {
            InitializeComponent(); _service = service; _saved = saved;
            _groups = new[] { new[] { CanReply, CanReadMessages, CanDeleteSentMessages, CanDeleteAllMessages }, new[] { CanEditName, CanEditBio, CanEditProfilePhoto, CanEditUsername }, new[] { CanViewGiftsAndStars, CanSellGifts, CanChangeGiftSettings, CanTransferGifts, CanTransferStars } };
            _rights = _groups.SelectMany(x => x).Concat(new[] { CanManageStories }).ToArray();
            TextBlockHelper.SetMarkdown(Info, Label("BusinessBotsInfo"));
            Loaded += OnLoaded;
            Unloaded += (s, e) => { _visible = false; _searchVersion++; _search?.Cancel(); Animation.Pause(); };
        }
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            _visible = true;
            if (_loaded || _loading) return;
            _loading = true;
            try
            {
                var result = await _service.SendAsync(new GetBusinessConnectedBot());
                if (result is BusinessConnectedBot bot)
                {
                    _botId = _originalBotId = bot.BotUserId;
                    _recipients = DesktopBusinessMessagesView.CloneRecipients(bot.Recipients);
                    var rights = bot.Rights;
                    SetRights(new[] { rights.CanReply, rights.CanReadMessages, rights.CanDeleteSentMessages, rights.CanDeleteAllMessages,
                        rights.CanEditName, rights.CanEditBio, rights.CanEditProfilePhoto, rights.CanEditUsername, rights.CanViewGiftsAndStars,
                        rights.CanSellGifts, rights.CanChangeGiftSettings, rights.CanTransferAndUpgradeGifts, rights.CanTransferStars, rights.CanManageStories });
                }
                else if (result is Error error && error.Code != 404) { await ShowErrorAsync(error.Message); return; }
                else SetRights(new[] { true, true, false, false, false, false, false, false, false, false, false, false, false, false });
                Exclude.IsChecked = _recipients.ExcludeSelected; Include.IsChecked = !_recipients.ExcludeSelected;
                _loaded = true;
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _loading = false; UpdateControls(); }
        }
        private void SetRights(bool[] values)
        {
            _updating = true;
            try { for (int i = 0; i < _rights.Length; i++) _rights[i].IsChecked = values[i]; }
            finally { _updating = false; }
        }
        private void UpdateControls()
        {
            if (_rights == null) return;
            _updating = true;
            try
            {
                var toggles = new[] { CanManageMessages, CanManageProfile, CanManageGifts };
                var counts = new[] { ManageMessagesCount, ManageProfileCount, ManageGiftsCount };
                for (int group = 0; group < _groups.Length; group++)
                {
                    var count = _groups[group].Count(x => x.IsChecked == true);
                    toggles[group].IsChecked = count == _groups[group].Length ? true : count == 0 ? (bool?)false : null;
                    counts[group].Text = (count + (group == 0 ? 1 : 0)) + "/" + (_groups[group].Length + (group == 0 ? 1 : 0));
                }
                SelectedBot.Visibility = _botId == 0 ? Visibility.Collapsed : Visibility.Visible;
                SelectedBot.IsEnabled = _loaded && !_busy;
                SelectedBot.Content = _service.GetUser(_botId)?.GetFullName() ?? _botId.ToString();
                UsernameField.IsEnabled = _loaded && !_busy;
                Include.IsEnabled = Exclude.IsEnabled = _loaded && !_busy;
                foreach (var right in _rights) right.IsEnabled = _loaded && !_busy;
                foreach (var toggle in toggles) toggle.IsEnabled = _loaded && !_busy;
                IncludedRoot.Visibility = Include.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                FillRecipients(Included, _recipients.ChatIds.ToArray(), false);
                FillRecipients(Excluded, _recipients.ExcludedChatIds.ToArray(), true);
                Done.IsEnabled = _loaded && !_busy && (_botId != 0 || _originalBotId != 0);
            }
            finally { _updating = false; }
        }
        private void Rights_Click(object sender, RoutedEventArgs e)
        {
            if (_updating || _groups == null) return;
            var index = sender == CanManageMessages ? 0 : sender == CanManageProfile ? 1 : sender == CanManageGifts ? 2 : -1;
            if (index >= 0)
            {
                var value = !_groups[index].All(x => x.IsChecked == true);
                foreach (var item in _groups[index]) item.IsChecked = value;
            }
            UpdateControls();
        }
        private async void Username_Changed(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs e)
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput || !_loaded || _busy) return;
            _search?.Cancel(); _search?.Dispose(); _search = new CancellationTokenSource();
            var cancel = _search.Token; var version = ++_searchVersion;
            try
            {
                await Task.Delay(300, cancel);
                var query = sender.Text.Trim().TrimStart('@');
                if (query.StartsWith("https://t.me/", StringComparison.OrdinalIgnoreCase)) query = query.Substring(13);
                var requests = await Task.WhenAll(_service.SendAsync(new SearchChats(query, new SearchChatTypeFilterBot(), 30)),
                    _service.SendAsync(new SearchChatsOnServer(query, new SearchChatTypeFilterBot(), 30)), _service.SendAsync(new SearchPublicChats(query, new SearchChatTypeFilterBot())));
                if (!_visible || cancel.IsCancellationRequested || version != _searchVersion) return;
                Results.ItemsSource = requests.OfType<Telegram.Td.Api.Chats>().SelectMany(x => x.ChatIds).Distinct().Select(_service.GetChat)
                    .Where(x => x?.Type is ChatTypePrivate user && _service.GetUser(user.UserId)?.Type is UserTypeBot).ToArray();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (_visible && version == _searchVersion) await ShowErrorAsync(ex.Message); }
        }
        private void Result_Click(object sender, ItemClickEventArgs e)
        {
            if (_busy || !(e.ClickedItem is Chat chat) || !(chat.Type is ChatTypePrivate user)) return;
            _botId = user.UserId; Results.ItemsSource = null; UpdateControls();
        }
        private void Clear_Click(object sender, RoutedEventArgs e) { if (!_busy) { _botId = 0; UpdateControls(); } }
        private void RecipientsMode_Click(object sender, RoutedEventArgs e)
        {
            if (_loaded && !_busy) _recipients = _recipientModes.Switch(_recipients, Exclude.IsChecked == true);
            UpdateControls();
        }
        private void FillRecipients(StackPanel panel, long[] ids, bool excluded)
        {
            panel.Children.Clear();
            if (excluded == (Exclude.IsChecked == true))
            {
                foreach (var category in new[] { "ExistingChats", "NewChats", "Contacts", "NonContacts" })
                {
                    bool selected = category == "ExistingChats" ? _recipients.SelectExistingChats : category == "NewChats" ? _recipients.SelectNewChats : category == "Contacts" ? _recipients.SelectContacts : _recipients.SelectNonContacts;
                    if (!selected) continue;
                    var categoryButton = new DesktopSettingsButton { Content = DesktopBusinessMessagesView.CategoryLabel(category), Badge = "×" };
                    categoryButton.Click += (s, e) => { if (_busy) return; DesktopBusinessMessagesView.SetCategory(_recipients, category, false); UpdateControls(); };
                    panel.Children.Add(categoryButton);
                }
            }
            foreach (var id in ids)
            {
                var button = new DesktopSettingsButton { Content = _service.GetChat(id)?.Title ?? id.ToString(), Badge = "×" };
                button.Click += (s, e) =>
                {
                    if (_busy) return;
                    if (excluded) _recipients.ExcludedChatIds = _recipients.ExcludedChatIds.Where(x => x != id).ToArray();
                    else _recipients.ChatIds = _recipients.ChatIds.Where(x => x != id).ToArray();
                    UpdateControls();
                };
                panel.Children.Add(button);
            }
        }
        private async void AddIncluded_Click(object sender, RoutedEventArgs e) => await PickRecipientsAsync(false);
        private async void AddExcluded_Click(object sender, RoutedEventArgs e) => await PickRecipientsAsync(true);
        private async Task PickRecipientsAsync(bool excluded)
        {
            if (_busy || !_loaded) return;
            _busy = true; UpdateControls();
            try
            {
                var selected = await DesktopBusinessMessagesView.PickRecipientsAsync(_service, _recipients, excluded, excluded == (Exclude.IsChecked == true));
                if (selected != null && _visible) _recipients = selected;
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        internal static BusinessBotRights BuildRights(bool[] rights)
            => new BusinessBotRights { CanReply = rights[0], CanReadMessages = rights[1], CanDeleteSentMessages = rights[2], CanDeleteAllMessages = rights[3],
                CanEditName = rights[4], CanEditBio = rights[5], CanEditProfilePhoto = rights[6], CanEditUsername = rights[7],
                CanViewGiftsAndStars = rights[8], CanSellGifts = rights[9], CanChangeGiftSettings = rights[10], CanTransferAndUpgradeGifts = rights[11],
                CanTransferStars = rights[12], CanManageStories = rights[13] };
        private async void Done_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !Done.IsEnabled) return;
            _busy = true; UpdateControls();
            try
            {
                BaseObject result;
                if (_botId == 0) result = await _service.SendAsync(new DeleteBusinessConnectedBot(_originalBotId));
                else
                {
                    var recipients = DesktopBusinessMessagesView.CloneRecipients(_recipients); recipients.ExcludeSelected = Exclude.IsChecked == true;
                    result = await _service.SendAsync(new SetBusinessConnectedBot(new BusinessConnectedBot(_botId, recipients, BuildRights(_rights.Select(x => x.IsChecked == true).ToArray()))));
                }
                if (result is Ok) { if (_visible) _saved(); }
                else await ShowErrorAsync((result as Error)?.Message ?? Label("ErrorOccurred"));
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        private Task ShowErrorAsync(string message) => !_visible ? Task.CompletedTask : MessagePopup.ShowAsync(message, Label("BusinessBots"), Strings.Resources.OK);
    }
}
