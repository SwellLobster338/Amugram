// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PostStoryPopup from Unigram 2738a528, adapted to the Mobile dialog/picker stack.
using System;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Drawers;
using Amugram.ViewModels.Drawers;
using Amugram.Services;
using Amugram.Views.Popups;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopPostStoryPopup : ContentPopup
    {
        private readonly IProtoService _service;
        private readonly ApplicationDataContainer _settings;
        private long[] _everyone = new long[0], _contacts = new long[0], _selected = new long[0], _friends = new long[0];
        private int _pick = -1;
        private int _captionLimit;
        private bool _initializing = true, _premium, _premiumRequested, _accepted;
        private Flyout _emoji;
        public FormattedText Caption => CaptionInput.GetFormattedText();
        public int ActivePeriod => (int)((ComboBoxItem)Period.SelectedItem).Tag * 3600;
        public bool IsPostedToChatPage => Keep.IsChecked == true;
        public bool ProtectContent => AllowScreenshots.IsChecked != true;
        public StoryPrivacySettings PrivacySettings => Contacts.IsChecked == true ? (StoryPrivacySettings)new StoryPrivacySettingsContacts(_contacts)
            : CloseFriends.IsChecked == true ? new StoryPrivacySettingsCloseFriends()
            : SelectedContacts.IsChecked == true ? new StoryPrivacySettingsSelectedUsers(_selected)
            : (StoryPrivacySettings)new StoryPrivacySettingsEveryone(_everyone);
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);

        public DesktopPostStoryPopup(IProtoService service, FormattedText caption)
        {
            InitializeComponent();
            _service = service;
            _settings = ApplicationData.Current.LocalSettings.CreateContainer("DesktopStories_" + service.SessionId, ApplicationDataCreateDisposition.Always);
            Title = Label("StoryPrivacyAlertTitle");
            PrimaryButtonText = string.Empty; SecondaryButtonText = Strings.Resources.Cancel;
            Closed += (s, e) => _emoji?.Hide();
            _captionLimit = (int)(service.Options.TryGetValue<long>("story_caption_length_max", out var maximum) ? maximum : 200);
            CaptionInput.SetText(caption);
            _premium = service.GetUser(service.Options.MyId)?.IsPremium == true;
            _everyone = _settings.Values["EveryoneExcept"] as long[] ?? new long[0];
            _contacts = _settings.Values["ContactsExcept"] as long[] ?? new long[0];
            _selected = _settings.Values["Selected"] as long[] ?? new long[0];
            foreach (var hours in new[] { 6, 12, 24, 48 })
                Period.Items.Add(new ComboBoxItem { Tag = hours, Content = Locale.Declension("Hours", hours) });
            Period.SelectedIndex = 2;
            var choice = _settings.Values["Privacy"] as int? ?? 0;
            (choice == 1 ? Contacts : choice == 2 ? CloseFriends : choice == 3 ? SelectedContacts : Everyone).IsChecked = true;
            _initializing = false;
            UpdateLists(); UpdateCaption();
            KeepInfo.Text = Locale.Declension("Desktop.StoryKeepInfo", 24);
        }
        private void Send_Click(object sender, RoutedEventArgs args)
        {
            if (!Send.IsEnabled || Caption.Text.Length > _captionLimit) return;
            if (SelectedContacts.IsChecked == true && _selected.Length == 0) { _pick = 3; Hide(); return; }
            _accepted = true;
            _settings.Values["Privacy"] = Contacts.IsChecked == true ? 1 : CloseFriends.IsChecked == true ? 2 : SelectedContacts.IsChecked == true ? 3 : 0;
            _settings.Values["EveryoneExcept"] = _everyone;
            _settings.Values["ContactsExcept"] = _contacts;
            _settings.Values["Selected"] = _selected;
            Hide(ContentDialogResult.Primary);
        }
        private void Emoji_Click(object sender, RoutedEventArgs args)
        {
            if (_emoji == null)
            {
                var drawer = new EmojiDrawer { Width = 300, Height = 360, DataContext = StickerDrawerViewModel.GetForCurrentView(_service.SessionId) };
                drawer.ItemClick += (s, e) => { if (e.ClickedItem is EmojiData emoji) CaptionInput.InsertText(emoji.Value); else if (e.ClickedItem is string text) CaptionInput.InsertText(text); };
                drawer.CustomEmojiClick += (id, emoji) => CaptionInput.InsertText(emoji, new[] { new TextEntity(0, emoji.Length, new TextEntityTypeCustomEmoji(id)) });
                _emoji = new Flyout { Content = drawer, Placement = FlyoutPlacementMode.Top };
            }
            _emoji.ShowAt(EmojiButton);
        }
        public async Task<bool> ChooseAsync()
        {
            var closeFriends = await _service.SendAsync(new GetCloseFriends()) as Telegram.Td.Api.Users;
            if (closeFriends != null) _friends = closeFriends.UserIds.ToArray();
            UpdateLists();
            while (true)
            {
                _accepted = false;
                await MessageDialogExtensions.ShowQueuedAsync(this);
                if (_premiumRequested)
                {
                    _premiumRequested = false;
                    await MessagePopup.ShowAsync(LocaleService.Current.GetString("Additional.StoryPostPremium"), Title?.ToString(), Strings.Resources.OK);
                    continue;
                }
                if (_pick < 0) return _accepted;
                var pick = _pick; _pick = -1;
                var selected = pick == 0 ? _everyone : pick == 1 ? _contacts : pick == 2 ? _friends : _selected;
                foreach (var id in selected) await _service.SendAsync(new CreatePrivateChat(id, true));
                var title = Label(pick < 2 ? "StoryPrivacyAlertExcludedContactsTitle" : pick == 2 ? "StoryPrivacyAlertCloseFriendsTitle" : "StoryPrivacyAlertSelectContactsTitle");
                var chats = await SharePopup.PickChatsAsync(title, selected);
                if (chats != null)
                {
                    var ids = chats.Select(chat => _service.GetUser(chat)).Where(user => user != null && !_service.IsSavedMessages(user)).Select(user => user.Id).Distinct().ToArray();
                    if (pick == 0) _everyone = ids;
                    else if (pick == 1) _contacts = ids;
                    else if (pick == 3) _selected = ids;
                    else
                    {
                        var result = await _service.SendAsync(new SetCloseFriends(ids));
                        if (result is Error error) await MessagePopup.ShowAsync(error.Message, title, Strings.Resources.OK);
                        else _friends = ids;
                    }
                    UpdateLists();
                }
            }
        }
        private void List_Click(object sender, RoutedEventArgs args)
        {
            _pick = sender == EveryoneList ? 0 : sender == ContactsList ? 1 : sender == CloseFriendsList ? 2 : 3;
            (_pick == 0 ? Everyone : _pick == 1 ? Contacts : _pick == 2 ? CloseFriends : SelectedContacts).IsChecked = true;
            Hide();
        }
        private void UpdateLists()
        {
            EveryoneList.Content = _everyone.Length > 0 ? Locale.Declension("Desktop.StoryPrivacyOptionExcludePeople", _everyone.Length) : Label("StoryPrivacyOptionContactsDetail");
            ContactsList.Content = _contacts.Length > 0 ? Locale.Declension("Desktop.StoryPrivacyOptionExcludePeople", _contacts.Length) : Label("StoryPrivacyOptionContactsDetail");
            CloseFriendsList.Content = _friends.Length > 0 ? Locale.Declension("Desktop.StoryPrivacyOptionPeople", _friends.Length) : Label("StoryPrivacyOptionCloseFriendsDetail");
            SelectedContactsList.Content = _selected.Length > 0 ? Locale.Declension("Desktop.StoryPrivacyOptionPeople", _selected.Length) : Label("StoryPrivacyOptionSelectedContactsDetail");
        }
        private void Period_SelectionChanged(object sender, SelectionChangedEventArgs args)
        {
            if (_initializing || Period.SelectedItem == null) return;
            if (!_premium && (int)((ComboBoxItem)Period.SelectedItem).Tag != 24)
            {
                _initializing = true; Period.SelectedIndex = 2; _initializing = false;
                _premiumRequested = true; Hide();
            }
            KeepInfo.Text = Locale.Declension("Desktop.StoryKeepInfo", (int)((ComboBoxItem)Period.SelectedItem).Tag);
        }
        private void Caption_TextChanged(object sender, RoutedEventArgs args) { if (!_initializing) UpdateCaption(); }
        private void UpdateCaption()
        {
            var remaining = _captionLimit - Caption.Text.Length;
            CaptionCount.Visibility = remaining < 25 ? Visibility.Visible : Visibility.Collapsed;
            CaptionCount.Text = remaining.ToString();
            IsPrimaryButtonEnabled = remaining >= 0;
            Send.IsEnabled = remaining >= 0;
        }
    }
}
