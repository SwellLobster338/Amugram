using Microsoft.Graphics.Canvas.Geometry;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Common.Chats;
using Amugram.Controls;
using Amugram.Controls.Messages;
using Amugram.Converters;
using Amugram.Navigation;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Controls.Cells
{
    public enum MessageTicksState
    {
        None,
        Pending,
        Failed,
        Sent,
        Read
    }

    public sealed partial class ChatCell : ToggleButton
    {
        // The small Windows Mobile app quota is shared with the Mini App engine.
        private static bool UseCompactResources =>
            Windows.System.MemoryManager.AppMemoryUsageLimit > 0 &&
            Windows.System.MemoryManager.AppMemoryUsageLimit <= 512UL * 1024 * 1024;

        private Chat _chat;
        private string _titleText;
        private string _briefInfoText;
        private ChatList _chatList;

        private IProtoService _protoService;
        private IChatListDelegate _delegate;

        private Visual _onlineBadge;
        private bool? _onlineBadgeVisible;
        private RectangleGeometry _briefRichClip;

        private IProtoService _photoProtoService;
        private long _photoChatId = long.MinValue;
        private int _photoChatFileId = int.MinValue;
        private int _photoUserFileId = int.MinValue;
        private string _photoTitle;
        private bool _photoIsSavedMessages;
        private bool _photoIsReplies;
        private bool _photoIsDeletedAccount;

        private bool _expanded = false;
        private DateTime _ignoreClickUntil;

        private MessageTicksState _ticksState;

        private bool _isForum;
        private int _forumPreviewGeneration;
        private long _forumPreviewLoadingChatId;
        private int _forumPreviewLoadingGeneration;
        private long _forumDisplayedTopicsChatId;
        private List<ForumTopicPreview> _forumDisplayedTopics;
        private List<ContentControl> _previewEmojiHolders;
        private double _previewNaturalWidth;
        private object _previewContentKey, _previewDraftKey, _previewServiceKey;
        private string _previewFromKey, _previewDraftLabelKey;
        private double _previewFontSizeKey;
        private bool _previewForumKey;

        private const int ForumPreviewCacheLimit = 128;
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private static int _startupConstructionSamples;
        private static int _startupFastUpdateSamples;
#endif
        private static readonly object _forumPreviewSync = new object();
        private static readonly Dictionary<long, ForumPreviewCacheEntry> _forumPreviewCache = new Dictionary<long, ForumPreviewCacheEntry>();
        private static readonly Comparison<TextEntity> _textEntityOffsetComparer = CompareTextEntityOffsets;

        private sealed class ForumPreviewCacheEntry
        {
            public DateTime UpdatedAt;
            public List<ForumTopicPreview> Topics;
        }

        private sealed class ForumTopicPreview
        {
            public string Name;
            public int Color;
            public bool IsClosed;
        }

        public ChatCell()
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var sample = Interlocked.Increment(ref _startupConstructionSamples);
            var measureStartup = sample <= 11;
            var constructionStart = measureStartup ? Stopwatch.GetTimestamp() : 0;
#else
            const bool measureStartup = false;
#endif

            InitializeComponent();
            // Cached account frames may be detached while downloads complete.
            // Reconcile the overlay when this row returns to the visual tree.
            Loaded += (s, e) => { if (_chat != null) UpdateAvatarFallback(_chat); };
            Photo.AvatarFileReady += OnAvatarFileReady;
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var xamlComplete = measureStartup ? Stopwatch.GetTimestamp() : 0;
#endif
            InitializeSelection();
            InitializeTicks();

            _onlineBadge = ElementCompositionPreview.GetElementVisual(OnlineBadge);
            _onlineBadge.CenterPoint = new Vector3(6.5f);
            _onlineBadge.Opacity = 0;
            _onlineBadge.Scale = new Vector3(0);

#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measureStartup)
            {
                var constructorComplete = Stopwatch.GetTimestamp();
                var xamlMilliseconds = (xamlComplete - constructionStart) * 1000.0 / Stopwatch.Frequency;
                var constructorMilliseconds = (constructorComplete - xamlComplete) * 1000.0 / Stopwatch.Frequency;
                StartupDiagnostics.Trace("ChatCell.construct index=" + sample
                    + ":xamlMs=" + xamlMilliseconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
                    + ":restMs=" + constructorMilliseconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            }
#endif
        }

        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new ChatCellAutomationPeer(this);
        }

        public void UpdateService(IProtoService protoService, IChatListDelegate delegato)
        {
            _protoService = protoService;
            _delegate = delegato;
        }

        public void UpdateChat(IProtoService protoService, IChatListDelegate delegato, Chat chat, ChatList chatList)
        {
            _protoService = protoService;
            _delegate = delegato;

            Update(chat, chatList, false);
        }

        public void UpdateChatFast(IProtoService protoService, IChatListDelegate delegato, Chat chat, ChatList chatList)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var measureStartup = _startupFastUpdateSamples < 11;
            var sample = measureStartup ? ++_startupFastUpdateSamples : 0;
            var stepStart = measureStartup ? Stopwatch.GetTimestamp() : 0;
#else
            const bool measureStartup = false;
#endif
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var positionTicks = 0L;
            var identityTicks = 0L;
            var previewTicks = 0L;
            var unreadTicks = 0L;
            var resetTicks = 0L;
            var transientTicks = 0L;
#endif

            _protoService = protoService;
            _delegate = delegato;

            // The first pass is used while the virtualized list is trying to
            // present its first frame. Keep the row's identity and readable
            // message preview, but defer work that is decorative or can issue
            // additional file/UI work until the phase-2 callback.
            _chat = chat;
            _chatList = chatList;
            Tag = chat;

            var position = chat.GetPosition(chatList);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measureStartup)
            {
                var now = Stopwatch.GetTimestamp();
                positionTicks = now - stepStart;
                stepStart = now;
            }
#endif

            SetTitleText(_protoService.GetTitle(chat));
            EmojiStatusIcon.Visibility = Visibility.Collapsed;
            UpdateChatPhoto(chat);
            UpdateChatType(chat);
            UpdateForumMode(chat, false);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measureStartup)
            {
                var now = Stopwatch.GetTimestamp();
                identityTicks = now - stepStart;
                stepStart = now;
            }
#endif

            UpdateChatLastMessage(chat, position, false, false, measureStartup);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measureStartup)
            {
                var now = Stopwatch.GetTimestamp();
                previewTicks = now - stepStart;
                stepStart = now;
            }
#endif
            UpdateChatUnreadMentionCount(chat, position);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measureStartup)
            {
                var now = Stopwatch.GetTimestamp();
                unreadTicks = now - stepStart;
                stepStart = now;
            }
#endif

            // A recycled cell may have been displaying a typing or rich-media
            // preview. Reset optional preview visuals until phase 2 refreshes
            // them for this chat.
            BriefInfo.Visibility = _isForum ? Visibility.Collapsed : Visibility.Visible;
            SetRichPreviewVisibility(Visibility.Collapsed);
            ForumBody.Visibility = _isForum ? Visibility.Visible : Visibility.Collapsed;
            MinithumbnailPanel.Visibility = Visibility.Collapsed;
            Minithumbnail.Visibility = Visibility.Collapsed;
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measureStartup)
            {
                var now = Stopwatch.GetTimestamp();
                resetTicks = now - stepStart;
                stepStart = now;
            }
#endif

            // Don't query transient chat actions or notification settings on
            // the first pass. Reset recycled-container state so stale typing
            // and mute indicators are never shown while phase 2 is pending.
            UpdateChatActions(chat, null, false);
            MutedIcon.Visibility = Visibility.Collapsed;
            VisualStateManager.GoToState(this, "Unmuted", false);

            _onlineBadgeVisible = null;
            OnlineBadge.Visibility = Visibility.Collapsed;

#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measureStartup)
            {
                transientTicks = Stopwatch.GetTimestamp() - stepStart;
                StartupDiagnostics.Trace("ChatCell.fastPhase index=" + sample
                    + ":positionMs=" + StartupMilliseconds(positionTicks)
                    + ":identityPhotoMs=" + StartupMilliseconds(identityTicks)
                    + ":previewMs=" + StartupMilliseconds(previewTicks)
                    + ":unreadMs=" + StartupMilliseconds(unreadTicks)
                    + ":resetMs=" + StartupMilliseconds(resetTicks)
                    + ":transientMs=" + StartupMilliseconds(transientTicks));
            }
#endif
        }

#if DEBUG || AMUGRAM_DIAGNOSTICS
        private static string StartupMilliseconds(long ticks)
        {
            return (ticks * 1000.0 / Stopwatch.Frequency).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        }
#endif

        private static int CompareTextEntityOffsets(TextEntity left, TextEntity right)
        {
            return left.Offset.CompareTo(right.Offset);
        }

        public void UpdateMessage(IProtoService protoService, IChatListDelegate delegato, Message message)
        {
            _protoService = protoService;
            _delegate = delegato;

            var chat = protoService.GetChat(message.ChatId);
            if (chat == null)
            {
                return;
            }

            UpdateChatTitle(chat);
            UpdateChatPhoto(chat);
            UpdateChatType(chat);
            UpdateNotificationSettings(chat);
            UpdateForumMode(chat);

            UpdateMinithumbnail(message);

            PinnedIcon.Visibility = Visibility.Collapsed;
            UnreadBadge.Visibility = Visibility.Collapsed;
            UnreadMentionsBadge.Visibility = Visibility.Collapsed;

            SetSelectedEmojiText(BriefInfo.Inlines, DraftLabel, string.Empty);
            SetSelectedEmojiText(BriefInfo.Inlines, FromLabel, UpdateFromLabel(chat, message) ?? string.Empty);
            SetSelectedEmojiText(BriefInfo.Inlines, BriefLabel, UpdateBriefLabel(chat, message, true, false) ?? string.Empty);
            UpdateCustomEmojiBrief(chat, message, false);
            TimeLabel.Text = UpdateTimeLabel(message) ?? string.Empty;
            StateIcon.Glyph = UpdateStateIcon(chat.LastReadOutboxMessageId, chat, null, message, message.SendingState);
        }

        public void UpdateChatList(IProtoService protoService, IChatListDelegate delegato, ChatList chatList)
        {
            _protoService = protoService;
            _delegate = delegato;

            // This virtualized row can replace a forum chat cell while its
            // preview request is still in flight. Clear its generation and
            // children before reusing the container for the archive entry.
            UpdateForumMode(null, false);
            BriefInfo.Visibility = Visibility.Visible;
            SetRichPreviewVisibility(Visibility.Collapsed);

            SetTitleText(Strings.Resources.ArchivedChats);
            ResetChatPhotoFingerprint();
            // This template is also recycled from ordinary chats. Reset every
            // account/peer adornment before assigning the fixed archive glyph,
            // otherwise a visible fallback or status can cover it.
            AvatarFallback.Visibility = Visibility.Collapsed;
            SavedMessagesBookmarkIcon.Visibility = Visibility.Collapsed;
            DeletedAccountIcon.Visibility = Visibility.Collapsed;
            AvatarFallbackLabel.Visibility = Visibility.Collapsed;
            EmojiStatusIcon.Content = null;
            EmojiStatusIcon.Visibility = Visibility.Collapsed;
            _onlineBadgeVisible = null;
            OnlineBadge.Visibility = Visibility.Collapsed;
            Photo.Source = PlaceholderHelper.GetGlyph(Icons.Archive, 0, 96);

            TypeIcon.Text = string.Empty;
            TypeIcon.Visibility = Visibility.Collapsed;
            if (VerifiedIcon != null) VerifiedIcon.Visibility = Visibility.Collapsed;
            UnreadMentionsBadge.Visibility = Visibility.Collapsed;
            PinnedIcon.Visibility = Visibility.Collapsed;

            SetSelectedEmojiText(BriefInfo.Inlines, DraftLabel, string.Empty);
            TimeLabel.Text = string.Empty;
            StateIcon.Glyph = string.Empty;
            FailedBadge.Visibility = Visibility.Collapsed;

            MutedIcon.Visibility = Visibility.Collapsed;

            MinithumbnailPanel.Visibility = Visibility.Collapsed;

            VisualStateManager.GoToState(this, "Muted", false);

            UpdateTicks(null);

            var unreadCount = protoService.GetUnreadCount(chatList);
            UnreadBadge.Visibility = unreadCount.UnreadChatCount.UnreadCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            UnreadLabel.Text = $"{unreadCount.UnreadChatCount.UnreadCount}";

            var response = (protoService as Amugram.Services.ProtoService)?.PeekChatList(chatList, 6);
            if (response is Telegram.Td.Api.Chats chats)
            {
                Visibility = chats.ChatIds.Count > 0 || unreadCount.UnreadChatCount.TotalCount > 0 ? Visibility.Visible : Visibility.Collapsed;
                BriefInfo.Inlines.Clear();
                _briefInfoText = string.Empty;

                foreach (var id in chats.ChatIds)
                {
                    var chat = protoService.GetChat(id);
                    if (chat == null)
                    {
                        continue;
                    }

                    if (BriefInfo.Inlines.Count > 0)
                    {
                        BriefInfo.Inlines.Add(new Run { Text = ", " });
                        _briefInfoText += ", ";
                    }

                    var start = BriefInfo.Inlines.Count;
                    AppendSelectedEmojiText(BriefInfo.Inlines, chat.Title);
                    _briefInfoText += chat.Title;
                    if (chat.IsUnread())
                    {
                        var foreground = App.Current.Resources["ListViewItemForegroundSelected"] as Brush;
                        for (var index = start; index < BriefInfo.Inlines.Count; index++)
                            if (BriefInfo.Inlines[index] is Run run) run.Foreground = foreground;
                    }
                }
            }
        }

        public string GetAutomationName()
        {
            if (_protoService == null || _chat == null)
            {
                return null;
            }

            return UpdateAutomation(_protoService, _chat, _chat.LastMessage);
        }

        private string UpdateAutomation(IProtoService protoService, Chat chat, Message message)
        {
            var builder = new StringBuilder();
            if (chat.Type is ChatTypeSecret)
            {
                builder.Append(Strings.Resources.AccDescrSecretChat);
                builder.Append(". ");
            }

            if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeSecret)
            {
                var user = protoService.GetUser(chat);
                if (user != null)
                {
                    if (user.Type is UserTypeBot)
                    {
                        builder.Append(Strings.Resources.Bot);
                        builder.Append(", ");
                    }
                    if (user.Id == protoService.Options.MyId)
                    {
                        builder.Append(Strings.Resources.SavedMessages);
                    }
                    else
                    {
                        builder.Append(user.GetFullName());
                    }

                    builder.Append(", ");
                }
            }
            else
            {
                if (chat.Type is ChatTypeSupergroup super && super.IsChannel)
                {
                    builder.Append(Strings.Resources.AccDescrChannel);
                }
                else
                {
                    builder.Append(Strings.Resources.AccDescrGroup);
                }

                builder.Append(", ");
                builder.Append(protoService.GetTitle(chat));
                builder.Append(", ");
            }

            if (chat.UnreadCount > 0)
            {
                builder.Append(Locale.Declension("NewMessages", chat.UnreadCount));
                builder.Append(", ");
            }

            if (message == null)
            {
                //AutomationProperties.SetName(this, builder.ToString());
                return builder.ToString();
            }

            //if (!message.IsOutgoing && message.SenderUserId != 0 && !message.IsService())
            if (ShowFrom(protoService, chat, message, out User fromUser))
            {
                if (message.IsOutgoing)
                {
                    if (!(chat.Type is ChatTypePrivate priv && priv.UserId == fromUser.Id) && !message.IsChannelPost)
                    {
                        builder.Append(Strings.Resources.FromYou);
                        builder.Append(": ");
                    }
                }
                else
                {
                    builder.Append(fromUser.GetFullName());
                    builder.Append(": ");
                }
            }

            if (chat.Type is ChatTypeSecret == false)
            {
                builder.Append(Automation.GetSummary(protoService, message));
            }

            var date = Locale.FormatDateAudio(message.Date);
            if (message.IsOutgoing)
            {
                builder.Append(string.Format(Strings.Resources.AccDescrSentDate, date));
            }
            else
            {
                builder.Append(string.Format(Strings.Resources.AccDescrReceivedDate, date));
            }

            //AutomationProperties.SetName(this, builder.ToString());
            return builder.ToString();
        }

        #region Updates

        public void UpdateChatLastMessage(Chat chat, ChatPosition position = null, bool renderCustomEmoji = true, bool updateMinithumbnail = true, bool traceStartup = false)
        {
            if (chat == null)
            {
                return;
            }

            if (position == null)
            {
                position = chat.GetPosition(_chatList);
            }

            var sampleStart = traceStartup ? Stopwatch.GetTimestamp() : 0;
            var draftTicks = 0L;
            var fromTicks = 0L;
            var briefTicks = 0L;
            var customEmojiTicks = 0L;
            var timeTicks = 0L;
            var stateTicks = 0L;

            SetSelectedEmojiText(BriefInfo.Inlines, DraftLabel, UpdateDraftLabel(chat) ?? string.Empty);
            if (traceStartup) { var now = Stopwatch.GetTimestamp(); draftTicks = now - sampleStart; sampleStart = now; }
            SetSelectedEmojiText(BriefInfo.Inlines, FromLabel, UpdateFromLabel(chat, position) ?? string.Empty);
            if (traceStartup) { var now = Stopwatch.GetTimestamp(); fromTicks = now - sampleStart; sampleStart = now; }
            SetSelectedEmojiText(BriefInfo.Inlines, BriefLabel, UpdateBriefLabel(chat, position) ?? string.Empty);
            if (traceStartup) { var now = Stopwatch.GetTimestamp(); briefTicks = now - sampleStart; sampleStart = now; }
            if (renderCustomEmoji)
            {
                UpdateCustomEmojiBrief(chat, chat.LastMessage, chat.DraftMessage != null);
            }
            else
            {
                ClearCustomEmojiBrief();
            }
            if (traceStartup) { var now = Stopwatch.GetTimestamp(); customEmojiTicks = now - sampleStart; sampleStart = now; }
            TimeLabel.Text = UpdateTimeLabel(chat, position) ?? string.Empty;
            if (traceStartup) { var now = Stopwatch.GetTimestamp(); timeTicks = now - sampleStart; sampleStart = now; }
            StateIcon.Glyph = UpdateStateIcon(chat.LastReadOutboxMessageId, chat, chat.DraftMessage, chat.LastMessage, chat.LastMessage?.SendingState);
            if (traceStartup) { var now = Stopwatch.GetTimestamp(); stateTicks = now - sampleStart; sampleStart = now; }
            FailedBadge.Visibility = chat.LastMessage?.SendingState is MessageSendingStateFailed ? Visibility.Visible : Visibility.Collapsed;

            if (_isForum)
            {
                EmojiFontFallback.ApplySelectedEmoji(ForumBriefLabel, (FromLabel.Text ?? string.Empty) + (BriefLabel.Text ?? string.Empty));
            }

            if (updateMinithumbnail)
            {
                UpdateMinithumbnail(chat.LastMessage);
            }
            HidePreviewWhileTyping();

#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (traceStartup)
            {
                var otherTicks = Stopwatch.GetTimestamp() - sampleStart;
                StartupDiagnostics.Trace("ChatCell.lastMessagePhase:content=" + (chat.LastMessage?.Content?.GetType().Name ?? "none")
                    + ":draftMs=" + StartupMilliseconds(draftTicks)
                    + ":fromMs=" + StartupMilliseconds(fromTicks)
                    + ":briefMs=" + StartupMilliseconds(briefTicks)
                    + ":customEmojiMs=" + StartupMilliseconds(customEmojiTicks)
                    + ":timeMs=" + StartupMilliseconds(timeTicks)
                    + ":stateMs=" + StartupMilliseconds(stateTicks)
                    + ":otherMs=" + StartupMilliseconds(otherTicks));
            }
#endif
        }

        public void UpdateChatReadInbox(Chat chat, ChatPosition position = null)
        {
            if (position == null)
            {
                position = chat.GetPosition(_chatList);
            }

            PinnedIcon.Visibility = (chat.UnreadCount == 0 && !chat.IsMarkedAsUnread) && (position?.IsPinned ?? false) ? Visibility.Visible : Visibility.Collapsed;
            UnreadBadge.Visibility = (chat.UnreadCount > 0 || chat.IsMarkedAsUnread) ? chat.UnreadMentionCount == 1 && chat.UnreadCount == 1 ? Visibility.Collapsed : Visibility.Visible : Visibility.Collapsed;
            UnreadLabel.Text = chat.UnreadCount > 0 ? chat.UnreadCount.ToString() : string.Empty;

            //UpdateAutomation(_protoService, chat, chat.LastMessage);
        }

        public void UpdateChatReadOutbox(Chat chat)
        {
            StateIcon.Glyph = UpdateStateIcon(chat.LastReadOutboxMessageId, chat, chat.DraftMessage, chat.LastMessage, chat.LastMessage?.SendingState);
        }

        public void UpdateChatIsMarkedAsUnread(Chat chat)
        {
            UpdateChatReadInbox(chat);
        }

        public void UpdateChatUnreadMentionCount(Chat chat, ChatPosition position = null)
        {
            UpdateChatReadInbox(chat, position);
            UnreadMentionsBadge.Visibility = chat.UnreadMentionCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateNotificationSettings(Chat chat)
        {
            var muted = _protoService.GetNotificationSettingsMuteFor(chat) > 0;
            VisualStateManager.GoToState(this, muted ? "Muted" : "Unmuted", false);
            MutedIcon.Visibility = muted ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SetTitleText(string title)
        {
            _titleText = title ?? string.Empty;
            EmojiFontFallback.ApplySelectedEmoji(TitleLabel, _titleText);
        }

        private void SetSelectedEmojiText(InlineCollection inlines, Run target, string text)
        {
            if (inlines == null || target == null) return;
            target.Text = text ?? string.Empty;
            _briefInfoText = (FromLabel.Text ?? string.Empty) + (DraftLabel.Text ?? string.Empty) + (BriefLabel.Text ?? string.Empty);

            inlines.Clear();
            AppendSelectedEmojiText(inlines, FromLabel.Text, App.Current.Resources["ChatFromLabelBrush"] as Brush);
            AppendSelectedEmojiText(inlines, DraftLabel.Text, App.Current.Resources["ChatDraftLabelBrush"] as Brush);
            AppendSelectedEmojiText(inlines, BriefLabel.Text, App.Current.Resources["PageHeaderDisabledBrush"] as Brush);
        }
        private static void AppendSelectedEmojiText(InlineCollection inlines, string text, Brush foreground = null)
        {
            if (inlines == null || string.IsNullOrEmpty(text)) return;
            var start = inlines.Count;
            EmojiFontFallback.AppendSelectedEmojiInlines(inlines, text);
            if (foreground == null) return;
            for (var index = start; index < inlines.Count; index++)
                if (inlines[index] is Run run) run.Foreground = foreground;
        }
        public void UpdateChatTitle(Chat chat)
        {
            SetTitleText(_protoService.GetTitle(chat));
            if (_protoService.IsSavedMessages(chat))
            {
                // Saved Messages is a virtual system chat, not a profile card.
                // Do not append the active account's custom emoji status to its title.
                EmojiStatusIcon.Content = null;
                EmojiStatusIcon.Visibility = Visibility.Collapsed;
                return;
            }

            var statusOwner = (object)_protoService.GetUser(chat) ?? chat;
            CustomEmojiInlineHelper.UpdateEmojiStatus(_protoService, statusOwner, EmojiStatusIcon, 18, chatListOnly: true);
        }

        public void UpdateChatPhoto(Chat chat)
        {
            var protoService = _protoService;
            var chatPhotoId = chat?.Photo?.Small?.Id ?? 0;
            var userPhotoId = 0;
            User photoUser = null;
            if (chat != null && protoService != null && protoService.TryGetUser(chat, out photoUser))
            {
                if (chatPhotoId == 0)
                {
                    userPhotoId = photoUser.ProfilePhoto?.Small?.Id ?? 0;
                }
            }

            // UpdateChatTitle runs immediately before this method in both row update paths.
            var title = chat == null ? null : _titleText ?? chat.Title;
            var isSavedMessages = chat != null && protoService?.IsSavedMessages(chat) == true;
            var isReplies = chat != null && protoService?.IsRepliesChat(chat) == true;
            var isDeletedAccount = photoUser != null && photoUser.Type is UserTypeDeleted;

            if (ReferenceEquals(_photoProtoService, protoService)
                && _photoChatId == (chat?.Id ?? 0)
                && _photoChatFileId == chatPhotoId
                && _photoUserFileId == userPhotoId
                && string.Equals(_photoTitle, title, StringComparison.Ordinal)
                && _photoIsSavedMessages == isSavedMessages
                && _photoIsReplies == isReplies
                && _photoIsDeletedAccount == isDeletedAccount)
            {
                return;
            }

            UpdateAvatarFallback(chat);
            Photo.SetChat(protoService, chat, 48);

            _photoProtoService = protoService;
            _photoChatId = chat?.Id ?? 0;
            _photoChatFileId = chatPhotoId;
            _photoUserFileId = userPhotoId;
            _photoTitle = title;
            _photoIsSavedMessages = isSavedMessages;
            _photoIsReplies = isReplies;
            _photoIsDeletedAccount = isDeletedAccount;
        }

        private void UpdateAvatarFallback(Chat chat, File completedFile = null)
        {
            // Virtualized chat rows move between ordinary peers, Saved Messages,
            // Replies and Deleted Account. Clear every identity layer first so
            // a recycled container can never briefly keep the previous peer's
            // glyph or badge while the next fallback is being composed.
            AvatarFallback.Visibility = Visibility.Collapsed;
            SavedMessagesBookmarkIcon.Visibility = Visibility.Collapsed;
            DeletedAccountIcon.Visibility = Visibility.Collapsed;
            AvatarFallbackLabel.Visibility = Visibility.Collapsed;

            var protoService = _protoService;
            File file = chat?.Photo?.Small;
            User photoUser = null;
            if (chat != null && protoService != null && protoService.TryGetUser(chat, out photoUser))
            {
                if (file == null) file = photoUser.ProfilePhoto?.Small;
            }
            if (protoService is ProtoService owner) file = owner.GetAvatarFile(file);
            if (completedFile != null && file?.Id == completedFile.Id)
                file = completedFile;

            var isSavedMessages = chat != null && protoService?.IsSavedMessages(chat) == true;
            var isReplies = chat != null && protoService?.IsRepliesChat(chat) == true;
            var isDeletedAccount = photoUser != null && photoUser.Type is UserTypeDeleted;
            // These virtual chats deliberately use their own identity glyphs,
            // even though Saved Messages resolves to the account's profile photo.
            var hasPhoto = !isSavedMessages && !isReplies && !isDeletedAccount
                && file != null && file.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(file.Local.Path);
            AvatarFallback.Visibility = hasPhoto ? Visibility.Collapsed : Visibility.Visible;
            AvatarFallback.Background = PlaceholderHelper.GetBrush(chat?.Id ?? 0);
            DeletedAccountIcon.Visibility = isDeletedAccount ? Visibility.Visible : Visibility.Collapsed;
            if (isDeletedAccount)
            {
                SavedMessagesBookmarkIcon.Visibility = Visibility.Collapsed;
                AvatarFallbackLabel.Visibility = Visibility.Collapsed;
                return;
            }

            if (isSavedMessages)
            {
                SavedMessagesBookmarkIcon.Visibility = Visibility.Visible;
                AvatarFallbackLabel.Visibility = Visibility.Collapsed;
            }
            else if (isReplies)
            {
                SavedMessagesBookmarkIcon.Visibility = Visibility.Collapsed;
                AvatarFallbackLabel.Visibility = Visibility.Visible;
                AvatarFallbackLabel.Text = "\u21A9";
                AvatarFallbackLabel.FontFamily = new FontFamily("Segoe UI");
                AvatarFallbackLabel.FontSize = 22;
            }
            else
            {
                SavedMessagesBookmarkIcon.Visibility = Visibility.Collapsed;
                AvatarFallbackLabel.Visibility = Visibility.Visible;
                var initials = chat == null ? null : InitialNameStringConverter.Convert(chat);
                AvatarFallbackLabel.Text = string.IsNullOrWhiteSpace(initials) ? "?" : initials;
                AvatarFallbackLabel.FontFamily = new FontFamily("Segoe UI");
                AvatarFallbackLabel.FontSize = 20;
            }
        }

        private void ResetChatPhotoFingerprint()
        {
            _photoProtoService = null;
            _photoChatId = long.MinValue;
            _photoChatFileId = int.MinValue;
            _photoUserFileId = int.MinValue;
            _photoTitle = null;
            _photoIsSavedMessages = false;
            _photoIsReplies = false;
            _photoIsDeletedAccount = false;
        }

        public void UpdateFile(Chat chat, File file, IProtoService proto)
        {
            // Refresh the XAML fallback when the profile picture file completes.
            // The ProfilePicture still owns image subscription and binding.
            if (ReferenceEquals(_protoService, proto) && _photoChatId == chat?.Id &&
                file != null && file.Local.IsDownloadingCompleted &&
                (file.Id == _photoChatFileId || file.Id == _photoUserFileId))
            {
                Photo.RefreshFile(proto, file);
                UpdateAvatarFallback(chat, file);
            }
        }

        private void OnAvatarFileReady(IProtoService proto, File file)
        {
            if (ReferenceEquals(_protoService, proto) && _chat != null && file != null &&
                (file.Id == _photoChatFileId || file.Id == _photoUserFileId))
                UpdateAvatarFallback(_chat, file);
        }

        public void UpdateChatActions(Chat chat, IDictionary<MessageSender, ChatAction> actions, bool renderCustomEmoji = true)
        {
            var wasTyping = TypingLabel.Visibility == Visibility.Visible;
            var typingText = actions != null && actions.Count > 0
                ? CollapseRepeatedTypingText(InputChatActionManager.GetTypingString(chat, actions, _protoService.GetUser, _protoService.GetChat, out ChatAction commonAction))
                : string.Empty;
            EmojiFontFallback.ApplySelectedEmoji(TypingLabel, typingText);

            if (!string.IsNullOrWhiteSpace(typingText))
            {
                TypingLabel.Visibility = Visibility.Visible;
                BriefInfo.Visibility = Visibility.Collapsed;
                SetRichPreviewVisibility(Visibility.Collapsed);
                ForumBody.Visibility = Visibility.Collapsed;
                MinithumbnailPanel.Visibility = Visibility.Collapsed;
                Minithumbnail.Visibility = Visibility.Collapsed;
            }
            else
            {
                TypingLabel.Visibility = Visibility.Collapsed;
                ForumBody.Visibility = _isForum ? Visibility.Visible : Visibility.Collapsed;
                Minithumbnail.Visibility = _isForum ? Visibility.Collapsed : Visibility.Visible;

                if (_isForum)
                {
                    BriefInfo.Visibility = Visibility.Collapsed;
                    SetRichPreviewVisibility(Visibility.Collapsed);
                }
                else if (renderCustomEmoji)
                {
                    UpdateCustomEmojiBrief(chat, chat.LastMessage, chat.DraftMessage != null);
                }
                else if (wasTyping)
                {
                    // A fast recycled-row refresh can end typing without rebuilding
                    // the preview. Restore the already populated preview surface.
                    SetRichPreviewVisibility(BriefRichSpan != null && BriefRichSpan.Inlines.Count > 0 ? Visibility.Visible : Visibility.Collapsed);
                    BriefInfo.Visibility = BriefRichInfo?.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                }
                if (wasTyping && !_isForum)
                    UpdateMinithumbnail(chat?.LastMessage);
                HidePreviewWhileTyping();
            }
        }

        private static string CollapseRepeatedTypingText(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var text = value.Trim();

            // Some old action aggregation paths on W10M return the exact same
            // participant/action phrase twice. Collapse only an exact duplicate,
            // never two genuinely different users/actions.
            if ((text.Length & 1) == 0)
            {
                var half = text.Length / 2;
                var first = text.Substring(0, half);
                var second = text.Substring(half);

                if (string.Equals(first, second, StringComparison.Ordinal))
                {
                    return first.Trim();
                }
            }

            // Also handle a duplicated phrase separated by one whitespace.
            for (var i = 1; i < text.Length; i++)
            {
                if (!char.IsWhiteSpace(text[i]))
                {
                    continue;
                }

                var first = text.Substring(0, i).Trim();
                var second = text.Substring(i).Trim();

                if (first.Length > 0 && string.Equals(first, second, StringComparison.Ordinal))
                {
                    return first;
                }
            }

            return text;
        }

        private void UpdateChatType(Chat chat)
        {
            var type = UpdateType(chat);
            TypeIcon.Text = type ?? string.Empty;
            TypeIcon.Visibility = Visibility.Collapsed;

            var verified = false;
            if (chat.Type is ChatTypePrivate privata)
            {
                verified = _protoService.GetUser(privata.UserId)?.VerificationStatus?.IsVerified ?? false;
            }
            else if (chat.Type is ChatTypeSupergroup super)
            {
                verified = _protoService.GetSupergroup(super.SupergroupId)?.VerificationStatus?.IsVerified ?? false;
            }

            if (verified && VerifiedIcon == null) FindName(nameof(VerifiedIcon));
            if (VerifiedIcon != null) VerifiedIcon.Visibility = verified ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateUserStatus(Chat chat, UserStatus status)
        {
            UpdateOnlineBadge(status is UserStatusOnline);
        }

        private void UpdateOnlineBadge(bool visible)
        {
            if (_onlineBadgeVisible == visible && OnlineBadge.Visibility == Visibility.Visible)
            {
                return;
            }

            _onlineBadgeVisible = visible;
            OnlineBadge.Visibility = Visibility.Visible;

            if (UseCompactResources)
            {
                _onlineBadge.StopAnimation("Scale");
                _onlineBadge.StopAnimation("Opacity");
                _onlineBadge.Scale = new Vector3(visible ? 1 : 0);
                _onlineBadge.Opacity = visible ? 1 : 0;
                return;
            }

            var scale = _onlineBadge.Compositor.CreateVector3KeyFrameAnimation();
            //scale.InsertKeyFrame(0, new System.Numerics.Vector3(visible ? 0 : 1));
            scale.InsertKeyFrame(1, new System.Numerics.Vector3(visible ? 1 : 0));

            var opacity = _onlineBadge.Compositor.CreateScalarKeyFrameAnimation();
            //opacity.InsertKeyFrame(0, visible ? 0 : 1);
            opacity.InsertKeyFrame(1, visible ? 1 : 0);

            _onlineBadge.StopAnimation("Scale");
            _onlineBadge.StopAnimation("Opacity");

            _onlineBadge.StartAnimation("Scale", scale);
            _onlineBadge.StartAnimation("Opacity", opacity);
        }

        private void UpdateForumMode(Chat chat, bool loadTopics = true)
        {
            var isForum = false;

            if (chat?.Type is ChatTypeSupergroup supergroupType)
            {
                var supergroup = _protoService?.GetSupergroup(supergroupType.SupergroupId);
                isForum = supergroup?.IsForum == true;
            }

            _isForum = isForum;
            ForumBody.Visibility = isForum && TypingLabel.Visibility != Visibility.Visible
                ? Visibility.Visible : Visibility.Collapsed;
            if (isForum)
            {
                BriefInfo.Visibility = Visibility.Collapsed;
                SetRichPreviewVisibility(Visibility.Collapsed);
            }
            MinithumbnailPanel.Visibility = isForum ? Visibility.Collapsed : MinithumbnailPanel.Visibility;

            if (isForum)
            {
                TitleLabel.FontWeight = Windows.UI.Text.FontWeights.SemiBold;
                EmojiFontFallback.ApplySelectedEmoji(ForumBriefLabel, (FromLabel.Text ?? string.Empty) + (BriefLabel.Text ?? string.Empty));
                if (loadTopics)
                {
                    UpdateForumTopicsAsync(chat);
                }
                else if (_forumPreviewLoadingChatId != 0 && _forumPreviewLoadingChatId != chat.Id)
                {
                    InvalidateForumPreviewRequest();
                }

                if (_forumDisplayedTopicsChatId != 0 && _forumDisplayedTopicsChatId != chat.Id)
                {
                    ClearForumTopics();
                }
            }
            else
            {
                InvalidateForumPreviewRequest();
                ClearForumTopics();
                EmojiFontFallback.ApplySelectedEmoji(ForumBriefLabel, string.Empty);
                TitleLabel.FontWeight = Windows.UI.Text.FontWeights.SemiBold;
            }
        }

        private async void UpdateForumTopicsAsync(Chat chat)
        {
            if (!_isForum || chat == null || _protoService == null)
            {
                return;
            }

            var chatId = chat.Id;
            if (_forumPreviewLoadingChatId == chatId && _forumPreviewLoadingGeneration == _forumPreviewGeneration)
            {
                return;
            }

            var generation = ++_forumPreviewGeneration;

            List<ForumTopicPreview> cached = null;
            lock (_forumPreviewSync)
            {
                if (_forumPreviewCache.TryGetValue(chatId, out ForumPreviewCacheEntry entry) &&
                    entry.Topics != null &&
                    (DateTime.UtcNow - entry.UpdatedAt).TotalSeconds < 30)
                {
                    cached = entry.Topics;
                }
            }

            if (cached != null)
            {
                ApplyForumTopics(chatId, generation, cached);
                return;
            }

            _forumPreviewLoadingChatId = chatId;
            _forumPreviewLoadingGeneration = generation;
            try
            {
                var response = await _protoService.SendAsync(
                    new GetForumTopics(chatId, string.Empty, 0, false, false, 0, 0, 0, 5)) as ForumTopics;

                if (response?.Topics == null)
                {
                    ApplyForumTopics(chatId, generation, new List<ForumTopicPreview>());
                    return;
                }

                var items = new List<ForumTopicPreview>();
                foreach (var topic in response.Topics)
                {
                    if (topic?.Info == null)
                    {
                        continue;
                    }

                    items.Add(new ForumTopicPreview
                    {
                        Name = topic.Info.Name ?? string.Empty,
                        Color = topic.Info.Icon?.Color ?? 0x6FB9F0,
                        IsClosed = topic.Info.IsClosed
                    });

                    if (items.Count >= 5)
                    {
                        break;
                    }
                }

                lock (_forumPreviewSync)
                {
                    _forumPreviewCache[chatId] = new ForumPreviewCacheEntry
                    {
                        UpdatedAt = DateTime.UtcNow,
                        Topics = items
                    };

                    if (_forumPreviewCache.Count > ForumPreviewCacheLimit)
                    {
                        long oldestChatId = 0;
                        var oldestUpdatedAt = DateTime.MaxValue;
                        foreach (var entry in _forumPreviewCache)
                        {
                            if (entry.Value.UpdatedAt < oldestUpdatedAt)
                            {
                                oldestChatId = entry.Key;
                                oldestUpdatedAt = entry.Value.UpdatedAt;
                            }
                        }

                        if (oldestChatId != 0)
                        {
                            _forumPreviewCache.Remove(oldestChatId);
                        }
                    }
                }

                ApplyForumTopics(chatId, generation, items);
            }
            catch
            {
                // Topic chips are decorative in the chat list. Never let a
                // failed forum preview request affect the cell or navigation.
            }
            finally
            {
                if (_forumPreviewLoadingGeneration == generation)
                {
                    _forumPreviewLoadingChatId = 0;
                    _forumPreviewLoadingGeneration = 0;
                }
            }
        }

        private void ApplyForumTopics(long chatId, int generation, IList<ForumTopicPreview> topics)
        {
            if (!_isForum || _chat == null || _chat.Id != chatId || generation != _forumPreviewGeneration)
            {
                return;
            }

            if (_forumDisplayedTopicsChatId == chatId && AreForumTopicsEqual(_forumDisplayedTopics, topics))
            {
                return;
            }

            ForumTopicsPanel.Children.Clear();
            _forumDisplayedTopicsChatId = chatId;
            _forumDisplayedTopics = topics?.ToList();

            if (topics == null)
            {
                return;
            }

            var chipBackground = Application.Current.Resources["SystemControlBackgroundChromeMediumLowBrush"] as Brush;
            var chipForeground = Application.Current.Resources["SystemControlForegroundBaseHighBrush"] as Brush;

            foreach (var topic in topics)
            {
                // Keep the preview within the width available beside the avatar.
                if (ForumTopicsPanel.Children.Count >= 2)
                {
                    break;
                }

                if (string.IsNullOrWhiteSpace(topic.Name))
                {
                    continue;
                }

                var dot = new Ellipse
                {
                    Width = 7,
                    Height = 7,
                    Fill = new SolidColorBrush(Color.FromArgb(
                        255,
                        (byte)((topic.Color >> 16) & 0xFF),
                        (byte)((topic.Color >> 8) & 0xFF),
                        (byte)(topic.Color & 0xFF))),
                    Margin = new Thickness(0, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };

                var label = new TextBlock
                {
                    Text = topic.Name,
                    FontSize = 12,
                    FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                    Foreground = chipForeground,
                    MaxWidth = 72,
                    TextWrapping = TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                    Opacity = topic.IsClosed ? 0.65 : 1
                };

                var content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center
                };
                content.Children.Add(dot);
                content.Children.Add(label);

                var border = new Border
                {
                    Height = 20,
                    Padding = new Thickness(6, 0, 6, 0),
                    Margin = new Thickness(0, 0, 4, 0),
                    CornerRadius = new CornerRadius(10),
                    Background = chipBackground,
                    Child = content
                };

                ForumTopicsPanel.Children.Add(border);
            }
        }

        private void ClearForumTopics()
        {
            if (ForumTopicsPanel.Children.Count > 0)
            {
                ForumTopicsPanel.Children.Clear();
            }

            _forumDisplayedTopicsChatId = 0;
            _forumDisplayedTopics = null;
        }

        private void InvalidateForumPreviewRequest()
        {
            _forumPreviewGeneration++;
            _forumPreviewLoadingChatId = 0;
            _forumPreviewLoadingGeneration = 0;
        }

        private static bool AreForumTopicsEqual(IList<ForumTopicPreview> left, IList<ForumTopicPreview> right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left == null || right == null || left.Count != right.Count)
            {
                return false;
            }

            for (int i = 0; i < left.Count; i++)
            {
                if (!string.Equals(left[i].Name, right[i].Name, StringComparison.Ordinal)
                    || left[i].Color != right[i].Color
                    || left[i].IsClosed != right[i].IsClosed)
                {
                    return false;
                }
            }

            return true;
        }

        private void Update(Chat chat, ChatList chatList, bool fast)
        {
            _chat = chat;
            _chatList = chatList;

            Tag = chat;

            var position = chat.GetPosition(chatList);

            //UpdateViewState(chat, ChatFilterMode.None, false, false);

            UpdateChatTitle(chat);
            UpdateChatPhoto(chat);
            UpdateChatType(chat);
            UpdateForumMode(chat, !fast);

            UpdateChatLastMessage(chat, position, !fast);
            //UpdateChatReadInbox(chat);
            UpdateChatUnreadMentionCount(chat, position);
            UpdateNotificationSettings(chat);
            UpdateChatActions(chat, _protoService.GetChatActions(chat.Id), !fast);

            var user = _protoService.GetUser(chat);
            if (user != null && user.Type is UserTypeRegular && user.Id != _protoService.Options.MyId && user.Id != 777000)
            {
                UpdateUserStatus(chat, user.Status);
            }
            else
            {
                _onlineBadgeVisible = null;
                OnlineBadge.Visibility = Visibility.Collapsed;
            }
        }

        #endregion

        public void UpdateViewState(Chat chat, bool selected, bool compact, bool threeLines, bool updatePreview = true)
        {
            VisualStateManager.GoToState(this, selected ? "Selected" : chat.Type is ChatTypeSecret ? "Secret" : "Normal", false);
            UpdateCompactLayout(compact);
            VisualStateManager.GoToState(this, threeLines ? "ThreeLines" : "Default", false);

            if (threeLines != _expanded && _protoService != null)
            {
                _expanded = threeLines;

                if (updatePreview)
                {
                    var position = chat.GetPosition(_chatList);

                    SetSelectedEmojiText(BriefInfo.Inlines, DraftLabel, UpdateDraftLabel(chat) ?? string.Empty);
                    SetSelectedEmojiText(BriefInfo.Inlines, FromLabel, UpdateFromLabel(chat, position) ?? string.Empty);
                    SetSelectedEmojiText(BriefInfo.Inlines, BriefLabel, UpdateBriefLabel(chat, position) ?? string.Empty);
                    UpdateCustomEmojiBrief(chat, chat.LastMessage, chat.DraftMessage != null);
                }
            }
        }

        public void UpdateViewState(ChatList chatList, bool selected, bool compact, bool threeLines)
        {
            VisualStateManager.GoToState(this, selected ? "Selected" : "Normal", false);
            UpdateCompactLayout(compact);
            VisualStateManager.GoToState(this, threeLines ? "ThreeLines" : "Default", false);

            if (threeLines != _expanded && _protoService != null)
            {
                _expanded = threeLines;

                UpdateChatList(_protoService, _delegate, chatList);
            }
        }

        private void UpdateCompactLayout(bool compact)
        {
            var host = compact ? RowLayout : PreviewPanel;
            if (PreviewStatusPanel.Parent != host)
            {
                ((Panel)PreviewStatusPanel.Parent).Children.Remove(PreviewStatusPanel);
                Grid.SetColumn(PreviewStatusPanel, compact ? 0 : 1);
                Grid.SetRow(PreviewStatusPanel, compact ? 1 : 0);
                host.Children.Add(PreviewStatusPanel);
            }

            VisualStateManager.GoToState(this, compact ? "Compact" : "Expanded", false);
        }

        private async void UpdateMinithumbnail(Message message)
        {
            if (_isForum || UseCompactResources)
            {
                MinithumbnailPanel.Visibility = Visibility.Collapsed;
                Minithumbnail.Source = null;
                return;
            }

            var thumbnail = message?.GetMinithumbnail(false);
            if (thumbnail != null && SettingsService.Current.Diagnostics.Minithumbnails)
            {
                double ratioX = (double)16 / thumbnail.Width;
                double ratioY = (double)16 / thumbnail.Height;
                double ratio = Math.Max(ratioX, ratioY);

                var width = (int)(thumbnail.Width * ratio);
                var height = (int)(thumbnail.Height * ratio);

                var bitmap = new BitmapImage { DecodePixelWidth = width, DecodePixelHeight = height, DecodePixelType = DecodePixelType.Logical };
                var bytes = thumbnail.Data.ToArray();

                using (var stream = new System.IO.MemoryStream(bytes, false))
                using (var random = System.IO.WindowsRuntimeStreamExtensions.AsRandomAccessStream(stream))
                {
                    Minithumbnail.Source = bitmap;
                    MinithumbnailPanel.Visibility = TypingLabel.Visibility == Visibility.Visible
                        ? Visibility.Collapsed : Visibility.Visible;
                    await bitmap.SetSourceAsync(random);
                }
            }
            else
            {
                MinithumbnailPanel.Visibility = Visibility.Collapsed;
                Minithumbnail.Source = null;
            }
        }

        private void UpdateCustomEmojiBrief(Chat chat, Message message, bool hasDraft)
        {
            if (UseCompactResources)
            {
                ClearCustomEmojiBrief();
                HidePreviewWhileTyping();
                return;
            }
            UpdateCustomEmojiBriefCore(chat, message, hasDraft);
            HidePreviewWhileTyping();
        }

        private void HidePreviewWhileTyping()
        {
            if (TypingLabel.Visibility != Visibility.Visible)
            {
                if (BriefRichInfo != null && BriefEmojiLayer != null) BriefEmojiLayer.Visibility = BriefRichInfo.Visibility;
                return;
            }
            BriefInfo.Visibility = Visibility.Collapsed;
            SetRichPreviewVisibility(Visibility.Collapsed);
            ForumBody.Visibility = Visibility.Collapsed;
            MinithumbnailPanel.Visibility = Visibility.Collapsed;
            Minithumbnail.Visibility = Visibility.Collapsed;
        }

        private void UpdateCustomEmojiBriefCore(Chat chat, Message message, bool hasDraft)
        {
            // Repeated position/read-state updates often bind the same preview.
            // Keep its existing inline holders and pending downloads in that case.
            if (_previewContentKey != null && ReferenceEquals(_previewContentKey, message?.Content) &&
                ReferenceEquals(_previewDraftKey, hasDraft ? chat?.DraftMessage : null) &&
                ReferenceEquals(_previewServiceKey, _protoService) && _previewForumKey == _isForum &&
                _previewFromKey == FromLabel.Text && _previewDraftLabelKey == DraftLabel.Text &&
                BriefRichInfo != null && _previewFontSizeKey == BriefRichInfo.FontSize)
            {
                BriefInfo.Visibility = Visibility.Collapsed;
                ForumBriefLabel.Visibility = _isForum ? Visibility.Collapsed : Visibility.Visible;
                SetRichPreviewVisibility(Visibility.Visible);
                return;
            }
            ClearCustomEmojiBrief();
            if (message == null && !hasDraft)
            {
                return;
            }

            FormattedText formatted = null;

            switch (message?.Content)
            {
                case MessagePoll poll:
                    formatted = poll.Poll.Question;
                    break;
                case MessageText text:
                    formatted = text.Text;
                    break;
                case MessageSticker sticker when sticker.Sticker?.FullType is StickerFullTypeCustomEmoji customSticker:
                    var stickerText = string.IsNullOrEmpty(sticker.Sticker.Emoji) ? "🙂" : sticker.Sticker.Emoji;
                    formatted = new FormattedText(stickerText, new[] { new TextEntity(0, stickerText.Length, new TextEntityTypeCustomEmoji(customSticker.CustomEmojiId)) });
                    break;
                case MessageAnimatedEmoji animated when animated.AnimatedEmoji?.Sticker?.FullType is StickerFullTypeCustomEmoji customAnimated:
                    var animatedText = string.IsNullOrEmpty(animated.Emoji) ? "🙂" : animated.Emoji;
                    formatted = new FormattedText(animatedText, new[] { new TextEntity(0, animatedText.Length, new TextEntityTypeCustomEmoji(customAnimated.CustomEmojiId)) });
                    break;
                case MessageRichMessage rich:
                    formatted = RichMessageText.PreviewForChatList(rich.Message, 150);
                    break;
                case MessageAnimation animation:
                    formatted = animation.Caption;
                    break;
                case MessageAudio audio:
                    formatted = audio.Caption;
                    break;
                case MessageDocument document:
                    formatted = document.Caption;
                    break;
                case MessagePhoto photo:
                    formatted = photo.Caption;
                    break;
                case MessageVideo video:
                    formatted = video.Caption;
                    break;
                case MessagePaidMedia paid:
                    formatted = paid.Caption;
                    break;
                case MessageVoiceNote voice:
                    formatted = voice.Caption;
                    break;
            }

            if (hasDraft)
            {
                formatted = chat.DraftMessage?.Content is DraftMessageContentText draft ? draft.Text
                    : chat.DraftMessage?.Content is DraftMessageContentRichMessage richDraft ? RichMessageText.PreviewForChatList(richDraft.Message, 150) : null;
            }

            List<TextEntity> custom = null;
            var entities = formatted?.Entities;
            if (entities != null)
            {
                foreach (var entity in entities)
                {
                    if (!(entity?.Type is TextEntityTypeCustomEmoji))
                    {
                        continue;
                    }

                    var hiddenBySpoiler = false;
                    foreach (var spoiler in entities)
                    {
                        if (spoiler?.Type is TextEntityTypeSpoiler &&
                            spoiler.Offset <= entity.Offset &&
                            (long)spoiler.Offset + spoiler.Length >= (long)entity.Offset + entity.Length)
                        {
                            hiddenBySpoiler = true;
                            break;
                        }
                    }

                    if (!hiddenBySpoiler)
                    {
                        if (custom == null)
                        {
                            custom = new List<TextEntity>();
                        }

                        custom.Add(entity);
                    }
                }
            }

            custom?.Sort(_textEntityOffsetComparer);

            if (formatted == null || custom == null || custom.Count == 0)
            {
                if (message?.IsOutgoing == true) MediaTrace.Write("preview.source", "type=" + message.Content?.GetType().Name + ",custom=0");
                if (BriefRichSpan != null) BriefRichSpan.Inlines.Clear();
                SetRichPreviewVisibility(Visibility.Collapsed);
                BriefInfo.Visibility = _isForum ? Visibility.Collapsed : Visibility.Visible;
                ForumBriefLabel.Visibility = Visibility.Visible;
                return;
            }

            EnsureRichPreview();
            var source = formatted.ReplaceSpoilers(false).Replace('\r', ' ').Replace('\n', ' ');
            MediaTrace.Write("preview.source", "type=" + message?.Content?.GetType().Name + ",out=" + message?.IsOutgoing + ",custom=" + custom.Count + ",ids=" + string.Join(",", custom.Select(entity => ((TextEntityTypeCustomEmoji)entity.Type).CustomEmojiId)));
            // Bound work for dense ARM32 lists, but never fall back to ordinary
            // emoji for long or emoji-only messages. Render the visible excerpt.
            var previewLength = Math.Min(source.Length, 120);
            foreach (var entity in custom)
            {
                if (entity.Offset >= 0 && entity.Offset < previewLength &&
                    entity.Length > previewLength - entity.Offset)
                {
                    previewLength = entity.Offset;
                    break;
                }
            }

            if (previewLength > 0 && previewLength < source.Length && char.IsHighSurrogate(source[previewLength - 1]))
            {
                previewLength--;
            }
            var truncated = previewLength < source.Length;
            source = source.Substring(0, previewLength);

            if (BriefRichSpan != null) BriefRichSpan.Inlines.Clear();

            var prefix = FromLabel.Text;
            if (!hasDraft && message?.GetMinithumbnail(false) != null && SettingsService.Current.Diagnostics.Minithumbnails)
            {
                // A thumbnail already identifies the media. Keep the sender,
                // but do not spend the caption's width on "Video, " / "Photo, ".
                var mediaLabel = message.Content is MessageVideo ? Strings.Resources.AttachVideo
                    : message.Content is MessagePhoto ? Strings.Resources.AttachPhoto
                    : message.Content is MessageAnimation ? Strings.Resources.AttachGif : null;
                if (!string.IsNullOrEmpty(mediaLabel) && prefix?.EndsWith(mediaLabel + ", ") == true)
                    prefix = prefix.Substring(0, prefix.Length - mediaLabel.Length - 2);
            }
            if (!hasDraft && !string.IsNullOrEmpty(prefix))
                AppendSelectedEmojiText(BriefRichSpan.Inlines, prefix, Application.Current.Resources["ChatFromLabelBrush"] as Brush);

            if (!string.IsNullOrEmpty(DraftLabel.Text))
                AppendSelectedEmojiText(BriefRichSpan.Inlines, DraftLabel.Text, Application.Current.Resources["ChatDraftLabelBrush"] as Brush);

            var targets = new Dictionary<long, List<ContentControl>>();
            var emojiRuns = new Dictionary<Run, ContentControl>();
            var emojiOffsets = new Dictionary<ContentControl, double>();
            var cursor = 0;

            foreach (var entity in custom)
            {
                if (entity.Offset < cursor || entity.Offset < 0 || entity.Length < 0 ||
                    entity.Offset > source.Length || entity.Offset + entity.Length > source.Length)
                {
                    continue;
                }

                if (entity.Offset > cursor)
                {
                    EmojiFontFallback.AppendSelectedEmojiInlines(BriefRichSpan.Inlines, source.Substring(cursor, entity.Offset - cursor));
                }

                var customEmoji = entity.Type as TextEntityTypeCustomEmoji;
                // Static poster: old RichTextBlock needs no live Canvas surface.
                var fallback = source.Substring(entity.Offset, entity.Length);
                var previewEmojiSize = Math.Ceiling(BriefRichInfo.FontSize * 1.15);
                var holder = CustomEmojiInlineHelper.CreatePlaceholder(fallback, previewEmojiSize);
                if (!targets.TryGetValue(customEmoji.CustomEmojiId, out var holders))
                {
                    holders = new List<ContentControl>();
                    targets[customEmoji.CustomEmojiId] = holders;
                }
                holders.Add(holder);
                emojiOffsets[holder] = double.NaN;
                var emojiRun = CustomEmojiInlineHelper.AddPreviewPlaceholder(BriefRichInfo, BriefEmojiLayer, holder, previewEmojiSize,
                    () => emojiOffsets[holder], () => _previewNaturalWidth > BriefRichInfo.ActualWidth + 0.5);
                BriefRichSpan.Inlines.Add(emojiRun);
                emojiRuns[emojiRun] = holder;
                if (_previewEmojiHolders == null)
                {
                    _previewEmojiHolders = new List<ContentControl>();
                }
                _previewEmojiHolders.Add(holder);

                cursor = entity.Offset + entity.Length;
            }

            if (cursor < source.Length)
            {
                EmojiFontFallback.AppendSelectedEmojiInlines(BriefRichSpan.Inlines, source.Substring(cursor));
            }

            if (truncated)
            {
                EmojiFontFallback.AppendSelectedEmojiInlines(BriefRichSpan.Inlines, "…");
            }

            // Measure the complete line once, preserving per-run font sizes.
            // Only a genuinely trimmed preview reserves space for ellipsis.
            var prefixRuns = new List<Run>();
            foreach (var run in BriefRichSpan.Inlines.OfType<Run>())
            {
                if (emojiRuns.TryGetValue(run, out var holder))
                    emojiOffsets[holder] = MeasurePreviewWidth(BriefRichInfo, prefixRuns);
                prefixRuns.Add(run);
            }
            _previewNaturalWidth = MeasurePreviewWidth(BriefRichInfo, prefixRuns);

            Grid.SetColumn(BriefRichInfo, _isForum ? 0 : 1);
            Grid.SetColumnSpan(BriefRichInfo, _isForum ? 2 : 1);
            BriefRichInfo.Margin = _isForum ? new Thickness(2, 23, 4, 4) : new Thickness(2, 0, 4, 0);
            ForumBriefLabel.Visibility = _isForum ? Visibility.Collapsed : Visibility.Visible;
            BriefInfo.Visibility = Visibility.Collapsed;
            SetRichPreviewVisibility(Visibility.Visible);
            CustomEmojiInlineHelper.LoadAsync(_protoService, targets, Math.Ceiling(BriefRichInfo.FontSize * 1.15), false);
            _previewContentKey = message?.Content;
            _previewDraftKey = hasDraft ? chat?.DraftMessage : null;
            _previewServiceKey = _protoService;
            _previewForumKey = _isForum;
            _previewFromKey = FromLabel.Text;
            _previewDraftLabelKey = DraftLabel.Text;
            _previewFontSizeKey = BriefRichInfo.FontSize;
        }

        private void EnsureRichPreview()
        {
            if (BriefRichInfo != null) return;
            FindName(nameof(BriefRichInfo));
            FindName(nameof(BriefEmojiLayer));
            _briefRichClip = new RectangleGeometry();
            BriefRichInfo.Clip = _briefRichClip;
            BriefRichInfo.SizeChanged += (s, e) =>
            {
                _briefRichClip.Rect = new Windows.Foundation.Rect(0, 0, Math.Max(0, e.NewSize.Width), Math.Max(0, e.NewSize.Height));
            };
        }

        private void SetRichPreviewVisibility(Visibility visibility)
        {
            if (BriefRichInfo != null) BriefRichInfo.Visibility = visibility;
            if (BriefEmojiLayer != null) BriefEmojiLayer.Visibility = visibility;
        }

        private void ClearCustomEmojiBrief()
        {
            _previewContentKey = _previewDraftKey = _previewServiceKey = null;
            _previewFromKey = _previewDraftLabelKey = null;
            if (_previewEmojiHolders != null)
            {
                foreach (var old in _previewEmojiHolders) old.Opacity = 0;
                _previewEmojiHolders.Clear();
            }
            if (BriefEmojiLayer != null) BriefEmojiLayer.Children.Clear();
            _previewNaturalWidth = 0;
            if (BriefRichSpan != null) BriefRichSpan.Inlines.Clear();
            SetRichPreviewVisibility(Visibility.Collapsed);
            BriefInfo.Visibility = _isForum ? Visibility.Collapsed : Visibility.Visible;
            ForumBriefLabel.Visibility = Visibility.Visible;
            HidePreviewWhileTyping();
        }

        private static bool IsPreviewEmojiVisible(double leadingWidth, double emojiWidth, double availableWidth)
        {
            return leadingWidth >= 0 && emojiWidth > 0 && availableWidth > 0
                && !double.IsNaN(leadingWidth) && !double.IsInfinity(leadingWidth)
                && leadingWidth + emojiWidth + 16 <= availableWidth;
        }

        private static double MeasurePreviewWidth(RichTextBlock reference, IEnumerable<Run> runs)
        {
            var measure = new RichTextBlock { FontSize = reference.FontSize, FontFamily = reference.FontFamily, TextWrapping = TextWrapping.NoWrap };
            var paragraph = new Paragraph();
            foreach (var run in runs)
                paragraph.Inlines.Add(new Run { Text = run.Text, FontSize = run.FontSize, CharacterSpacing = run.CharacterSpacing, FontFamily = run.FontFamily, FontWeight = run.FontWeight, FontStyle = run.FontStyle });
            // A visible terminal glyph prevents trailing spaces/emoji slots
            // from being excluded from the measured prefix width.
            paragraph.Inlines.Add(new Run { Text = "." });
            measure.Blocks.Add(paragraph);
            measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            var sentinel = new TextBlock { Text = ".", FontSize = reference.FontSize, FontFamily = reference.FontFamily };
            sentinel.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            return Math.Max(0, measure.DesiredSize.Width - sentinel.DesiredSize.Width);
        }

        private string UpdateBriefLabel(Chat chat, ChatPosition position)
        {
            if (position?.Source is ChatSourcePublicServiceAnnouncement psa && !string.IsNullOrEmpty(psa.Text))
            {
                return psa.Text.Replace('\n', ' ');
            }

            var topMessage = chat.LastMessage;
            if (topMessage != null)
            {
                return UpdateBriefLabel(chat, topMessage, true, true);
            }
            else if (chat.Type is ChatTypeSecret secretType)
            {
                var secret = _protoService.GetSecretChat(secretType.SecretChatId);
                if (secret != null)
                {
                    if (secret.State is SecretChatStateReady)
                    {
                        return secret.IsOutbound ? string.Format(Strings.Resources.EncryptedChatStartedOutgoing, _protoService.GetTitle(chat)) : Strings.Resources.EncryptedChatStartedIncoming;
                    }
                    else if (secret.State is SecretChatStatePending)
                    {
                        return string.Format(Strings.Resources.AwaitingEncryption, _protoService.GetTitle(chat));
                    }
                    else if (secret.State is SecretChatStateClosed)
                    {
                        return Strings.Resources.EncryptionRejected;
                    }
                }
            }

            return string.Empty;
        }

        private string UpdateBriefLabel(Chat chat, Message value, bool showContent, bool draft)
        {
            //if (ViewModel.DraftMessage is DraftMessage draft && !string.IsNullOrWhiteSpace((draft.Content as DraftMessageContentText)?.Text.ToString()))
            //{
            //    return draft.Message;
            //}

            if (chat.DraftMessage != null && draft)
            {
                switch (chat.DraftMessage.Content)
                {
                    case DraftMessageContentText text:
                        return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(text.Text).Replace('\n', ' ');
                    case DraftMessageContentRichMessage rich:
                        return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(RichMessageText.PreviewForChatList(rich.Message, 150)).Replace('\r', ' ').Replace('\n', ' ');
                }
            }

            //if (value is TLMessageEmpty messageEmpty)
            //{
            //    return string.Empty;
            //}

            //if (value is TLMessageService messageService)
            //{
            //    return string.Empty;
            //}

            if (!showContent)
            {
                return Strings.Resources.Message;
            }

            switch (value.Content)
            {
                case MessageRichMessage richMessage:
                    {
                        var preview = GetRichMessagePreview(richMessage);
                        if (!string.IsNullOrWhiteSpace(preview))
                        {
                            return preview;
                        }

                        break;
                    }

                case MessageAnimation animation:
                    return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(animation.Caption).Replace('\n', ' ');
                case MessageAudio audio:
                    return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(audio.Caption).Replace('\n', ' ');
                case MessageDocument document:
                    return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(document.Caption).Replace('\n', ' ');
                case MessagePhoto photo:
                    return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(photo.Caption).Replace('\n', ' ');
                case MessageVideo video:
                    return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(video.Caption).Replace('\n', ' ');
                case MessageVoiceNote voiceNote:
                    return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(voiceNote.Caption).Replace('\n', ' ');

                case MessageText text:
                    return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(text.Text).Replace('\n', ' ');

                case MessageDice dice:
                    return dice.Emoji;

                // These content types are already fully described by UpdateFromLabel.
                // Returning Automation.GetSummary here duplicates the same preview
                // (for example "emoji Stickeremoji Sticker" or poll/call text twice).
                case MessageSticker _:
                case MessageAnimatedEmoji _:
                case MessageVideoNote _:
                    return string.Empty;
                case MessageChecklist _:
                case MessageChecklistTasksAdded _:
                case MessageChecklistTasksDone _:
                case MessageGift _:
                case MessageUpgradedGift _:
                case MessagePaidMedia _:
                    return ModernMessageHelper.Summary(value.Content) ?? string.Empty;
                case MessagePoll poll:
                    return CustomEmojiInlineHelper.HideCustomEmojiFallbacks(poll.Poll.Question).Replace('\n', ' ');
                case MessageCall _:
                case MessageContact _:
                case MessageLocation _:
                case MessageVenue _:
                case MessageInvoice _:
                case MessageExpiredPhoto _:
                case MessageExpiredVideo _:
                case MessageUnsupported _:
                    return string.Empty;
            }

            // Do not leave the whole second line blank for content types that
            // old Amugram Mobile doesn't know yet.
            try
            {
                var summary = Automation.GetSummary(_protoService, value);
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    return summary.Replace('\r', ' ').Replace('\n', ' ');
                }
            }
            catch
            {
            }

            return Strings.Resources.Message;
        }

        private string GetRichMessagePreview(MessageRichMessage richMessage)
        {
            return RichMessageText.PreviewForChatList(richMessage?.Message, 150).Text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private string UpdateDraftLabel(Chat chat)
        {
            if (chat.DraftMessage != null)
            {
                switch (chat.DraftMessage.Content)
                {
                    case DraftMessageContentText text:
                        return string.Format(_expanded ? "{0}\r\n" : "{0}: ", Strings.Resources.Draft);
                }
            }

            return string.Empty;
        }

        private string UpdateFromLabel(Chat chat, ChatPosition position)
        {
            if (position?.Source is ChatSourcePublicServiceAnnouncement psa && !string.IsNullOrEmpty(psa.Text))
            {
                return string.Empty;
            }
            else if (chat.DraftMessage != null)
            {
                switch (chat.DraftMessage.Content)
                {
                    case DraftMessageContentText text:
                        return string.Empty;
                }
            }

            var message = chat.LastMessage;
            if (message == null)
            {
                return string.Empty;
            }

            return UpdateFromLabel(chat, message);
        }

        private string UpdateFromLabel(Chat chat, Message message)
        {
            if (message.IsService())
            {
                // Service text is already returned by UpdateBriefLabel/Automation.
                // Returning it here as the sender label duplicates the same sentence.
                return string.Empty;
            }

            var format = _expanded ? "{0}\r\n" : "{0}: ";
            var result = string.Empty;

            if (ShowFrom(_protoService, chat, message, out User from))
            {
                if (message.IsSaved(_protoService.Options.MyId))
                {
                    var title = _protoService.GetTitle(message.ForwardInfo);
                    result = string.IsNullOrEmpty(title) ? string.Empty : string.Format(format, title);
                }
                else if (message.IsOutgoing)
                {
                    if (!(chat.Type is ChatTypePrivate priv && priv.UserId == from.Id) && !message.IsChannelPost)
                    {
                        result = string.Format(format, Strings.Resources.FromYou);
                    }
                }
                else
                {
                    if (!string.IsNullOrEmpty(from.FirstName))
                    {
                        result = string.Format(format, from.FirstName.Trim());
                    }
                    else if (!string.IsNullOrEmpty(from.LastName))
                    {
                        result = string.Format(format, from.LastName.Trim());
                    }
                    else if (!string.IsNullOrEmpty(from.GetActiveUsername()))
                    {
                        result = string.Format(format, from.GetActiveUsername().Trim());
                    }
                    else if (from.Type is UserTypeDeleted)
                    {
                        result = string.Format(format, Strings.Resources.HiddenName);
                    }
                    else
                    {
                        result = string.Format(format, from.Id);
                    }
                }
            }

            if (message.Content is MessageGame gameMedia)
            {
                return result + "\uD83C\uDFAE " + gameMedia.Game.Title;
            }
            if (message.Content is MessageExpiredVideo)
            {
                return result + Strings.Resources.AttachVideoExpired;
            }
            else if (message.Content is MessageExpiredPhoto)
            {
                return result + Strings.Resources.AttachPhotoExpired;
            }
            else if (message.Content is MessageVideoNote)
            {
                return result + Strings.Resources.AttachRound;
            }
            else if (message.Content is MessageAnimatedEmoji animatedEmoji)
            {
                return result + animatedEmoji.Emoji;
            }
            else if (message.Content is MessageSticker sticker)
            {
                if (string.IsNullOrEmpty(sticker.Sticker.Emoji))
                {
                    return result + Strings.Resources.AttachSticker;
                }

                return result + $"{sticker.Sticker.Emoji} {Strings.Resources.AttachSticker}";
            }

            string GetCaption(string caption)
            {
                return string.IsNullOrEmpty(caption) ? string.Empty : ", ";
            }

            if (message.Content is MessageVoiceNote voiceNote)
            {
                return result + Strings.Resources.AttachAudio + GetCaption(voiceNote.Caption.Text);
            }
            else if (message.Content is MessageVideo video)
            {
                return result + (video.IsSecret ? Strings.Resources.AttachDestructingVideo : Strings.Resources.AttachVideo) + GetCaption(video.Caption.Text);
            }
            else if (message.Content is MessageAnimation animation)
            {
                return result + Strings.Resources.AttachGif + GetCaption(animation.Caption.Text);
            }
            else if (message.Content is MessageAudio audio)
            {
                var performer = string.IsNullOrEmpty(audio.Audio.Performer) ? null : audio.Audio.Performer;
                var title = string.IsNullOrEmpty(audio.Audio.Title) ? null : audio.Audio.Title;

                if (performer == null || title == null)
                {
                    return result + Strings.Resources.AttachMusic + GetCaption(audio.Caption.Text);
                }
                else
                {
                    return $"{result}\uD83C\uDFB5 {performer} - {title}" + GetCaption(audio.Caption.Text);
                }
            }
            else if (message.Content is MessageDocument document)
            {
                if (string.IsNullOrEmpty(document.Document.FileName))
                {
                    return result + Strings.Resources.AttachDocument + GetCaption(document.Caption.Text);
                }

                return result + document.Document.FileName + GetCaption(document.Caption.Text);
            }
            else if (message.Content is MessageInvoice invoice)
            {
                return result + invoice.ProductInfo?.Title;
            }
            else if (message.Content is MessageContact)
            {
                return result + Strings.Resources.AttachContact;
            }
            else if (message.Content is MessageLocation location)
            {
                return result + (location.GetLivePeriodCompat() > 0 ? Strings.Resources.AttachLiveLocation : Strings.Resources.AttachLocation);
            }
            else if (message.Content is MessageVenue vanue)
            {
                return result + Strings.Resources.AttachLocation;
            }
            else if (message.Content is MessagePhoto photo)
            {
                return result + (photo.IsSecret ? Strings.Resources.AttachDestructingPhoto : Strings.Resources.AttachPhoto) + GetCaption(photo.Caption.Text);
            }
            else if (message.Content is MessagePoll poll)
            {
                return result + "\uD83D\uDCCA ";
            }
            else if (message.Content is MessageCall call)
            {
                var outgoing = message.IsOutgoing;
                var missed = call.DiscardReason is CallDiscardReasonMissed || call.DiscardReason is CallDiscardReasonDeclined;

                return result + (missed ? (outgoing ? Strings.Resources.CallMessageOutgoingMissed : Strings.Resources.CallMessageIncomingMissed) : (outgoing ? Strings.Resources.CallMessageOutgoing : Strings.Resources.CallMessageIncoming));
            }
            else if (message.Content is MessageUnsupported)
            {
                return result + Strings.Resources.UnsupportedAttachment;
            }

            return result;
        }

        private bool ShowFrom(ICacheService cacheService, Chat chat, Message message, out User senderUser)
        {
            if (message.IsService())
            {
                senderUser = null;
                return false;
            }

            if (message.IsOutgoing)
            {
                return cacheService.TryGetUser(message.SenderId, out senderUser);
            }

            if (chat.Type is ChatTypeBasicGroup)
            {
                return cacheService.TryGetUser(message.SenderId, out senderUser);
            }

            if (chat.Type is ChatTypeSupergroup supergroup)
            {
                senderUser = null;
                return !supergroup.IsChannel && cacheService.TryGetUser(message.SenderId, out senderUser);
            }

            senderUser = null;
            return false;
        }

        private string UpdateStateIcon(long maxId, Chat chat, DraftMessage draft, Message message, MessageSendingState state)
        {
            if (draft != null || message == null)
            {
                UpdateTicks(null);

                _ticksState = MessageTicksState.None;
                return string.Empty;
            }

            if (message.IsOutgoing /*&& IsOut(ViewModel)*/)
            {
                if (chat.Type is ChatTypePrivate privata && privata.UserId == _protoService.Options.MyId)
                {
                    if (message.SendingState is MessageSendingStateFailed)
                    {
                        // TODO:
                        return "\uE599"; // Failed
                    }
                    else if (message.SendingState is MessageSendingStatePending)
                    {
                        return "\uE600"; // Pending
                    }

                    UpdateTicks(null);

                    _ticksState = MessageTicksState.None;
                    return string.Empty;
                }

                if (message.SendingState is MessageSendingStateFailed)
                {
                    UpdateTicks(null);

                    _ticksState = MessageTicksState.Failed;

                    // TODO:
                    return "\uE599"; // Failed
                }
                else if (message.SendingState is MessageSendingStatePending)
                {
                    UpdateTicks(null);

                    _ticksState = MessageTicksState.Pending;
                    return "\uE600"; // Pending
                }
                else if (message.Id <= maxId)
                {
                    UpdateTicks(true, _ticksState == MessageTicksState.Sent);

                    _ticksState = MessageTicksState.Read;
                    return _container != null ? "\uE603" : "\uE601"; // Read
                }

                UpdateTicks(false, _ticksState == MessageTicksState.Pending);

                _ticksState = MessageTicksState.Sent;
                return _container != null ? "\uE603" : "\uE602"; // Unread
            }

            UpdateTicks(null);

            _ticksState = MessageTicksState.None;
            return string.Empty;
        }

        private string UpdateTimeLabel(Chat chat, ChatPosition position)
        {
            if (position?.Source is ChatSourceMtprotoProxy)
            {
                return Strings.Resources.UseProxySponsor;
            }
            else if (position?.Source is ChatSourcePublicServiceAnnouncement psa)
            {
                var type = LocaleService.Current.GetString("PsaType_" + psa.Type);
                if (type.Length > 0)
                {
                    return type;
                }

                return Strings.Resources.PsaTypeDefault;
            }

            var lastMessage = chat.LastMessage;
            if (lastMessage != null)
            {
                return UpdateTimeLabel(lastMessage);
            }

            return string.Empty;
        }

        private string UpdateTimeLabel(Message message)
        {
            return BindConvert.Current.DateExtended(message.Date);
        }

        private string UpdateType(Chat chat)
        {
            if (chat.Type is ChatTypeSupergroup supergroup)
            {
                return supergroup.IsChannel ? Icons.Channel : Icons.Group;
            }
            else if (chat.Type is ChatTypeBasicGroup)
            {
                return Icons.Group;
            }
            else if (chat.Type is ChatTypeSecret)
            {
                return Icons.Secret;
            }
            else if (chat.Type is ChatTypePrivate privata && _protoService != null)
            {
                if (_protoService.IsRepliesChat(chat))
                {
                    return null;
                }

                var user = _protoService.GetUser(privata.UserId);
                if (user != null && user.Type is UserTypeBot)
                {
                    return Icons.Bot;
                }
            }

            return null;
        }

        private void ToolTip_Opened(object sender, RoutedEventArgs e)
        {
            var tooltip = sender as ToolTip;
            if (tooltip != null)
            {
                if (string.IsNullOrEmpty(_briefInfoText) || ApiInfo.CanCheckTextTrimming && !BriefInfo.IsTextTrimmed)
                {
                    tooltip.IsOpen = false;
                }
                else
                {
                    tooltip.Content = _briefInfoText;
                }
            }
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (_protoService.CanPostMessages(chat) && e.DataView.AvailableFormats.Count > 0)
            {
                if (DropVisual == null)
                    FindName(nameof(DropVisual));

                DropVisual.Visibility = Visibility.Visible;
                e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
            }
            else
            {
                if (DropVisual != null)
                    DropVisual.Visibility = Visibility.Collapsed;

                e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
            }

            base.OnDragEnter(e);
        }

        protected override void OnDragLeave(DragEventArgs e)
        {
            if (DropVisual != null)
                DropVisual.Visibility = Visibility.Collapsed;

            base.OnDragLeave(e);
        }

        protected override void OnDrop(DragEventArgs e)
        {
            if (DropVisual != null)
                DropVisual.Visibility = Visibility.Collapsed;

            if (e.DataView.AvailableFormats.Count == 0)
            {
                return;
            }

            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var service = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId($"Main{_protoService.SessionId}") as NavigationService;
            if (service != null)
            {
                App.DataPackages[chat.Id] = e.DataView;
                service.NavigateToChat(chat);
            }

            base.OnDrop(e);
        }

        public void Mockup(ChatType type, int color, string title, string from, string message, bool sent, int unread, bool muted, bool pinned, DateTime date, bool online = false)
        {
            SetTitleText(title);
            ResetChatPhotoFingerprint();
            Photo.Source = type is ChatTypeSupergroup ? PlaceholderHelper.GetNameForChat(title, 48, color) : PlaceholderHelper.GetNameForUser(title, 48, color);
            //UpdateChatType(chat);
            TypeIcon.Text = type is ChatTypeSupergroup ? Icons.Group : string.Empty;
            TypeIcon.Visibility = Visibility.Collapsed;

            MutedIcon.Visibility = muted ? Visibility.Visible : Visibility.Collapsed;
            VisualStateManager.GoToState(this, muted ? "Muted" : "Unmuted", false);

            if (VerifiedIcon != null) VerifiedIcon.Visibility = Visibility.Collapsed;

            PinnedIcon.Visibility = pinned ? Visibility.Visible : Visibility.Collapsed;
            UnreadBadge.Visibility = unread > 0 ? Visibility.Visible : Visibility.Collapsed;
            UnreadLabel.Text = unread.ToString();
            UnreadMentionsBadge.Visibility = Visibility.Collapsed;

            SetSelectedEmojiText(BriefInfo.Inlines, DraftLabel, string.Empty);
            SetSelectedEmojiText(BriefInfo.Inlines, FromLabel, from);
            SetSelectedEmojiText(BriefInfo.Inlines, BriefLabel, message);
            TimeLabel.Text = BindConvert.Current.ShortTime.Format(date);
            StateIcon.Glyph = sent ? "\uE601" : string.Empty;

            if (_container != null)
            {
                _container.IsVisible = false;
            }

            _onlineBadge.Opacity = online ? 1 : 0;
            _onlineBadge.Scale = new Vector3(online ? 1 : 0);
        }


        #region Accent

        public Color Accent
        {
            get { return (Color)GetValue(AccentProperty); }
            set { SetValue(AccentProperty, value); }
        }

        public static readonly DependencyProperty AccentProperty =
            DependencyProperty.Register("Accent", typeof(Color), typeof(ChatCell), new PropertyMetadata(default(Color), OnAccentChanged));

        private static void OnAccentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var sender = d as ChatCell;
            var solid = (Color)e.NewValue;

            if (solid == null || sender._ellipse == null)
            {
                return;
            }

            var brush = Window.Current.Compositor.CreateColorBrush(solid);

            sender._ellipse.FillBrush = brush;
        }

        #endregion

        #region Accent

        public SolidColorBrush SelectionStroke
        {
            get { return (SolidColorBrush)GetValue(SelectionStrokeProperty); }
            set { SetValue(SelectionStrokeProperty, value); }
        }

        public static readonly DependencyProperty SelectionStrokeProperty =
            DependencyProperty.Register("SelectionStroke", typeof(SolidColorBrush), typeof(ChatCell), new PropertyMetadata(default(Color), OnSelectionStrokeChanged));

        private static void OnSelectionStrokeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var sender = d as ChatCell;
            var solid = e.NewValue as SolidColorBrush;

            if (solid == null || sender._stroke == null)
            {
                return;
            }

            var brush = Window.Current.Compositor.CreateColorBrush(solid.Color);

            sender._stroke.FillBrush = brush;
        }

        #endregion

        #region Selection Animation

        private Visual _selectionOutline;
        private Visual _selectionPhoto;

        private CompositionPathGeometry _polygon;
        private CompositionSpriteShape _ellipse;
        private CompositionSpriteShape _stroke;
        private ShapeVisual _visual;

        private void InitializeSelection()
        {
            CompositionPath GetCheckMark()
            {
                CanvasGeometry result;
                using (var builder = new CanvasPathBuilder(null))
                {
                    //builder.BeginFigure(new Vector2(3.821f, 7.819f));
                    //builder.AddLine(new Vector2(6.503f, 10.501f));
                    //builder.AddLine(new Vector2(12.153f, 4.832f));
                    builder.BeginFigure(new Vector2(5.821f, 9.819f));
                    builder.AddLine(new Vector2(7.503f, 12.501f));
                    builder.AddLine(new Vector2(14.153f, 6.832f));
                    builder.EndFigure(CanvasFigureLoop.Open);
                    result = CanvasGeometry.CreatePath(builder);
                }
                return new CompositionPath(result);
            }

            var compositor = Window.Current.Compositor;
            //12.711,5.352 11.648,4.289 6.5,9.438 4.352,7.289 3.289,8.352 6.5,11.563

            if (ApiInfo.CanUseDirectComposition)
            {
                var polygon = compositor.CreatePathGeometry();
                polygon.Path = GetCheckMark();

                var shape1 = compositor.CreateSpriteShape();
                shape1.Geometry = polygon;
                shape1.StrokeThickness = 1.5f;
                shape1.StrokeBrush = compositor.CreateColorBrush(Windows.UI.Colors.White);

                var ellipse = compositor.CreateEllipseGeometry();
                ellipse.Radius = new Vector2(8);
                ellipse.Center = new Vector2(10);

                var shape2 = compositor.CreateSpriteShape();
                shape2.Geometry = ellipse;
                shape2.FillBrush = compositor.CreateColorBrush(Windows.UI.Colors.Black);

                var outer = compositor.CreateEllipseGeometry();
                outer.Radius = new Vector2(10);
                outer.Center = new Vector2(10);

                var shape3 = compositor.CreateSpriteShape();
                shape3.Geometry = outer;
                shape3.FillBrush = compositor.CreateColorBrush(Windows.UI.Colors.White);

                var visual = compositor.CreateShapeVisual();
                visual.Shapes.Add(shape3);
                visual.Shapes.Add(shape2);
                visual.Shapes.Add(shape1);
                visual.Size = new Vector2(20, 20);
                visual.Offset = new Vector3((float)(PhotoPanel.Width - 19), (float)(PhotoPanel.Height - 19), 0);
                visual.CenterPoint = new Vector3(8);
                visual.Scale = new Vector3(0);

                ElementCompositionPreview.SetElementChildVisual(PhotoPanel, visual);

                _polygon = polygon;
                _ellipse = shape2;
                _stroke = shape3;
                _visual = visual;
            }

            _selectionPhoto = ElementCompositionPreview.GetElementVisual(Photo);
            _selectionOutline = ElementCompositionPreview.GetElementVisual(SelectionOutline);
            _selectionPhoto.CenterPoint = new Vector3((float)(Photo.Width / 2), (float)(Photo.Height / 2), 0);
            _selectionOutline.CenterPoint = new Vector3((float)(Photo.Width / 2), (float)(Photo.Height / 2), 0);
            _selectionOutline.Opacity = 0;
        }

        protected override void OnToggle()
        {
            if (_selectionMode == ListViewSelectionMode.Multiple)
            {
                OnSelectionChanged(IsChecked != true, true);
                base.OnToggle();

                if (IsChecked == true)
                {
                    _delegate?.AddSelectedItem(_chat);
                }
                else
                {
                    _delegate?.RemoveSelectedItem(_chat);
                }
            }
        }

        private void OnSelectionChanged(bool selected, bool animate)
        {
            if (animate && selected != (IsChecked == true))
            {
                var compositor = Window.Current.Compositor;

                var anim3 = compositor.CreateScalarKeyFrameAnimation();
                anim3.InsertKeyFrame(selected ? 0 : 1, 0);
                anim3.InsertKeyFrame(selected ? 1 : 0, 1);

                if (_visual != null)
                {
                    var anim1 = compositor.CreateScalarKeyFrameAnimation();
                    anim1.InsertKeyFrame(selected ? 0 : 1, 0);
                    anim1.InsertKeyFrame(selected ? 1 : 0, 1);
                    anim1.DelayTime = TimeSpan.FromMilliseconds(anim1.Duration.TotalMilliseconds / 2);
                    anim1.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;

                    var anim2 = compositor.CreateVector3KeyFrameAnimation();
                    anim2.InsertKeyFrame(selected ? 0 : 1, new Vector3(0));
                    anim2.InsertKeyFrame(selected ? 1 : 0, new Vector3(1));

                    _polygon.StartAnimation("TrimEnd", anim1);
                    _visual.StartAnimation("Scale", anim2);
                    _visual.StartAnimation("Opacity", anim3);
                }


                var anim4 = compositor.CreateVector3KeyFrameAnimation();
                anim4.InsertKeyFrame(selected ? 0 : 1, new Vector3(1));
                anim4.InsertKeyFrame(selected ? 1 : 0, new Vector3(40f / 48f));

                var anim5 = compositor.CreateVector3KeyFrameAnimation();
                anim5.InsertKeyFrame(selected ? 1 : 0, new Vector3(1));
                anim5.InsertKeyFrame(selected ? 0 : 1, new Vector3(40f / 48f));

                _selectionPhoto.StartAnimation("Scale", anim4);
                _selectionOutline.StartAnimation("Scale", anim5);
                _selectionOutline.StartAnimation("Opacity", anim3);
            }
            else
            {
                if (_visual != null)
                {
                    _polygon.TrimEnd = selected ? 1 : 0;
                    _visual.Scale = new Vector3(selected ? 1 : 0);
                    _visual.Opacity = selected ? 1 : 0;
                }

                _selectionPhoto.Scale = new Vector3(selected ? 40f / 48f : 1);
                _selectionOutline.Scale = new Vector3(selected ? 1 : 40f / 48f);
                _selectionOutline.Opacity = selected ? 1 : 0;
            }
        }

        private ListViewSelectionMode _selectionMode;

        public void SetSelectionMode(ListViewSelectionMode mode, bool animate)
        {
            if (mode == ListViewSelectionMode.Multiple && _delegate?.IsItemSelected(_chat) == true)
            {
                OnSelectionChanged(true, animate);
                IsChecked = true;
            }
            else if (mode == ListViewSelectionMode.Single && _delegate?.SelectedItem == _chat.Id)
            {
                OnSelectionChanged(false, _selectionMode == ListViewSelectionMode.Multiple && IsChecked == true);
                IsChecked = null;
            }
            else
            {
                OnSelectionChanged(false, animate);
                IsChecked = false;
            }

            _selectionMode = mode;
        }

        #endregion

        #region Tick Animation

        private CompositionGeometry _line11;
        private CompositionGeometry _line12;
        private ShapeVisual _visual1;

        private CompositionGeometry _line21;
        private CompositionGeometry _line22;
        private ShapeVisual _visual2;

        private CompositionSpriteShape[] _shapes;

        private SpriteVisual _container;

        #region Stroke

        public Brush Stroke
        {
            get { return (Brush)GetValue(StrokeProperty); }
            set { SetValue(StrokeProperty, value); }
        }

        public static readonly DependencyProperty StrokeProperty =
            DependencyProperty.Register("Stroke", typeof(Brush), typeof(ChatCell), new PropertyMetadata(null, OnStrokeChanged));

        private static void OnStrokeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var sender = d as ChatCell;
            var solid = e.NewValue as SolidColorBrush;

            if (solid == null || sender._container == null)
            {
                return;
            }

            var brush = Window.Current.Compositor.CreateColorBrush(solid.Color);

            foreach (var shape in sender._shapes)
            {
                shape.StrokeBrush = brush;
            }
        }

        #endregion

        private void InitializeTicks()
        {
            if (!ApiInfo.CanUseDirectComposition)
            {
                return;
            }

            var width = 18f;
            var height = 10f;
            var stroke = 2f;
            var distance = stroke * 2;

            var sqrt = (float)Math.Sqrt(2);

            var side = (stroke / sqrt) / 2f;
            var diagonal = height * sqrt;
            var length = (diagonal / 2f) / sqrt;

            var join = stroke / 2 * sqrt;

            var line11 = Window.Current.Compositor.CreateLineGeometry();
            var line12 = Window.Current.Compositor.CreateLineGeometry();

            line11.Start = new Vector2(width - height + side + join - length - distance, height - side - length);
            line11.End = new Vector2(width - height + side + join - distance, height - side);

            line12.Start = new Vector2(width - height + side - distance, height - side);
            line12.End = new Vector2(width - side - distance, side);

            var shape11 = Window.Current.Compositor.CreateSpriteShape(line11);
            shape11.StrokeThickness = 2;
            shape11.StrokeBrush = Window.Current.Compositor.CreateColorBrush(Windows.UI.Colors.Black);
            shape11.IsStrokeNonScaling = true;

            var shape12 = Window.Current.Compositor.CreateSpriteShape(line12);
            shape12.StrokeThickness = 2;
            shape12.StrokeBrush = Window.Current.Compositor.CreateColorBrush(Windows.UI.Colors.Black);
            shape12.IsStrokeNonScaling = true;

            var visual1 = Window.Current.Compositor.CreateShapeVisual();
            visual1.Shapes.Add(shape12);
            visual1.Shapes.Add(shape11);
            visual1.Size = new Vector2(width, height);
            visual1.CenterPoint = new Vector3(width, height / 2f, 0);


            var line21 = Window.Current.Compositor.CreateLineGeometry();
            var line22 = Window.Current.Compositor.CreateLineGeometry();

            line21.Start = new Vector2(width - height + side + join - length, height - side - length);
            line21.End = new Vector2(width - height + side + join, height - side);

            line22.Start = new Vector2(width - height + side, height - side);
            line22.End = new Vector2(width - side, side);

            var shape21 = Window.Current.Compositor.CreateSpriteShape(line21);
            shape21.StrokeThickness = 2;
            shape21.StrokeBrush = Window.Current.Compositor.CreateColorBrush(Windows.UI.Colors.Black);

            var shape22 = Window.Current.Compositor.CreateSpriteShape(line22);
            shape22.StrokeThickness = 2;
            shape22.StrokeBrush = Window.Current.Compositor.CreateColorBrush(Windows.UI.Colors.Black);

            var visual2 = Window.Current.Compositor.CreateShapeVisual();
            visual2.Shapes.Add(shape22);
            visual2.Shapes.Add(shape21);
            visual2.Size = new Vector2(width, height);


            var container = Window.Current.Compositor.CreateSpriteVisual();
            container.Children.InsertAtTop(visual2);
            container.Children.InsertAtTop(visual1);
            container.Size = new Vector2(width, height);

            ElementCompositionPreview.SetElementChildVisual(StateIcon, container);

            _line11 = line11;
            _line12 = line12;
            _line21 = line21;
            _line22 = line22;
            _shapes = new[] { shape11, shape12, shape21, shape22 };
            _visual1 = visual1;
            _visual2 = visual2;
            _container = container;
        }

        private void UpdateTicks(bool? read, bool animate = false)
        {
            if (_container == null)
            {
                return;
            }

            if (read == null)
            {
                _container.IsVisible = false;
            }
            else if (animate)
            {
                AnimateTicks(read == true);
            }
            else
            {
                _line11.TrimEnd = read == true ? 1 : 0;
                _line12.TrimEnd = read == true ? 1 : 0;

                _line21.TrimStart = read == true ? 1 : 0;

                _container.IsVisible = true;
            }
        }

        private void AnimateTicks(bool read)
        {
            _container.IsVisible = true;

            var height = 10f;
            var stroke = 2f;

            var sqrt = (float)Math.Sqrt(2);

            var diagonal = height * sqrt;
            var length = (diagonal / 2f) / sqrt;

            var duration = 250;
            var percent = stroke / length;

            var linear = Window.Current.Compositor.CreateLinearEasingFunction();

            var anim11 = Window.Current.Compositor.CreateScalarKeyFrameAnimation();
            anim11.InsertKeyFrame(0, 0);
            anim11.InsertKeyFrame(1, 1, linear);
            anim11.Duration = TimeSpan.FromMilliseconds(duration - (percent * duration));

            var anim12 = Window.Current.Compositor.CreateScalarKeyFrameAnimation();
            anim12.InsertKeyFrame(0, 0);
            anim12.InsertKeyFrame(1, 1);
            anim12.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
            anim12.DelayTime = anim11.Duration;
            anim12.Duration = TimeSpan.FromMilliseconds(400);

            var anim22 = Window.Current.Compositor.CreateVector3KeyFrameAnimation();
            anim22.InsertKeyFrame(0, new Vector3(1));
            anim22.InsertKeyFrame(0.2f, new Vector3(1.1f));
            anim22.InsertKeyFrame(1, new Vector3(1));
            anim22.Duration = anim11.Duration + anim12.Duration;

            if (read)
            {
                _line11.StartAnimation("TrimEnd", anim11);
                _line12.StartAnimation("TrimEnd", anim12);
                _visual1.StartAnimation("Scale", anim22);

                var anim21 = Window.Current.Compositor.CreateScalarKeyFrameAnimation();
                anim21.InsertKeyFrame(0, 0);
                anim21.InsertKeyFrame(1, 1, linear);
                anim11.Duration = TimeSpan.FromMilliseconds(duration);

                _line21.StartAnimation("TrimStart", anim21);
            }
            else
            {
                _line11.TrimEnd = 0;
                _line12.TrimEnd = 0;

                _line21.TrimStart = 0;

                _line21.StartAnimation("TrimEnd", anim11);
                _line22.StartAnimation("TrimEnd", anim12);
                _visual2.StartAnimation("Scale", anim22);
            }
        }

        #endregion

        private void OnClick(object sender, RoutedEventArgs e)
        {
            if (DateTime.UtcNow <= _ignoreClickUntil)
            {
                _ignoreClickUntil = DateTime.MinValue;
                return;
            }

            if (_selectionMode != ListViewSelectionMode.Multiple)
            {
                _delegate?.SetSelectedItem(_chat);
            }
            else if (_delegate.SelectedCount < 1)
            {
                _delegate?.SetSelectionMode(false);
            }
        }

        public void SuppressClickForGesture()
        {
            _ignoreClickUntil = DateTime.UtcNow.AddMilliseconds(700);
        }

        //protected override void OnPointerPressed(PointerRoutedEventArgs e)
        //{
        //    if (_selectionMode == ListViewSelectionMode.Multiple)
        //    {
        //        base.OnPointerPressed(e);
        //    }
        //}
    }

    public class ChatCellAutomationPeer : ToggleButtonAutomationPeer
    {
        private ChatCell _owner;

        public ChatCellAutomationPeer(ChatCell owner)
            : base(owner)
        {
            _owner = owner;
        }

        protected override string GetNameCore()
        {
            return _owner.GetAutomationName();
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.ListItem;
        }
    }
}
