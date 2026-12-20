using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Windows.Foundation.Metadata;

namespace Amugram.ViewModels
{
    public class MessageViewModel
    {
        private readonly IProtoService _protoService;
        private readonly IPlaybackService _playbackService;
        private readonly IMessageDelegate _delegate;

        private Message _message;
        private MessageContent _content;
        private ReplyMarkup _replyMarkup;
        private bool _canBeSaved;
        private bool _hasTimestampedMedia;

        private sealed class EphemeralOverlay
        {
            public EphemeralMessageContent Ephemeral;
            public MessageContent Content;
            public MessageContent GeneratedContent;
            public ReplyMarkup ReplyMarkup;
            public bool CanBeSaved;
            public bool HasTimestampedMedia;
        }

        private EphemeralOverlay _ephemeral;

        public MessageViewModel(IProtoService protoService, IPlaybackService playbackService, IMessageDelegate delegato, Message message)
        {
            _protoService = protoService;
            _playbackService = playbackService;
            _delegate = delegato;

            _message = message;
            SetEphemeralContent(message.EphemeralContent);
        }

        public IProtoService ProtoService => _protoService;
        public IPlaybackService PlaybackService => _playbackService;
        public IMessageDelegate Delegate => _delegate;

        public bool IsInitial { get; set; } = true;

        public bool IsFirst { get; set; } = true;
        public bool IsLast { get; set; } = true;

        public ReplyMarkup ReplyMarkup
        {
            get => _ephemeral == null ? _message.ReplyMarkup : _replyMarkup;
            set
            {
                _replyMarkup = value;
                if (_ephemeral == null)
                {
                    _message.ReplyMarkup = value;
                }
            }
        }
        public MessageContent Content
        {
            get => _ephemeral == null ? _message.Content : _content;
            set
            {
                _content = value;
                if (_ephemeral == null)
                {
                    _message.Content = value;
                }
            }
        }
        public EphemeralMessageContent EphemeralContent
        {
            get => _ephemeral?.Ephemeral;
            set => SetEphemeralContent(value);
        }
        public bool HasTimestampedMedia => _ephemeral == null ? _message.HasTimestampedMedia : _hasTimestampedMedia;
        public long MediaAlbumId => _message.MediaAlbumId;
        public MessageInteractionInfo InteractionInfo { get => _message.InteractionInfo; set => _message.InteractionInfo = value; }
        public string AuthorSignature => _message.AuthorSignature;
        public long ViaBotUserId => _message.ViaBotUserId;
        public double TtlExpiresIn { get => _message.GetTtlExpiresInCompat(); set => _message.SelfDestructIn = value; }
        public int Ttl => _message.GetTtlCompat();
        public long ReplyToMessageId => _message.GetReplyToMessageIdCompat();
        public long ReplyInChatId => _message.GetReplyInChatIdCompat();
        public TextQuote ReplyToQuote => (_message.ReplyTo as MessageReplyToMessage)?.Quote;
        public MessageForwardInfo ForwardInfo => _message.ForwardInfo;
        public MessageImportInfo ImportInfo => _message.ImportInfo;
        public int EditDate { get => _message.EditDate; set => _message.EditDate = value; }
        public int Date => _message.Date;
        public bool ContainsUnreadMention { get => _message.ContainsUnreadMention; set => _message.ContainsUnreadMention = value; }
        public bool IsChannelPost => _message.IsChannelPost;
        public bool CanBeDeletedForAllUsers => _message.CanBeDeletedForAllUsersCompat();
        public bool CanBeDeletedOnlyForSelf => _message.CanBeDeletedOnlyForSelfCompat();
        public bool CanBeForwarded => _message.CanBeForwardedCompat();
        public bool CanBeEdited => _message.CanBeEditedCompat();
        public bool CanBeSaved => _ephemeral == null ? _message.CanBeSaved : _canBeSaved;
        public bool CanGetMessageThread => _message.CanGetMessageThreadCompat();
        public bool CanGetStatistics => _message.CanGetStatisticsCompat();
        public bool IsOutgoing { get => _message.IsOutgoing; set => _message.IsOutgoing = value; }
        public bool IsPinned { get => _message.IsPinned; set => _message.IsPinned = value; }
        public MessageSchedulingState SchedulingState => _message.SchedulingState;
        public MessageSendingState SendingState => _message.SendingState;
        public long ChatId => _message.ChatId;
        public long MessageThreadId => _message.GetMessageThreadIdCompat();
        public MessageSender SenderId => _message.SenderId;
        public long Id => _message.Id;

        public Photo GetPhoto()
        {
            switch (Content)
            {
                case MessageGame game:
                    return game.Game.Photo;
                case MessageInvoice invoice:
                    return invoice.ProductInfo?.Photo;
                case MessagePhoto photo:
                    return photo.Photo;
                case MessageText text:
                    return text.LinkPreview?.GetPhoto();
                case MessageChatChangePhoto chatChangePhoto:
                    return chatChangePhoto.Photo.ToPhoto();
                default:
                    return null;
            }
        }

        public File GetAnimation()
        {
            switch (Content)
            {
                case MessageAnimation animation:
                    return animation.Animation.AnimationValue;
                case MessageGame game:
                    return game.Game.Animation?.AnimationValue;
                case MessageText text:
                    return text.LinkPreview?.GetAnimation()?.AnimationValue;
                case MessageVideoNote videoNote:
                    return videoNote.VideoNote.Video;
                default:
                    return null;
            }
        }

        public bool IsService()
        {
            if (EphemeralContent == null)
            {
                return _message.IsService();
            }

            switch (Content)
            {
                case MessageBasicGroupChatCreate _:
                case MessageChatAddMembers _:
                case MessageChatChangePhoto _:
                case MessageChatChangeTitle _:
                case MessageChatSetTheme _:
                case MessageChatDeleteMember _:
                case MessageChatDeletePhoto _:
                case MessageChatJoinByLink _:
                case MessageChatJoinByRequest _:
                case MessageChatSetMessageAutoDeleteTime _:
                case MessageChatUpgradeFrom _:
                case MessageChatUpgradeTo _:
                case MessageContactRegistered _:
                case MessageCustomServiceAction _:
                case MessageGameScore _:
                case MessageInviteVideoChatParticipants _:
                case MessageProximityAlertTriggered _:
                case MessagePassportDataSent _:
                case MessagePaymentSuccessful _:
                case MessagePinMessage _:
                case MessageScreenshotTaken _:
                case MessageSupergroupChatCreate _:
                case MessageVideoChatEnded _:
                case MessageVideoChatScheduled _:
                case MessageVideoChatStarted _:
                case MessageExpiredPhoto _:
                case MessageExpiredVideo _:
                case MessageChatEvent _:
                case MessageHeaderDate _:
                case MessageHeaderUnread _:
                    return true;
                default:
                    return false;
            }
        }
        public bool IsSaved()
        {
            // Saved Messages is a property of the CURRENT chat, not of
            // ForwardInfo. With current TDLib, ForwardInfo.Source can be set
            // for ordinary forwards in any chat, so using it here turns every
            // forwarded message into a fake Saved Messages item.
            return _protoService.IsSavedMessages(GetChat());
        }
        public bool IsSecret() => _message.IsSecret();

        public MessageViewModel ReplyToMessage { get; set; }
        public ReplyToMessageState ReplyToMessageState { get; set; } = ReplyToMessageState.None;

        /// <summary>
        /// This is used for additional content that's generated by the app
        /// </summary>
        public MessageContent GeneratedContent { get; set; }
        private FormattedText _translatedText;
        public string TranslationSourceText { get; set; }
        public string TranslationLanguage { get; set; }
        public string TranslationFailedLanguage { get; set; }
        public string TranslationFailedSource { get; set; }
        public System.DateTimeOffset TranslationRetryAfter { get; set; }
        public FormattedText TranslatedText
        {
            get => Content?.GetCaption()?.Text == TranslationSourceText ? _translatedText : null;
            set => _translatedText = value;
        }
        public bool GeneratedContentUnread { get; set; }

        public BaseObject GetSender()
        {
            if (_message.SenderId is MessageSenderUser user)
            {
                return ProtoService.GetUser(user.UserId);
            }
            else if (_message.SenderId is MessageSenderChat chat)
            {
                return ProtoService.GetChat(chat.ChatId);
            }

            return null;
        }

        public User GetViaBotUser()
        {
            if (_message.ViaBotUserId != 0)
            {
                return ProtoService.GetUser(_message.ViaBotUserId);
            }

            if (ProtoService.TryGetUser(_message.SenderId, out User user) && user.Type is UserTypeBot)
            {
                return user;
            }

            return null;
        }

        public Chat GetChat()
        {
            return ProtoService.GetChat(_message.ChatId);
        }

        public Message Get()
        {
            return _message;
        }

        private void SetEphemeralContent(EphemeralMessageContent value)
        {
            if (value == null)
            {
                if (_ephemeral == null)
                {
                    return;
                }

                _content = _ephemeral.Content;
                GeneratedContent = _ephemeral.GeneratedContent;
                _replyMarkup = _ephemeral.ReplyMarkup;
                _canBeSaved = _ephemeral.CanBeSaved;
                _hasTimestampedMedia = _ephemeral.HasTimestampedMedia;
                _message.EphemeralContent = null;
                _ephemeral = null;
                return;
            }

            if (_ephemeral == null)
            {
                _ephemeral = new EphemeralOverlay
                {
                    Content = _message.Content,
                    GeneratedContent = GeneratedContent,
                    ReplyMarkup = _message.ReplyMarkup,
                    CanBeSaved = _message.CanBeSaved,
                    HasTimestampedMedia = _message.HasTimestampedMedia
                };
            }

            _ephemeral.Ephemeral = value;
            _message.EphemeralContent = value;
            _content = value.Content;
            GeneratedContent = null;
            _replyMarkup = value.ReplyMarkup;
            _canBeSaved = value.CanBeSaved;
            _hasTimestampedMedia = value.HasTimestampedMedia;
        }

        public void Replace(Message message)
        {
            if (message == null)
            {
                return;
            }

            // Replace is used when refreshing a message that may already carry an
            // ephemeral overlay. Preserve the generated content snapshot of the
            // underlying message; the current GeneratedContent may describe the
            // overlay instead and must not become the rollback value.
            var generatedContent = _ephemeral != null ? _ephemeral.GeneratedContent : GeneratedContent;
            _message = message;
            _ephemeral = null;
            GeneratedContent = generatedContent;
            SetEphemeralContent(message.EphemeralContent);
        }

        public bool UpdateFile(File file)
        {
            var message = _message.UpdateFile(file);
            var ephemeral = _ephemeral != null && UpdateContentFile(Content, file);
            var generated = UpdateGeneratedFile(file);

            var reply = ReplyToMessage;
            if (reply != null)
            {
                return reply.UpdateFile(file) || message || ephemeral;
            }

            return message || ephemeral || generated;
        }

        private static bool UpdateContentFile(MessageContent content, File file)
        {
            switch (content)
            {
                case MessageRichMessage rich:
                    var updated = false;
                    foreach (var item in RichMessageMedia.Contents(rich.Message?.Blocks))
                    {
                        updated = new Message { Content = item }.UpdateFile(file) || updated;
                    }
                    return updated;
                case MessageAlbum album:
                    return album.UpdateFile(file);
                case MessageAnimation animation:
                    return animation.UpdateFile(file);
                case MessageAudio audio:
                    return audio.UpdateFile(file);
                case MessageDice dice:
                    return dice.UpdateFile(file);
                case MessageDocument document:
                    return document.UpdateFile(file);
                case MessageGame game:
                    return game.UpdateFile(file);
                case MessageInvoice invoice:
                    return invoice.UpdateFile(file);
                case MessagePhoto photo:
                    return photo.UpdateFile(file);
                case MessageSticker sticker:
                    return sticker.UpdateFile(file);
                case MessageText text:
                    return text.UpdateFile(file);
                case MessageVideo video:
                    return video.UpdateFile(file);
                case MessageVideoNote videoNote:
                    return videoNote.UpdateFile(file);
                case MessageVoiceNote voiceNote:
                    return voiceNote.UpdateFile(file);
                case MessageChatChangePhoto chatChangePhoto:
                    return chatChangePhoto.UpdateFile(file);
                default:
                    return false;
            }
        }

        private bool UpdateGeneratedFile(File file)
        {
            switch (GeneratedContent)
            {
                case MessageAlbum album:
                    return album.UpdateFile(file);
                case MessageAnimation animation:
                    return animation.UpdateFile(file);
                case MessageAudio audio:
                    return audio.UpdateFile(file);
                case MessageDocument document:
                    return document.UpdateFile(file);
                case MessageGame game:
                    return game.UpdateFile(file);
                case MessageInvoice invoice:
                    return invoice.UpdateFile(file);
                case MessagePhoto photo:
                    return photo.UpdateFile(file);
                case MessageSticker sticker:
                    return sticker.UpdateFile(file);
                case MessageText text:
                    return text.UpdateFile(file);
                case MessageVideo video:
                    return video.UpdateFile(file);
                case MessageVideoNote videoNote:
                    return videoNote.UpdateFile(file);
                case MessageVoiceNote voiceNote:
                    return voiceNote.UpdateFile(file);
                case MessageChatChangePhoto chatChangePhoto:
                    return chatChangePhoto.UpdateFile(file);
                default:
                    return false;
            }
        }

        public bool IsShareable()
        {
            var message = this;
            if (message.SchedulingState != null)
            {
                return false;
            }
            //if (currentPosition != null && !currentPosition.last)
            //{
            //    return false;
            //}
            //else if (messageObject.eventId != 0)
            //{
            //    return false;
            //}
            //else if (messageObject.messageOwner.fwd_from != null && !messageObject.isOutOwner() && messageObject.messageOwner.fwd_from.saved_from_peer != null && messageObject.getDialogId() == UserConfig.getInstance(currentAccount).getClientUserId())
            //{
            //    drwaShareGoIcon = true;
            //    return true;
            //}
            //else 
            if (message.Content is MessageSticker)
            {
                return false;
            }
            //else if (messageObject.messageOwner.fwd_from != null && messageObject.messageOwner.fwd_from.channel_id != 0 && !messageObject.isOutOwner())
            //{
            //    return true;
            //}
            else if (message.SenderId is MessageSenderUser)
            {
                if (message.Content is MessageText)
                {
                    return false;
                }

                if (ProtoService.TryGetUser(message.SenderId, out User user) && user.Type is UserTypeBot)
                {
                    return true;
                }
                if (!message.IsOutgoing)
                {
                    if (message.Content is MessageGame || message.Content is MessageInvoice)
                    {
                        return true;
                    }

                    var chat = message.ProtoService.GetChat(message.ChatId);
                    if (chat != null && chat.Type is ChatTypeSupergroup super && !super.IsChannel)
                    {
                        var supergroup = message.ProtoService.GetSupergroup(super.SupergroupId);
                        return supergroup != null && supergroup.GetActiveUsername().Length > 0 && !(message.Content is MessageContact) && !(message.Content is MessageLocation);
                    }
                }
            }
            //else if (messageObject.messageOwner.from_id < 0 || messageObject.messageOwner.post)
            //{
            //    if (messageObject.messageOwner.to_id.channel_id != 0 && (messageObject.messageOwner.via_bot_id == 0 && messageObject.messageOwner.reply_to_msg_id == 0 || messageObject.type != 13))
            //    {
            //        return true;
            //    }
            //}
            else if (message.IsChannelPost)
            {
                if (message.ViaBotUserId == 0 && message.ReplyToMessageId == 0 || !(message.Content is MessageSticker))
                {
                    return true;
                }
            }

            return false;
        }

        public override bool Equals(object obj)
        {
            if (obj is Message y)
            {
                return Id == y.Id && ChatId == y.ChatId;
            }

            return base.Equals(obj);
        }

        public int AnimationHash()
        {
            return base.GetHashCode();
        }

        public override int GetHashCode()
        {
            return Id.GetHashCode() ^ ChatId.GetHashCode();
        }

        public void UpdateWith(MessageViewModel message)
        {
            UpdateWith(message.Get());
        }

        public void UpdateWith(Message message)
        {
            _message.AuthorSignature = message.AuthorSignature;
            _message.CanBeSaved = message.CanBeSaved;
            _message.ChatId = message.ChatId;
            _message.ContainsUnreadMention = message.ContainsUnreadMention;
            //_message.Content = message.Content;
            //_message.Date = message.Date;
            _message.EditDate = message.EditDate;
            _message.ForwardInfo = message.ForwardInfo;
            _message.Id = message.Id;
            _message.IsChannelPost = message.IsChannelPost;
            _message.IsOutgoing = message.IsOutgoing;
            _message.IsPinned = message.IsPinned;
            _message.TopicId = message.TopicId;
            _message.MediaAlbumId = message.MediaAlbumId;
            _message.ReplyMarkup = message.ReplyMarkup;
            _message.ReplyTo = message.ReplyTo;
            _message.SenderId = message.SenderId;
            _message.SendingState = message.SendingState;
            _message.SelfDestructType = message.SelfDestructType;
            _message.SelfDestructIn = message.SelfDestructIn;
            _message.ViaBotUserId = message.ViaBotUserId;
            _message.InteractionInfo = message.InteractionInfo;

            if (_message.Content is MessageAlbum album)
            {
                FormattedText caption = null;

                if (album.IsMedia)
                {
                    foreach (var child in album.Messages)
                    {
                        var childCaption = child.Content?.GetCaption();
                        if (childCaption != null && !string.IsNullOrEmpty(childCaption.Text))
                        {
                            if (caption == null || string.IsNullOrEmpty(caption.Text))
                            {
                                caption = childCaption;
                            }
                            else
                            {
                                caption = null;
                                break;
                            }
                        }
                    }
                }
                else if (album.Messages.Count > 0)
                {
                    caption = album.Messages[album.Messages.Count - 1].Content.GetCaption();
                }

                album.Caption = caption ?? new FormattedText();
            }
        }
    }

    public enum ReplyToMessageState
    {
        None,
        Loading,
        Deleted,
        Hidden
    }
}
