using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reactive.Linq;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Gallery;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.ViewModels.Chats;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Users;
using Amugram.Views.Supergroups;
using Amugram.Views.Users;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.UI.Text;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;
using Point = Windows.Foundation.Point;

namespace Amugram.Views
{
    internal static class ProfileAccentPaletteResolver
    {
        internal static IList<int> Resolve(ProfileAccentColor color, ElementTheme theme)
        {
            if (color == null)
            {
                return Array.Empty<int>();
            }

            var themedColors = theme == ElementTheme.Dark ? color.DarkThemeColors : color.LightThemeColors;
            var palette = themedColors?.PaletteColors;
            return palette == null ? Array.Empty<int>() : palette.ToArray();
        }

        internal static Brush CreateBrush(IList<int> palette)
        {
            if (palette == null || palette.Count == 0)
            {
                return null;
            }

            if (palette.Count == 1)
            {
                return new SolidColorBrush(ToColor(palette[0]));
            }

            var count = Math.Min(2, palette.Count);
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };

            for (var index = 0; index < count; index++)
            {
                brush.GradientStops.Add(new GradientStop
                {
                    Color = ToColor(palette[index]),
                    Offset = index / (double)(count - 1)
                });
            }

            return brush;
        }

        private static Windows.UI.Color ToColor(int rgb)
        {
            return Windows.UI.Color.FromArgb(255,
                (byte)((rgb & 0x00ff0000) >> 16),
                (byte)((rgb & 0x0000ff00) >> 8),
                (byte)(rgb & 0x000000ff));
        }
    }

    public sealed partial class ProfilePage : HostedPage, IProfileDelegate, Navigation.INavigablePage, IHandle<UpdateProfileAccentColors>, IHandle<UpdateDefaultBackground>
    {
        public ProfileViewModel ViewModel => DataContext as ProfileViewModel;

        protected override Size MeasureOverride(Size availableSize)
        {
            // W10M's Pivot fails when its first layout has a zero-height viewport.
            // SizeChanged runs after Arrange, so establish the viewport before Measure.
            UpdateSharedMediaHeight(availableSize.Height);
            return base.MeasureOverride(availableSize);
        }

        private void UpdateSharedMediaHeight(double viewportHeight)
        {
            if (SharedMedia == null || double.IsNaN(viewportHeight) || double.IsInfinity(viewportHeight)) return;
            var height = Math.Max(64, viewportHeight - 16);
            if (SharedMedia.Height != height) SharedMedia.Height = height;
        }

        public ProfilePage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<ProfileViewModel, IProfileDelegate>(this);
            SharedMedia.DataContext = ViewModel.ChatSharedMedia;
            SharedMedia.ViewModel.Delegate = SharedMedia;

            if (ApiInfo.CanAddContextRequestedEvent)
            {
                DescriptionLabel.AddHandler(ContextRequestedEvent, new TypedEventHandler<UIElement, ContextRequestedEventArgs>(About_ContextRequested), true);
                DescriptionPanel.AddHandler(ContextRequestedEvent, new TypedEventHandler<UIElement, ContextRequestedEventArgs>(Description_ContextRequested), true);
            }
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            _openedFromCurrentChat = e.Parameter is string route && route.StartsWith("current-chat:", StringComparison.Ordinal);
            UpdateSendMessageVisibility(ViewModel.Chat);
            ViewModel.Aggregator.Subscribe(this);
            SharedMedia.OnNavigatedTo(e);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            ViewModel.Aggregator.Unsubscribe(this);
            SharedMedia.OnNavigatedFrom(e);
        }

        private bool _photoOpening;
        private bool _openedFromCurrentChat;

        private async void Photo_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null || _photoOpening)
            {
                return;
            }

            _photoOpening = true;
            try
            {
                var service = ViewModel.ProtoService;
                if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeSecret)
                {
                    var user = service.GetUser(chat);
                    if (user == null || user.ProfilePhoto == null)
                    {
                        return;
                    }

                    var userFull = service.GetUserFull(user.Id)
                        ?? await service.SendAsync(new GetUserFullInfo(user.Id)) as UserFullInfo;
                    if (ViewModel.Chat?.Id != chat.Id) return;
                    if (userFull?.Photo == null)
                    {
                        return;
                    }

                    var viewModel = new UserPhotosViewModel(ViewModel.ProtoService, ViewModel.Aggregator, user, userFull);
                    await GalleryView.GetForCurrentView().ShowAsync(viewModel, () => Photo);
                }
                else if (chat.Type is ChatTypeBasicGroup)
                {
                    var basicGroupFull = service.GetBasicGroupFull(chat)
                        ?? await service.SendAsync(new GetBasicGroupFullInfo(((ChatTypeBasicGroup)chat.Type).BasicGroupId)) as BasicGroupFullInfo;
                    if (ViewModel.Chat?.Id != chat.Id) return;
                    if (basicGroupFull?.Photo == null)
                    {
                        return;
                    }

                    var viewModel = new ChatPhotosViewModel(ViewModel.ProtoService, ViewModel.Aggregator, chat, basicGroupFull.Photo);
                    await GalleryView.GetForCurrentView().ShowAsync(viewModel, () => Photo);
                }
                else if (chat.Type is ChatTypeSupergroup)
                {
                    var supergroupFull = service.GetSupergroupFull(chat)
                        ?? await service.SendAsync(new GetSupergroupFullInfo(((ChatTypeSupergroup)chat.Type).SupergroupId)) as SupergroupFullInfo;
                    if (ViewModel.Chat?.Id != chat.Id) return;
                    if (supergroupFull?.Photo == null)
                    {
                        return;
                    }

                    var viewModel = new ChatPhotosViewModel(ViewModel.ProtoService, ViewModel.Aggregator, chat, supergroupFull.Photo);
                    await GalleryView.GetForCurrentView().ShowAsync(viewModel, () => Photo);
                }
            }
            catch (Exception ex)
            {
                if (ViewModel.Chat?.Id == chat.Id)
                    await Amugram.Controls.MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally
            {
                _photoOpening = false;
            }
        }

        private void Notifications_Toggled(object sender, RoutedEventArgs e)
        {
            var toggle = sender as ToggleSwitch;
            if (toggle.FocusState != FocusState.Unfocused)
            {
                ViewModel.ToggleMuteCommand.Execute(toggle.IsOn);
            }
        }

        #region Delegate

        private int _personalChatLoadVersion;
        private Chat _personalChat;
        private bool _openingMainMiniApp;

        private async void MainMiniApp_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (_openingMainMiniApp || !(chat?.Type is ChatTypePrivate peer)) return;
            var user = ViewModel.ProtoService.GetUser(peer.UserId);
            if (!(user?.Type is UserTypeBot bot) || !bot.HasMainWebApp) return;
            var service = ViewModel.ProtoService;
            var origin = ViewModel.NavigationService.Content;
            bool IsCurrent() => ViewModel.Chat?.Id == chat.Id &&
                ReferenceEquals(service, ViewModel.ProtoService) &&
                ReferenceEquals(origin, ViewModel.NavigationService.Content);
            _openingMainMiniApp = true;
            try
            {
                var result = await ViewModel.ProtoService.SendAsync(new GetMainWebApp(
                    chat.Id, user.Id, string.Empty, new WebAppOpenParameters { ApplicationName = "Amugram", Theme = MiniAppTheme.Create() }));
                if (!IsCurrent()) return;
                if (result is MainWebApp app && Uri.TryCreate(app.Url?.Url, UriKind.Absolute, out var uri)
                    && uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo))
                {
                    string canonicalLink = null;
                    var username = user.GetActiveUsername();
                    if (!string.IsNullOrEmpty(username))
                    {
                        try
                        {
                            var link = await service.SendAsync(new GetInternalLink(
                                new InternalLinkTypeMainWebApp(username, string.Empty, new WebAppOpenModeFullSize()), false)) as HttpUrl;
                            if (Uri.TryCreate(link?.Url, UriKind.Absolute, out var candidate) && MiniAppHomeScreen.IsCanonicalLink(candidate))
                                canonicalLink = candidate.AbsoluteUri;
                        }
                        catch (Exception) { }
                    }
                    if (!IsCurrent()) return;
                    ViewModel.NavigationService.Navigate(typeof(MiniAppPage), new Dictionary<string, object>
                    {
                        ["service"] = ViewModel.ProtoService, ["url"] = uri.AbsoluteUri,
                        ["launchId"] = 0L, ["botId"] = user.Id, ["buttonText"] = string.Empty, ["keyboard"] = false,
                        ["sourceChatId"] = chat.Id, ["canonicalLink"] = canonicalLink
                    });
                }
                else
                {
                    var ru = LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                    var dialog = new ContentDialog { Title = "Amugram", Content = ru ? "Не удалось открыть приложение." : "Unable to open the app.", CloseButtonText = "OK" };
                    await dialog.ShowAsync();
                }
            }
            finally { _openingMainMiniApp = false; }
        }

        public void UpdateChat(Chat chat)
        {
            MainMiniAppButton.Visibility = Visibility.Collapsed;
            ++_personalChatLoadVersion;
            _personalChat = null;
            PersonalChatButton.Visibility = Visibility.Collapsed;
            UpdateSendMessageVisibility(chat);
            UpdateModernProfileFeatures(chat);
            SharedMedia.Tab = null;
            SharedMedia.UpdateSharedCount(chat);
            UpdateChatTitle(chat);
            UpdateChatPhoto(chat);

            var unmuted = ViewModel.CacheService.GetNotificationSettingsMuteFor(chat) == 0;
            Notifications.IsOn = unmuted;
            NotificationGlyph.Text = unmuted ? Icons.Unmute : Icons.Mute;

            Call.Visibility = Visibility.Collapsed;
        }

        public void UpdateChatTitle(Chat chat)
        {
            var user = ViewModel.IsMyProfile
                ? ViewModel.ProtoService.GetUser(ViewModel.ProtoService.Options.MyId) ?? ViewModel.ProtoService.GetUser(chat)
                : ViewModel.ProtoService.GetUser(chat);
            // Saved Messages is a private chat with the account itself, but a
            // profile page must identify the account as a person. GetTitle(chat)
            // intentionally returns "Saved Messages" for the dialog list.
            var title = ViewModel.IsMyProfile
                ? user?.GetFullName() ?? string.Empty
                : ViewModel.ProtoService.GetTitle(chat);
            EmojiFontFallback.ApplySelectedEmoji(Title, title);
            EmojiFontFallback.ApplySelectedEmoji(TitleInfo, title);
            UpdateProfileAccentBadges(chat);
            var statusOwner = (object)ViewModel.ProtoService.GetUser(chat) ?? chat;
            CustomEmojiInlineHelper.UpdateEmojiStatus(ViewModel.ProtoService, statusOwner, EmojiStatus, 19);
            CustomEmojiInlineHelper.UpdateEmojiStatus(ViewModel.ProtoService, statusOwner, EmojiStatusInfo, 17);
        }

        private void UpdateProfileAccentBadges(Chat chat)
        {
            var color = chat == null || chat.ProfileAccentColorId < 0
                ? null
                : ViewModel?.ProtoService?.GetProfileAccentColor(chat.ProfileAccentColorId);
            var theme = SettingsService.Current.Appearance.GetCalculatedElementTheme();
            var palette = ProfileAccentPaletteResolver.Resolve(color, theme);
            var brush = ProfileAccentPaletteResolver.CreateBrush(palette);

            SetProfileAccentBadge(ProfileAccentBadge, brush);
            SetProfileAccentBadge(ProfileAccentBadgeInfo, brush);
        }

        public void Handle(UpdateProfileAccentColors update)
        {
            if (Dispatcher.HasThreadAccess)
            {
                UpdateProfileAccentBadges(ViewModel?.Chat);
                return;
            }

            Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (ViewModel != null)
                {
                    UpdateProfileAccentBadges(ViewModel.Chat);
                }
            });
        }

        public void Handle(UpdateDefaultBackground update)
        {
            if (Dispatcher.HasThreadAccess)
            {
                if (update.ForDarkTheme == (SettingsService.Current.Appearance.GetCalculatedElementTheme() == ElementTheme.Dark))
                {
                    UpdateProfileAccentBadges(ViewModel?.Chat);
                }
                return;
            }

            Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (ViewModel != null && update.ForDarkTheme == (SettingsService.Current.Appearance.GetCalculatedElementTheme() == ElementTheme.Dark))
                {
                    UpdateProfileAccentBadges(ViewModel.Chat);
                }
            });
        }

        private static void SetProfileAccentBadge(Border badge, Brush brush)
        {
            if (badge == null)
            {
                return;
            }

            badge.Background = brush;
            badge.Visibility = brush == null ? Visibility.Collapsed : Visibility.Visible;
        }

        public void UpdateChatPhoto(Chat chat)
        {
            var user = ViewModel.IsMyProfile
                ? ViewModel.ProtoService.GetUser(ViewModel.ProtoService.Options.MyId) ?? ViewModel.ProtoService.GetUser(chat)
                : null;
            // Do not fall back to the Saved Messages star when the own profile
            // user has not reached the cache yet.
            Photo.Source = ViewModel.IsMyProfile
                ? user != null ? PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 64) : null
                : PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 64);
            PhotoInfo.Source = Photo.Source;
        }

        public void UpdateChatNotificationSettings(Chat chat)
        {
            var unmuted = ViewModel.CacheService.GetNotificationSettingsMuteFor(chat) == 0;
            NotificationGlyph.Text = unmuted ? Icons.Unmute : Icons.Mute;
        }

        public void UpdateUser(Chat chat, User user, bool secret)
        {
            if (user == null || chat?.Id != ViewModel.Chat?.Id)
            {
                return;
            }

            MainMiniAppButton.Visibility = !secret && user.Type is UserTypeBot bot && bot.HasMainWebApp
                ? Visibility.Visible : Visibility.Collapsed;
            MainMiniAppLabel.Text = LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true
                ? "Открыть приложение" : "Open App";

            UpdateChatTitle(chat);
            if (ViewModel.IsMyProfile)
            {
                UpdateChatPhoto(chat);
            }

            Subtitle.Text = LastSeenConverter.GetLabel(user, true);
            SubtitleInfo.Text = Subtitle.Text;

            Verified.Visibility = (user.VerificationStatus?.IsVerified == true) ? Visibility.Visible : Visibility.Collapsed;

            UserPhone.Badge = PhoneNumber.Format(user.PhoneNumber);
            UserPhone.Visibility = string.IsNullOrEmpty(user.PhoneNumber) ? Visibility.Collapsed : Visibility.Visible;

            Username.Badge = $"{user.GetActiveUsername()}";
            Username.Visibility = string.IsNullOrEmpty(user.GetActiveUsername()) ? Visibility.Collapsed : Visibility.Visible;

            DescriptionTitle.Text = user.Type is UserTypeBot ? Strings.Resources.DescriptionPlaceholder : Strings.Resources.UserBio;

            if (user.Id == ViewModel.CacheService.Options.MyId)
            {
                NotificationsPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                NotificationsPanel.Visibility = Visibility.Visible;
            }

            if (secret)
            {
                UserStartSecret.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (user.Type is UserTypeBot ||
                    user.Id == ViewModel.CacheService.Options.MyId ||
                    LastSeenConverter.IsServiceUser(user) ||
                    LastSeenConverter.IsSupportUser(user) ||
                    user.Type is UserTypeDeleted)
                {
                    MiscPanel.Visibility = Visibility.Collapsed;
                    UserStartSecret.Visibility = Visibility.Collapsed;
                }
                else
                {
                    MiscPanel.Visibility = Visibility.Visible;
                    UserStartSecret.Visibility = Visibility.Visible;
                }

                SecretLifetime.Visibility = Visibility.Collapsed;
                SecretHashKey.Visibility = Visibility.Collapsed;
            }

            // Unused:
            Location.Visibility = Visibility.Collapsed;

            GroupLeave.Visibility = Visibility.Collapsed;
            GroupInvite.Visibility = Visibility.Collapsed;

            ChannelMembersPanel.Visibility = Visibility.Collapsed;
            MembersPanel.Visibility = Visibility.Collapsed;
            //Admins.Visibility = Visibility.Collapsed;
            //Banned.Visibility = Visibility.Collapsed;
            //Restricted.Visibility = Visibility.Collapsed;
            //Members.Visibility = Visibility.Collapsed;
        }

        private async void LoadPersonalChat(long profileId, long personalChatId)
        {
            var version = ++_personalChatLoadVersion;
            _personalChat = null;
            PersonalChatButton.Visibility = Visibility.Collapsed;
            if (personalChatId == 0) return;

            var service = ViewModel.ProtoService;
            var personal = service.GetChat(personalChatId);
            if (personal == null)
            {
                try { personal = await service.SendAsync(new GetChat(personalChatId)) as Chat; }
                catch { return; }
            }
            if (version != _personalChatLoadVersion || ViewModel.Chat?.Id != profileId || personal == null) return;
            _personalChat = personal;
            PersonalChatTitle.Text = service.GetTitle(personal);
            PersonalChatPhoto.SetChat(service, personal, 36);
            PersonalChatButton.Visibility = Visibility.Visible;
        }

        private void PersonalChat_Click(object sender, RoutedEventArgs e)
        {
            if (_personalChat != null) ViewModel.OpenPersonalChat(_personalChat);
        }

        public void UpdateUserFullInfo(Chat chat, User user, UserFullInfo fullInfo, bool secret, bool accessToken)
        {
            if (user == null || fullInfo == null || chat?.Id != ViewModel.Chat?.Id)
            {
                return;
            }

            LoadPersonalChat(chat.Id, fullInfo.PersonalChatId);
            UpdateProfileAudio(fullInfo.FirstProfileAudio);

            if (user.Type is UserTypeBot)
            {
                GetEntities(fullInfo.GetShareTextCompat());
                DescriptionPanel.Visibility = string.IsNullOrEmpty(fullInfo.GetShareTextCompat()) ? Visibility.Collapsed : Visibility.Visible;
            }
            else
            {
                GetEntities(fullInfo.Bio.Text);
                DescriptionPanel.Visibility = string.IsNullOrEmpty(fullInfo.Bio.Text) ? Visibility.Collapsed : Visibility.Visible;
            }

            //UserCommonChats.Badge = fullInfo.GroupInCommonCount;
            //UserCommonChats.Visibility = fullInfo.GroupInCommonCount > 0 ? Visibility.Visible : Visibility.Collapsed;

            if (fullInfo.GroupInCommonCount > 0)
            {
                SharedMedia.Tab = new UserCommonChatsView { DataContext = ViewModel.UserCommonChats, IsEmbedded = true, GroupInCommonCount = fullInfo.GroupInCommonCount };
            }
            else
            {
                SharedMedia.Tab = null;
            }

            Call.Visibility = fullInfo.CanBeCalled ? Visibility.Visible : Visibility.Collapsed;
            Edit.Visibility = user?.Id == ViewModel.ProtoService.Options.MyId ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateUserStatus(Chat chat, User user)
        {
            Subtitle.Text = LastSeenConverter.GetLabel(user, true);
            SubtitleInfo.Text = Subtitle.Text;
        }



        public void UpdateSecretChat(Chat chat, SecretChat secretChat)
        {
            if (secretChat.State is SecretChatStateReady ready)
            {
                SecretLifetime.Badge = chat.MessageAutoDeleteTime > 0 ? Locale.FormatTtl(chat.MessageAutoDeleteTime) : Strings.Resources.ShortMessageLifetimeForever;
                //SecretIdenticon.Source = PlaceholderHelper.GetIdenticon(secretChat.KeyHash, 24);

                MiscPanel.Visibility = Visibility.Visible;
                SecretLifetime.Visibility = Visibility.Visible;
                SecretHashKey.Visibility = Visibility.Visible;
            }
            else
            {
                MiscPanel.Visibility = Visibility.Collapsed;
                SecretLifetime.Visibility = Visibility.Collapsed;
                SecretHashKey.Visibility = Visibility.Collapsed;
            }
        }



        public void UpdateBasicGroup(Chat chat, BasicGroup group)
        {
            Subtitle.Text = Locale.Declension("Members", group.MemberCount);
            SubtitleInfo.Text = Subtitle.Text;

            DescriptionTitle.Text = Strings.Resources.DescriptionPlaceholder;

            GroupInvite.Visibility = group.Status is ChatMemberStatusCreator || (group.Status is ChatMemberStatusAdministrator administrator && administrator.Rights.CanInviteUsers) || chat.Permissions.CanInviteUsers ? Visibility.Visible : Visibility.Collapsed;

            Edit.Visibility = chat.Permissions.CanChangeInfo || group.Status is ChatMemberStatusCreator || group.Status is ChatMemberStatusAdministrator ? Visibility.Visible : Visibility.Collapsed;
            Edit.Glyph = Icons.Edit;

            ToolTipService.SetToolTip(Edit, Strings.Resources.ChannelEdit);

            // Unused:
            Call.Visibility = Visibility.Collapsed;

            Verified.Visibility = Visibility.Collapsed;
            UserPhone.Visibility = Visibility.Collapsed;
            Location.Visibility = Visibility.Collapsed;
            Username.Visibility = Visibility.Collapsed;

            DescriptionPanel.Visibility = Visibility.Collapsed;

            //UserCommonChats.Visibility = Visibility.Collapsed;
            UserStartSecret.Visibility = Visibility.Collapsed;

            MiscPanel.Visibility = Visibility.Collapsed;

            SecretLifetime.Visibility = Visibility.Collapsed;
            SecretHashKey.Visibility = Visibility.Collapsed;

            GroupLeave.Visibility = Visibility.Collapsed;

            ChannelMembersPanel.Visibility = Visibility.Collapsed;
            MembersPanel.Visibility = Visibility.Collapsed;
            //Admins.Visibility = Visibility.Collapsed;
            //Banned.Visibility = Visibility.Collapsed;
            //Restricted.Visibility = Visibility.Collapsed;
            //Members.Visibility = Visibility.Collapsed;

            SharedMedia.Tab = new SupergroupMembersView { DataContext = ViewModel.SupergroupMembers, IsEmbedded = true };
        }

        public void UpdateBasicGroupFullInfo(Chat chat, BasicGroup group, BasicGroupFullInfo fullInfo)
        {
            GetEntities(fullInfo.Description);
            DescriptionPanel.Visibility = string.IsNullOrEmpty(fullInfo.Description) ? Visibility.Collapsed : Visibility.Visible;

            ViewModel.Members = new SortedObservableCollection<ChatMember>(new ChatMemberComparer(ViewModel.ProtoService, true), fullInfo.Members);
        }



        public void UpdateSupergroup(Chat chat, Supergroup group)
        {
            UpdateModernProfileFeatures(chat);
            UpdateProfileAccentBadges(chat);
            Subtitle.Text = Locale.Declension(group.IsChannel ? "Subscribers" : "Members", group.MemberCount);
            SubtitleInfo.Text = Subtitle.Text;

            DescriptionTitle.Text = Strings.Resources.DescriptionPlaceholder;

            Automation.SetToolTip(Edit, group.IsChannel ? Strings.Resources.ManageChannelMenu : Strings.Resources.ManageGroupMenu);

            Call.Visibility = Visibility.Collapsed;
            Edit.Visibility = group.Status is ChatMemberStatusCreator || group.Status is ChatMemberStatusAdministrator ? Visibility.Visible : Visibility.Collapsed;
            Edit.Glyph = Icons.Edit;

            Verified.Visibility = (group.VerificationStatus?.IsVerified == true) ? Visibility.Visible : Visibility.Collapsed;

            Username.Badge = $"{group.GetActiveUsername()}";
            Username.Visibility = string.IsNullOrEmpty(group.GetActiveUsername()) ? Visibility.Collapsed : Visibility.Visible;

            Location.Visibility = group.HasLocation ? Visibility.Visible : Visibility.Collapsed;

            if (group.IsChannel && !(group.Status is ChatMemberStatusCreator) && !(group.Status is ChatMemberStatusLeft) && !(group.Status is ChatMemberStatusBanned))
            {
                MiscPanel.Visibility = Visibility.Visible;
                GroupLeave.Visibility = Visibility.Visible;
            }
            else
            {
                MiscPanel.Visibility = Visibility.Collapsed;
                GroupLeave.Visibility = Visibility.Collapsed;
            }

            GroupInvite.Visibility = !group.IsChannel && (group.Status is ChatMemberStatusCreator || (group.Status is ChatMemberStatusAdministrator administrator && administrator.Rights.CanInviteUsers) || chat.Permissions.CanInviteUsers) ? Visibility.Visible : Visibility.Collapsed;

            ChannelMembersPanel.Visibility = group.IsChannel && (group.Status is ChatMemberStatusCreator || group.Status is ChatMemberStatusAdministrator) ? Visibility.Visible : Visibility.Collapsed;
            MembersPanel.Visibility = group.IsChannel ? Visibility.Collapsed : Visibility.Collapsed;
            //Admins.Visibility = Visibility.Collapsed;
            //Banned.Visibility = Visibility.Collapsed;
            //Restricted.Visibility = Visibility.Collapsed;
            //Members.Visibility = Visibility.Collapsed;

            if (!group.IsChannel && (ViewModel.Members == null || group.MemberCount < 200 && group.MemberCount != ViewModel.Members.Count))
            {
                ViewModel.Members = ViewModel.CreateMembers(group.Id);
            }

            // Unused:
            UserPhone.Visibility = Visibility.Collapsed;
            //UserCommonChats.Visibility = Visibility.Collapsed;
            UserStartSecret.Visibility = Visibility.Collapsed;
            SecretLifetime.Visibility = Visibility.Collapsed;
            SecretHashKey.Visibility = Visibility.Collapsed;

            if (group.IsChannel)
            {
                //SharedMedia.Tab = null;
            }
            else
            {
                SharedMedia.Tab = new SupergroupMembersView { DataContext = ViewModel.SupergroupMembers, IsEmbedded = true };
            }
        }

        public void UpdateSupergroupFullInfo(Chat chat, Supergroup group, SupergroupFullInfo fullInfo)
        {
            UpdateSendMessageVisibility(chat, fullInfo);
            GetEntities(fullInfo.Description);
            DescriptionPanel.Visibility = string.IsNullOrEmpty(fullInfo.Description) ? Visibility.Collapsed : Visibility.Visible;

            Location.Visibility = fullInfo.Location != null ? Visibility.Visible : Visibility.Collapsed;
            Location.Badge = fullInfo.Location?.Address;

            CommunityPanel.Visibility = fullInfo.CommunityId > 0 ? Visibility.Visible : Visibility.Collapsed;
            var community = fullInfo.CommunityId > 0 ? ViewModel.ProtoService.GetCommunity(fullInfo.CommunityId) : null;
            CommunityButton.Badge = community?.Name;

            Admins.Badge = fullInfo.AdministratorCount;
            //Admins.Visibility = fullInfo.AdministratorCount > 0 ? Visibility.Visible : Visibility.Collapsed;

            Banned.Badge = fullInfo.BannedCount;
            //Banned.Visibility = fullInfo.BannedCount > 0 ? Visibility.Visible : Visibility.Collapsed;

            //Restricted.Badge = fullInfo.RestrictedCount;
            //Restricted.Visibility = fullInfo.RestrictedCount > 0 ? Visibility.Visible : Visibility.Collapsed;

            Members.Badge = fullInfo.MemberCount;
            //Members.Visibility = fullInfo.CanGetMembers && group.IsChannel ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateSendMessageVisibility(Chat chat, SupergroupFullInfo knownFullInfo = null)
        {
            var visible = !ViewModel.IsMyProfile && chat != null;
            // Opening the same group from its own profile adds no destination.
            // Linked channel discussions remain a separate destination.
            if (visible && _openedFromCurrentChat && !(chat.Type is ChatTypeSupergroup channel && channel.IsChannel))
            {
                visible = false;
            }
            if (visible && chat.Type is ChatTypeSupergroup super && super.IsChannel)
            {
                var fullInfo = knownFullInfo ?? ViewModel.ProtoService.GetSupergroupFull(chat);
                visible = fullInfo != null && fullInfo.LinkedChatId != 0;
            }

            SendMessage.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }



        public void UpdateFile(File file)
        {
            var chat = ViewModel.Chat;
            if (chat != null && chat.UpdateFile(file))
            {
                Photo.Source = PlaceholderHelper.GetChat(null, chat, 64);
            }

            //for (int i = 0; i < ScrollingHost.Items.Count; i++)
            //{
            //    var member = ScrollingHost.Items[i] as ChatMember;

            //    var user = ViewModel.ProtoService.GetUser(member.UserId);
            //    if (user == null)
            //    {
            //        return;
            //    }

            //    if (user.UpdateFile(file))
            //    {
            //        var container = ScrollingHost.ContainerFromIndex(i) as ListViewItem;
            //        if (container == null)
            //        {
            //            return;
            //        }

            //        var content = container.ContentTemplateRoot as Grid;

            //        var photo = content.Children[0] as ProfilePicture;
            //        photo.Source = PlaceholderHelper.GetUser(null, user, 36);
            //    }
            //}
        }

        #endregion

        #region Context menu

        private void About_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            MessageHelper.Hyperlink_ContextRequested(null, sender, args);
        }

        private void About_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            e.Handled = true;
        }

        private void Description_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var flyout = FlyoutBase.GetAttachedFlyout(sender as FrameworkElement) as MenuFlyout;
            if (flyout == null)
            {
                return;
            }

            if (args.TryGetPosition(sender, out Point point))
            {
                if (point.X < 0 || point.Y < 0)
                {
                    point = new Point(Math.Max(point.X, 0), Math.Max(point.Y, 0));
                }

                flyout.ShowAt(sender, point);
            }
            else
            {
                flyout.ShowAt(sender as FrameworkElement);
            }
        }

        private void Menu_ContextRequested(object sender, RoutedEventArgs e)
        {
            var flyout = new MenuFlyout();

            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeSecret)
            {
                var userId = chat.Type is ChatTypePrivate privata ? privata.UserId : chat.Type is ChatTypeSecret secret ? secret.UserId : 0;
                if (userId != ViewModel.CacheService.Options.MyId)
                {
                    var user = ViewModel.CacheService.GetUser(userId);
                    if (user == null)
                    {
                        return;
                    }

                    var fullInfo = ViewModel.CacheService.GetUserFull(userId);
                    if (fullInfo == null)
                    {
                        return;
                    }

                    if (chat.CanBeReported)
                    {
                        flyout.CreateFlyoutItem(ViewModel.ReportCommand, Strings.Resources.ReportChat, new FontIcon { Glyph = Icons.Report });
                    }

                    //if (fullInfo.CanBeCalled)
                    //{
                    //    callItem = menu.addItem(call_item, R.drawable.ic_call_white_24dp);
                    //}
                    if (user.IsContact)
                    {
                        flyout.CreateFlyoutItem(ViewModel.ShareCommand, Strings.Resources.ShareContact, new FontIcon { Glyph = Icons.Share });
                        flyout.CreateFlyoutItem(chat.IsBlockedCompat() ? ViewModel.UnblockCommand : ViewModel.BlockCommand, chat.IsBlockedCompat() ? Strings.Resources.Unblock : Strings.Resources.BlockContact, new FontIcon { Glyph = chat.IsBlockedCompat() ? Icons.Banned : Icons.Banned });
                        flyout.CreateFlyoutItem(ViewModel.EditCommand, Strings.Resources.EditContact, new FontIcon { Glyph = Icons.Edit });
                        flyout.CreateFlyoutItem(ViewModel.DeleteCommand, Strings.Resources.DeleteContact, new FontIcon { Glyph = Icons.Delete });
                    }
                    else
                    {
                        if (user.Type is UserTypeBot bot)
                        {
                            if (bot.CanJoinGroups)
                            {
                                flyout.CreateFlyoutItem(ViewModel.InviteCommand, Strings.Resources.BotInvite, new FontIcon { Glyph = Icons.AddUser });
                            }

                            flyout.CreateFlyoutItem(null, Strings.Resources.BotShare, new FontIcon { Glyph = Icons.Share });
                        }
                        else
                        {
                            flyout.CreateFlyoutItem(ViewModel.AddCommand, Strings.Resources.AddContact, new FontIcon { Glyph = Icons.AddUser });
                        }

                        if (user.PhoneNumber.Length > 0)
                        {
                            flyout.CreateFlyoutItem(ViewModel.ShareCommand, Strings.Resources.ShareContact, new FontIcon { Glyph = Icons.Share });
                            flyout.CreateFlyoutItem(chat.IsBlockedCompat() ? ViewModel.UnblockCommand : ViewModel.BlockCommand, chat.IsBlockedCompat() ? Strings.Resources.Unblock : Strings.Resources.BlockContact, new FontIcon { Glyph = chat.IsBlockedCompat() ? Icons.Banned : Icons.Banned });
                        }
                        else
                        {
                            if (user.Type is UserTypeBot)
                            {
                                flyout.CreateFlyoutItem(chat.IsBlockedCompat() ? ViewModel.UnblockCommand : ViewModel.BlockCommand, chat.IsBlockedCompat() ? Strings.Resources.BotRestart : Strings.Resources.BotStop, new FontIcon { Glyph = chat.IsBlockedCompat() ? Icons.Banned : Icons.Banned });
                            }
                            else
                            {
                                flyout.CreateFlyoutItem(chat.IsBlockedCompat() ? ViewModel.UnblockCommand : ViewModel.BlockCommand, chat.IsBlockedCompat() ? Strings.Resources.Unblock : Strings.Resources.BlockContact, new FontIcon { Glyph = chat.IsBlockedCompat() ? Icons.Banned : Icons.Banned });
                            }
                        }
                    }
                }
                else
                {
                    flyout.CreateFlyoutItem(ViewModel.ShareCommand, Strings.Resources.ShareContact, new FontIcon { Glyph = Icons.Share });
                }
            }
            //if (writeButton != null)
            //{
            //    boolean isChannel = ChatObject.isChannel(currentChat);
            //    if (isChannel && !ChatObject.canChangeChatInfo(currentChat) || !isChannel && !currentChat.admin && !currentChat.creator && currentChat.admins_enabled)
            //    {
            //        writeButton.setImageResource(R.drawable.floating_message);
            //        writeButton.setPadding(0, AndroidUtilities.dp(3), 0, 0);
            //    }
            //    else
            //    {
            //        writeButton.setImageResource(R.drawable.floating_camera);
            //        writeButton.setPadding(0, 0, 0, 0);
            //    }
            //}
            if (chat.Type is ChatTypeSupergroup super)
            {
                var supergroup = ViewModel.ProtoService.GetSupergroup(super.SupergroupId);
                if (supergroup == null)
                {
                    return;
                }

                if (chat.CanBeReported)
                {
                    flyout.CreateFlyoutItem(ViewModel.ReportCommand, Strings.Resources.ReportChat, new FontIcon { Glyph = Icons.Report });
                }

                if (supergroup.Status is ChatMemberStatusCreator || supergroup.Status is ChatMemberStatusAdministrator)
                {
                    if (supergroup.IsChannel)
                    {
                        //flyout.CreateFlyoutItem(ViewModel.EditCommand, Strings.Resources.ManageChannelMenu, new FontIcon { Glyph = Icons.Edit });
                    }
                    else
                    {
                        flyout.CreateFlyoutItem(ViewModel.EditCommand, Strings.Resources.ManageGroupMenu, new FontIcon { Glyph = Icons.Edit });
                    }
                }

                var fullInfo = ViewModel.ProtoService.GetSupergroupFull(super.SupergroupId);

                if (fullInfo != null && fullInfo.CanGetStatistics)
                {
                    flyout.CreateFlyoutItem(ViewModel.StatisticsCommand, Strings.Resources.Statistics, new FontIcon { Glyph = Icons.Statistics });
                }

                if (!super.IsChannel)
                {
                    flyout.CreateFlyoutItem(ViewModel.MembersCommand, Strings.Resources.SearchMembers, new FontIcon { Glyph = Icons.Search });

                    if (!(supergroup.Status is ChatMemberStatusCreator) && !(supergroup.Status is ChatMemberStatusLeft) && !(supergroup.Status is ChatMemberStatusBanned))
                    {
                        flyout.CreateFlyoutItem(ViewModel.DeleteCommand, Strings.Resources.LeaveMegaMenu, new FontIcon { Glyph = Icons.Delete });
                    }
                }
                else if (supergroup.HasLinkedChat)
                {
                    flyout.CreateFlyoutItem(ViewModel.DiscussCommand, Strings.Resources.ViewDiscussion, new FontIcon { Glyph = Icons.Message });
                }
            }
            else if (chat.Type is ChatTypeBasicGroup basic)
            {
                var basicGroup = ViewModel.ProtoService.GetBasicGroup(basic.BasicGroupId);
                if (basicGroup == null)
                {
                    return;
                }

                if (chat.CanBeReported)
                {
                    flyout.CreateFlyoutItem(ViewModel.ReportCommand, Strings.Resources.ReportChat, new FontIcon { Glyph = Icons.Report });
                }

                if (chat.Permissions.CanChangeInfo || basicGroup.Status is ChatMemberStatusCreator || basicGroup.Status is ChatMemberStatusAdministrator)
                {
                    flyout.CreateFlyoutItem(ViewModel.EditCommand, Strings.Resources.ChannelEdit, new FontIcon { Glyph = Icons.Edit });
                }

                flyout.CreateFlyoutItem(ViewModel.MembersCommand, Strings.Resources.SearchMembers, new FontIcon { Glyph = Icons.Search });

                flyout.CreateFlyoutItem(ViewModel.DeleteCommand, Strings.Resources.DeleteAndExit, new FontIcon { Glyph = Icons.Delete });
            }

            flyout.CreateFlyoutItem(null, Strings.Resources.AddShortcut, new FontIcon { Glyph = Icons.Pin });

            if (flyout.Items.Count > 0)
            {
                if (ApiInfo.CanUseNewFlyoutPlacementMode)
                {
                    flyout.Placement = FlyoutPlacementMode.BottomEdgeAlignedRight;
                }

                flyout.ShowAt((Button)sender);
            }
        }

        #endregion

        #region Entities

        private void GetEntities(string text)
        {
            DescriptionSpan.Inlines.Clear();

            var response = ViewModel.ProtoService.Execute(new GetTextEntities(text));
            if (response is TextEntities entities)
            {
                ReplaceEntities(DescriptionSpan, text, entities.Entities);
            }
            else
            {
                EmojiFontFallback.AppendSelectedEmojiInlines(DescriptionSpan.Inlines, text);
            }
        }

        private void ReplaceEntities(Span span, string text, IList<TextEntity> entities)
        {
            var previous = 0;

            foreach (var entity in entities.OrderBy(x => x.Offset))
            {
                if (entity.Offset > previous)
                {
                    EmojiFontFallback.AppendSelectedEmojiInlines(span.Inlines, text.Substring(previous, entity.Offset - previous));
                }

                if (entity.Length + entity.Offset > text.Length)
                {
                    previous = entity.Offset + entity.Length;
                    continue;
                }

                if (entity.Type is TextEntityTypeBold)
                {
                    var bold = new Span { FontWeight = FontWeights.SemiBold };
                    EmojiFontFallback.AppendSelectedEmojiInlines(bold.Inlines, text.Substring(entity.Offset, entity.Length));
                    span.Inlines.Add(bold);
                }
                else if (entity.Type is TextEntityTypeItalic)
                {
                    var italic = new Span { FontStyle = FontStyle.Italic };
                    EmojiFontFallback.AppendSelectedEmojiInlines(italic.Inlines, text.Substring(entity.Offset, entity.Length));
                    span.Inlines.Add(italic);
                }
                else if (entity.Type is TextEntityTypeCode)
                {
                    span.Inlines.Add(new Run { Text = text.Substring(entity.Offset, entity.Length), FontFamily = new FontFamily("Consolas") });
                }
                else if (entity.Type is TextEntityTypePre || entity.Type is TextEntityTypePreCode)
                {
                    // TODO any additional
                    span.Inlines.Add(new Run { Text = text.Substring(entity.Offset, entity.Length), FontFamily = new FontFamily("Consolas") });
                }
                else if (entity.Type is TextEntityTypeUrl || entity.Type is TextEntityTypeEmailAddress || entity.Type is TextEntityTypePhoneNumber || entity.Type is TextEntityTypeMention || entity.Type is TextEntityTypeHashtag || entity.Type is TextEntityTypeCashtag || entity.Type is TextEntityTypeBotCommand)
                {
                    var hyperlink = new Hyperlink();
                    var data = text.Substring(entity.Offset, entity.Length);

                    hyperlink.Click += (s, args) => Entity_Click(entity.Type, data);
                    EmojiFontFallback.AppendSelectedEmojiInlines(hyperlink.Inlines, data);
                    //hyperlink.Foreground = foreground;
                    span.Inlines.Add(hyperlink);

                    if (entity.Type is TextEntityTypeUrl)
                    {
                        MessageHelper.SetEntityData(hyperlink, data);
                    }
                }
                else if (entity.Type is TextEntityTypeTextUrl || entity.Type is TextEntityTypeMentionName)
                {
                    var hyperlink = new Hyperlink();
                    object data;
                    if (entity.Type is TextEntityTypeTextUrl textUrl)
                    {
                        data = textUrl.Url;
                        MessageHelper.SetEntityData(hyperlink, textUrl.Url);
                        ToolTipService.SetToolTip(hyperlink, textUrl.Url);
                    }
                    else if (entity.Type is TextEntityTypeMentionName mentionName)
                    {
                        data = mentionName.UserId;
                    }

                    hyperlink.Click += (s, args) => Entity_Click(entity.Type, null);
                    EmojiFontFallback.AppendSelectedEmojiInlines(hyperlink.Inlines, text.Substring(entity.Offset, entity.Length));
                    //hyperlink.Foreground = foreground;
                    span.Inlines.Add(hyperlink);
                }

                previous = entity.Offset + entity.Length;
            }

            if (text.Length > previous)
            {
                EmojiFontFallback.AppendSelectedEmojiInlines(span.Inlines, text.Substring(previous));
            }
        }

        private void Entity_Click(TextEntityType type, string data)
        {
            if (type is TextEntityTypeBotCommand)
            {

            }
            else if (type is TextEntityTypeEmailAddress)
            {
                ViewModel.OpenUrl("mailto:" + data, false);
            }
            else if (type is TextEntityTypePhoneNumber)
            {
                ViewModel.OpenUrl("tel:" + data, false);
            }
            else if (type is TextEntityTypeHashtag || type is TextEntityTypeCashtag)
            {

            }
            else if (type is TextEntityTypeMention)
            {
                ViewModel.OpenUsername(data);
            }
            else if (type is TextEntityTypeMentionName mentionName)
            {
                ViewModel.OpenUser(mentionName.UserId);
            }
            else if (type is TextEntityTypeTextUrl textUrl)
            {
                ViewModel.OpenUrl(textUrl.Url, true);
            }
            else if (type is TextEntityTypeUrl)
            {
                ViewModel.OpenUrl(data, false);
            }
        }

        #endregion

        private double _scrollingHost;
        private bool _scrollingHostDisabled = false;

        private double _sharedMedia;
        private bool _sharedMediaDisabled = true;

        private void ScrollingHost_ViewChanged(object sender, ScrollViewerViewChangedEventArgs args)
        {
            var scrollViewer = sender as ScrollViewer;
            SharedMedia.UpdateMediaViewport(scrollViewer);
            if (_scrollingHostDisabled)
            {
                if (!args.IsIntermediate)
                {
                    scrollViewer.ChangeView(null, scrollViewer.ScrollableHeight, null, true);
                }

                _scrollingHost = scrollViewer.VerticalOffset;
                return;
            }

            if (scrollViewer.VerticalOffset >= scrollViewer.ScrollableHeight - 12 && _scrollingHost < scrollViewer.VerticalOffset)
            {
                _scrollingHostDisabled = true;
                SetScrollMode(false);

                _sharedMediaDisabled = false;
                SharedMedia.SetScrollMode(true);
            }

            _scrollingHost = scrollViewer.VerticalOffset;
        }

        private void SharedMedia_ViewChanged(object sender, ScrollViewerViewChangedEventArgs args)
        {
            var scrollViewer2 = sender as ScrollViewer;
            if (_sharedMediaDisabled)
            {
                if (!args.IsIntermediate)
                {
                    scrollViewer2.ChangeView(null, 12, null, false);
                }

                _sharedMedia = scrollViewer2.VerticalOffset;
                return;
            }

            if (!args.IsIntermediate && scrollViewer2.VerticalOffset <= 12)
            {
                _scrollingHostDisabled = false;
                _sharedMediaDisabled = true;
                SetScrollMode(true);
                SharedMedia.SetScrollMode(false);
            }

            _sharedMedia = scrollViewer2.VerticalOffset;
        }

        private void SetScrollMode(bool enable)
        {
            if (enable)
            {
                ScrollingHost.VerticalScrollMode = ScrollMode.Auto;
                ScrollingHost.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                ScrollingHost.ChangeView(null, ScrollingHost.ScrollableHeight - 48, null, false);

                ScrollingInfo.Visibility = Visibility.Visible;
                InfoPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                ScrollingHost.ChangeView(null, ScrollingHost.ScrollableHeight, null, true);
                ScrollingHost.VerticalScrollMode = ScrollMode.Disabled;
                ScrollingHost.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;

                ScrollingInfo.Visibility = Visibility.Collapsed;
                InfoPanel.Visibility = Visibility.Visible;
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            ScrollingHost.ViewChanged += ScrollingHost_ViewChanged;
            SharedMedia.ViewChanged += SharedMedia_ViewChanged;
            SharedMedia.ProfileTopRequested -= SharedMedia_ProfileTopRequested;
            SharedMedia.ProfileTopRequested += SharedMedia_ProfileTopRequested;
        }

        private void SharedMedia_ProfileTopRequested(object sender, EventArgs e)
        {
            if (!_scrollingHostDisabled) return;
            _scrollingHostDisabled = false;
            _sharedMediaDisabled = true;
            SetScrollMode(true);
            SharedMedia.SetScrollMode(false);
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateSharedMediaHeight(e.NewSize.Height);
        }

        public void OnBackRequested(HandledRoutedEventArgs args)
        {
            if (_scrollingHostDisabled)
            {
                _scrollingHostDisabled = false;
                SharedMedia.SetScrollMode(false);

                //SetScrollMode(true);
                ScrollingHost.VerticalScrollMode = ScrollMode.Auto;
                ScrollingHost.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                ScrollingHost.ChangeView(null, 0, null, false);

                ScrollingInfo.Visibility = Visibility.Visible;
                InfoPanel.Visibility = Visibility.Collapsed;

                args.Handled = true;
            }
        }
    }
}
