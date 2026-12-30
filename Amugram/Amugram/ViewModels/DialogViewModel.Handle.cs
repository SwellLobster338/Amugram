using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Controls.Messages;
using Amugram.Services;
using Amugram.Services.Updates;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Amugram.Common;

namespace Amugram.ViewModels
{
    public partial class DialogViewModel :
        IHandle<UpdateWindowActivated>,
        IHandle<UpdateChatPermissions>,
        IHandle<UpdateChatReplyMarkup>,
        IHandle<UpdateChatUnreadMentionCount>,
        IHandle<UpdateChatReadOutbox>,
        IHandle<UpdateChatReadInbox>,
        //IHandle<UpdateChatDraftMessage>,
        IHandle<UpdateChatDefaultDisableNotification>,
        //IHandle<UpdateChatDefaultMessageSenderId>, //TODO: Cool stuff for the future. ;)
        IHandle<UpdateChatActionBar>,
        IHandle<UpdateChatHasScheduledMessages>,
        IHandle<UpdateChatVideoChat>,
        IHandle<UpdateGroupCall>,
        IHandle<UpdateGroupCallParticipant>,

        IHandle<UpdateChatAction>,

        IHandle<UpdateChatLastMessage>,
        IHandle<UpdateNewMessage>,
        IHandle<UpdateDeleteMessages>,

        IHandle<UpdateMessageContent>,
        IHandle<UpdateMessageContentOpened>,
        IHandle<UpdateMessageEphemeralContent>,
        IHandle<UpdateMessageMentionRead>,
        IHandle<UpdateMessageEdited>,
        IHandle<UpdateMessageInteractionInfo>,
        IHandle<UpdateMessageIsPinned>,
        IHandle<UpdateMessageSendFailed>,
        IHandle<UpdateMessageSendSucceeded>,

        IHandle<UpdateUser>,
        IHandle<UpdateUserFullInfo>,
        IHandle<UpdateSecretChat>,
        IHandle<UpdateBasicGroup>,
        IHandle<UpdateBasicGroupFullInfo>,
        IHandle<UpdateSupergroup>,
        IHandle<UpdateSupergroupFullInfo>,
        IHandle<UpdateUserStatus>,
        IHandle<UpdateChatTitle>,
        IHandle<UpdateChatPhoto>,
        IHandle<UpdateChatNotificationSettings>,
        IHandle<UpdateChatOnlineMemberCount>,

        IHandle<UpdateFile>
    {

        public void Handle(UpdateChatAction update)
        {
            long messageThreadId = 0;
            if (update.TopicId is MessageTopicThread thread)
            {
                messageThreadId = thread.MessageThreadId;
            }
            else if (update.TopicId is MessageTopicForum forum)
            {
                messageThreadId = forum.GetForumTopicIdCompat();
            }

            if (update.ChatId == _chat?.Id && messageThreadId == _threadId && (_type == DialogType.History || _type == DialogType.Thread))
            {
                BeginOnUIThread(() => Delegate?.UpdateChatActions(_chat, CacheService.GetChatActions(update.ChatId)));
            }
        }

        #region Generic

        public void Handle(UpdateChatVideoChat update)
        {
            var chat = _chat;
            if (chat == null || chat.Id != update.ChatId)
            {
                return;
            }

            chat.VideoChat = update.VideoChat;

            BeginOnUIThread(() =>
            {
                Delegate?.UpdateChatVideoChat(chat, update.VideoChat);
            });

            if (update.VideoChat != null && update.VideoChat.GroupCallId != 0)
            {
                RefreshGroupCall(chat, update.VideoChat.GroupCallId);
            }
        }

        public void Handle(UpdateGroupCall update)
        {
            var chat = _chat;
            if (chat?.VideoChat == null ||
                chat.VideoChat.GroupCallId == 0 ||
                chat.VideoChat.GroupCallId != update.GroupCall.Id)
            {
                return;
            }

            BeginOnUIThread(() =>
            {
                Delegate?.UpdateGroupCall(chat, update.GroupCall);
            });
        }

        public void Handle(UpdateGroupCallParticipant update)
        {
            var chat = _chat;
            if (chat?.VideoChat == null ||
                chat.VideoChat.GroupCallId == 0 ||
                chat.VideoChat.GroupCallId != update.GroupCallId)
            {
                return;
            }

            BeginOnUIThread(() =>
            {
                Delegate?.UpdateGroupCallParticipant(
                    chat,
                    update.GroupCallId,
                    update.Participant);
            });
        }

        private async void RefreshGroupCall(Chat chat, int groupCallId)
        {
            var response = await ProtoService.SendAsync(new GetGroupCall(groupCallId));
            if (response is GroupCall groupCall &&
                _chat?.Id == chat.Id &&
                _chat.VideoChat != null &&
                _chat.VideoChat.GroupCallId == groupCallId)
            {
                BeginOnUIThread(() =>
                {
                    Delegate?.UpdateGroupCall(chat, groupCall);
                });
            }
        }

        public void Handle(UpdateUser update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata && privata.UserId == update.User.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateUser(chat, update.User, false));
            }
            else if (chat.Type is ChatTypeSecret secret && secret.UserId == update.User.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateUser(chat, update.User, true));
            }
        }

        public void Handle(UpdateUserFullInfo update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata && privata.UserId == update.UserId)
            {
                BeginOnUIThread(() => Delegate?.UpdateUserFullInfo(chat, ProtoService.GetUser(update.UserId), update.UserFullInfo, false, _accessToken != null));
            }
            else if (chat.Type is ChatTypeSecret secret && secret.UserId == update.UserId)
            {
                BeginOnUIThread(() => Delegate?.UpdateUserFullInfo(chat, ProtoService.GetUser(update.UserId), update.UserFullInfo, true, false));
            }
        }

        public void Handle(UpdateSecretChat update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSecret secret && secret.SecretChatId == update.SecretChat.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateSecretChat(chat, update.SecretChat));
            }
        }



        public void Handle(UpdateBasicGroup update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeBasicGroup basic && basic.BasicGroupId == update.BasicGroup.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateBasicGroup(chat, update.BasicGroup));
            }
        }

        public void Handle(UpdateBasicGroupFullInfo update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeBasicGroup basic && basic.BasicGroupId == update.BasicGroupId)
            {
                BeginOnUIThread(() => Delegate?.UpdateBasicGroupFullInfo(chat, ProtoService.GetBasicGroup(update.BasicGroupId), update.BasicGroupFullInfo));
            }
        }



        public void Handle(UpdateSupergroup update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super && super.SupergroupId == update.Supergroup.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateSupergroup(chat, update.Supergroup));
            }
        }

        public void Handle(UpdateSupergroupFullInfo update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super && super.SupergroupId == update.SupergroupId)
            {
                BeginOnUIThread(() => Delegate?.UpdateSupergroupFullInfo(chat, ProtoService.GetSupergroup(update.SupergroupId), update.SupergroupFullInfo));
                //BeginOnUIThread(() => Stickers?.UpdateSupergroupFullInfo(chat, ProtoService.GetSupergroup(update.SupergroupId), update.SupergroupFullInfo));
            }
        }



        public void Handle(UpdateChatTitle update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatTitle(_chat));
            }
        }

        public void Handle(UpdateChatPhoto update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatPhoto(_chat));
            }
        }

        public void Handle(UpdateUserStatus update)
        {
            if (_chat?.Type is ChatTypePrivate privata && privata.UserId == update.UserId || _chat?.Type is ChatTypeSecret secret && secret.UserId == update.UserId)
            {
                BeginOnUIThread(() => Delegate?.UpdateUserStatus(_chat, ProtoService.GetUser(update.UserId)));
            }
        }

        public void Handle(UpdateChatNotificationSettings update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatNotificationSettings(_chat));
            }
        }

        public void Handle(UpdateChatOnlineMemberCount update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatOnlineMemberCount(_chat, update.OnlineMemberCount));
            }
        }

        #endregion

        public void Handle(UpdateChatPermissions update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatPermissions(_chat));
            }
        }

        public void Handle(UpdateChatActionBar update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatActionBar(_chat));
            }
        }

        public void Handle(UpdateChatHasScheduledMessages update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatHasScheduledMessages(_chat));
            }
        }

        public void Handle(UpdateChatReplyMarkup update)
        {
            if (update.ChatId == _chat?.Id)
            {
                var message = update.ReplyMarkupMessage;
                BeginOnUIThread(() => Delegate?.UpdateChatReplyMarkup(_chat, message != null ? _messageFactory.Create(this, message) : null));
            }
        }

        public void Handle(UpdateChatUnreadMentionCount update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatUnreadMentionCount(_chat, update.UnreadMentionCount));
            }
        }

        public void Handle(UpdateChatReadOutbox update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() =>
                {
                    var field = ListField;
                    if (field == null || field.ItemsSource != Items)
                    {
                        return;
                    }

                    var panel = field.ItemsPanelRoot as ItemsStackPanel;
                    if (panel == null || panel.FirstCacheIndex < 0)
                    {
                        return;
                    }

                    for (int i = panel.FirstCacheIndex; i <= panel.LastCacheIndex; i++)
                    {
                        var container = field.ContainerFromIndex(i) as SelectorItem;
                        if (container == null)
                        {
                            continue;
                        }

                        var message = field.ItemFromContainer(container) as MessageViewModel;
                        if (message == null || !message.IsOutgoing)
                        {
                            continue;
                        }

                        var content = container.ContentTemplateRoot as FrameworkElement;
                        if (content is MessageBubble == false)
                        {
                            content = content.FindName("Bubble") as FrameworkElement;
                        }

                        if (content is MessageBubble bubble)
                        {
                            bubble.UpdateMessageState(message);
                        }
                    }
                });
            }
        }

        public void Handle(UpdateChatReadInbox update)
        {
            if (update.ChatId == _chat?.Id && _type == DialogType.History)
            {
                BeginOnUIThread(() =>
                {
                    RaisePropertyChanged(() => UnreadCount);
                });
            }
        }

        public void Handle(UpdateChatDraftMessage update)
        {
            if (update.ChatId == _chat?.Id)
            {
                var header = _composerHeader;
                if (header?.EditingMessage != null)
                {
                    return;
                }

                BeginOnUIThread(() => ShowDraftMessage(_chat));
            }
        }

        public void Handle(UpdateChatDefaultDisableNotification update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatDefaultDisableNotification(_chat, update.DefaultDisableNotification));
            }
        }



        public void Handle(UpdateChatLastMessage update)
        {
            if (update.ChatId == _chat?.Id && update.LastMessage == null)
            {
                IsFirstSliceLoaded = IsEndReached();
            }

            if (update.ChatId == _chat?.Id && _chat.Type is ChatTypePrivate privata)
            {
                var user = CacheService.GetUser(privata.UserId);
                if (user != null && user.Type is UserTypeBot)
                {
                    var fullInfo = CacheService.GetUserFull(user.Id);
                    if (fullInfo != null)
                    {
                        BeginOnUIThread(() => Delegate?.UpdateUserFullInfo(_chat, user, fullInfo, false, _accessToken != null));
                    }
                }
            }
        }

        private bool CheckSchedulingState(Message message)
        {
            if (_type == DialogType.ScheduledMessages)
            {
                return message.SchedulingState != null;
            }
            else if (_type == DialogType.Thread)
            {
                return message.SchedulingState == null && message.GetMessageThreadIdCompat() == _threadId;
            }

            return message.SchedulingState == null && _type == DialogType.History;
        }

        public void Handle(UpdateNewMessage update)
        {
            if (update.Message.ChatId == _chat?.Id && CheckSchedulingState(update.Message))
            {
                var endReached = IsEndReached();
                BeginOnUIThread(() => InsertMessage(update.Message));

                if (!update.Message.IsOutgoing && Settings.Notifications.InAppSounds)
                {
                    _pushService.PlaySound();
                }
            }
        }

        public void Handle(UpdateDeleteMessages update)
        {
            if (update.ChatId == _chat?.Id && !update.FromCache)
            {
                var table = update.MessageIds.ToImmutableHashSet();

                BeginOnUIThread(async () =>
                {
                    using (await _loadMoreLock.WaitAsync())
                    {
                        for (int i = 0; i < Items.Count; i++)
                        {
                            var message = Items[i];
                            if (message.MediaAlbumId != 0 && message.Content is MessageAlbum album)
                            {
                                var found = false;
                                var invalidated = true;

                                for (int k = 0; k < album.Messages.Count; k++)
                                {
                                    if (table.Contains(album.Messages[k].Id))
                                    {
                                        album.Messages.RemoveAt(k);
                                        k--;

                                        if (album.Messages.Count > 0)
                                        {
                                            message.UpdateWith(album.Messages[0]);
                                            album.Invalidate();
                                        }
                                        else
                                        {
                                            invalidated = false;

                                            Items.RemoveAt(i);
                                            i--;
                                        }

                                        found = true;
                                        //break;
                                    }
                                }

                                if (found)
                                {
                                    if (invalidated)
                                    {
                                        Handle(new UpdateMessageContent(message.ChatId, message.Id, album));
                                    }

                                    continue;
                                }
                            }

                            if (table.Contains(message.Id))
                            {
                                Items.RemoveAt(i);
                                i--;
                            }
                            else if (table.Contains(message.ReplyToMessageId))
                            {
                                message.ReplyToMessage = null;
                                message.ReplyToMessageState = ReplyToMessageState.Deleted;

                                Handle(message, bubble => bubble.UpdateMessageReply(message), service => service.UpdateMessage(message));
                            }

                            if (i >= 0 && i == Items.Count - 1 && Items[i].Content is MessageHeaderUnread)
                            {
                                Items.RemoveAt(i);
                                i--;
                            }
                        }
                    }

                    foreach (var id in update.MessageIds)
                    {
                        if (_composerHeader != null && _composerHeader.Matches(id))
                        {
                            ClearReplyCommand.Execute();
                            break;
                        }
                    }
                });
            }
        }



        public void Handle(UpdateMessageContent update)
        {
            if (update.ChatId == _chat?.Id || update.ChatId == _migratedChat?.Id)
            {
                Handle(update.MessageId, message =>
                {
                    if (update.NewContent is MessageAlbum)
                    {
                    }
                    else
                    {
                        message.Content = update.NewContent;
                        
                        if (update.NewContent is MessageExpiredPhoto || update.NewContent is MessageExpiredVideo)
                        {
                            // Probably not the best way
                            Items.Remove(message);
                            InsertMessageInOrder(Items, message);
                        }
                    }

                    ProcessFiles(_chat, new[] { message });
                }, (bubble, message, reply) =>
                {
                    if (reply)
                    {
                        bubble.UpdateMessageReply(message);
                    }
                    else
                    {
                        bubble.UpdateMessageContent(message);
                        Delegate?.ViewVisibleMessages(false);
                    }
                });

                //BeginOnUIThread(() =>
                //{
                //    for (int i = 0; i < PinnedMessages.Count; i++)
                //    {
                //        if (PinnedMessages[i].Id == update.MessageId)
                //        {
                //            PinnedMessages[i].Content = update.NewContent;
                //            Delegate?.UpdatePinnedMessage();

                //            break;
                //        }
                //    }
                //});
            }
        }

        public void Handle(UpdateMessageContentOpened update)
        {
            if (update.ChatId == _chat?.Id)
            {
                Handle(update.MessageId, message =>
                {
                    message.TtlExpiresIn = message.Ttl;

                    switch (message.Content)
                    {
                        case MessageVideoNote videoNote:
                            videoNote.IsViewed = true;
                            break;
                        case MessageVoiceNote voiceNote:
                            voiceNote.IsListened = true;
                            break;
                    }
                }, (bubble, message) => bubble.UpdateMessageContentOpened(message));
            }
        }

        public void Handle(UpdateMessageEphemeralContent update)
        {
            if (update.ChatId == _chat?.Id || update.ChatId == _migratedChat?.Id)
            {
                if (update.ChatId == _chat?.Id)
                {
                    BeginOnUIThread(() =>
                    {
                        var pinned = PinnedMessages.FirstOrDefault(x => x.Id == update.MessageId && x.ChatId == update.ChatId);
                        if (pinned != null)
                        {
                            pinned.EphemeralContent = update.EphemeralContent;
                            Delegate?.UpdatePinnedMessage();
                        }
                    });
                }

                Handle(update.MessageId, message =>
                {
                    message.EphemeralContent = update.EphemeralContent;
                }, (bubble, message, reply) =>
                {
                    if (reply)
                    {
                        bubble.UpdateMessageReply(message);
                    }
                    else
                    {
                        bubble.UpdateMessageContent(message);
                        Delegate?.ViewVisibleMessages(false);
                    }
                }, update.ChatId);
            }
        }

        public void Handle(UpdateMessageMentionRead update)
        {
            if (update.ChatId == _chat?.Id)
            {
                if (_mentions != null && _mentions.Contains(update.MessageId))
                {
                    _mentions.Remove(update.MessageId);
                }

                Handle(update.MessageId, message =>
                {
                    message.ContainsUnreadMention = false;
                });

                BeginOnUIThread(() => Delegate?.UpdateChatUnreadMentionCount(_chat, update.UnreadMentionCount));
            }
        }

        public void Handle(UpdateMessageEdited update)
        {
            if (update.ChatId == _chat?.Id)
            {
                Handle(update.MessageId, message =>
                {
                    message.EditDate = update.EditDate;
                    message.ReplyMarkup = update.ReplyMarkup;
                }, (bubble, message) => bubble.UpdateMessageEdited(message));
            }
        }

        public void Handle(UpdateMessageInteractionInfo update)
        {
            if (update.ChatId == _chat?.Id)
            {
                Handle(update.MessageId, message =>
                {
                    message.InteractionInfo = update.InteractionInfo;
                }, (bubble, message) => bubble.UpdateMessageInteractionInfo(message));
            }
        }

        public void Handle(UpdateMessageIsPinned update)
        {
            if (update.ChatId == _chat?.Id)
            {
                _hasLoadedLastPinnedMessage = false;
                BeginOnUIThread(() => LoadPinnedMessagesSliceAsync(update.MessageId, VerticalAlignment.Center));

                Handle(update.MessageId, message =>
                {
                    message.IsPinned = update.IsPinned;
                }, (bubble, message) => bubble.UpdateMessageIsPinned(message));
            }
        }

        public void Handle(UpdateMessageSendFailed update)
        {
            if (update.Message.ChatId == _chat?.Id)
            {
                Handle(update.OldMessageId, message =>
                {
                    message.Replace(update.Message);
                }, (bubble, message) => bubble.UpdateMessage(message));
            }
        }

        public void Handle(UpdateMessageSendSucceeded update)
        {
            if (update.Message.ChatId == _chat?.Id && CheckSchedulingState(update.Message))
            {
                // Do NOT mutate the item in-place here.
                //
                // ChatView chooses User/Friend DataTemplate when a container is
                // created. A pending message can be inserted before TDLib replaces
                // it with the final sent message. The old implementation called
                // Replace() on the same MessageViewModel, so IsOutgoing/IsChannelPost
                // could change while the ListView kept the old (incoming) template.
                //
                // Remove + reinsert forces ChoosingItemContainer to run again using
                // the final TDLib message. It also updates MessageCollection's
                // internal id set from OldMessageId to the final message id.
                BeginOnUIThread(async () =>
                {
                    using (await _loadMoreLock.WaitAsync())
                    {
                        if (update.Message.ChatId != _chat?.Id || !CheckSchedulingState(update.Message)) return;
                        for (int i = 0; i < Items.Count; i++)
                        {
                            var item = Items[i];

                            if (item.Content is MessageAlbum album)
                            {
                                for (int k = 0; k < album.Messages.Count; k++)
                                {
                                    var child = album.Messages[k];
                                    if (child.Id != update.OldMessageId)
                                    {
                                        continue;
                                    }

                                    var sent = PrepareSentMessage(child, update.Message, item);
                                    Items.RemoveAt(i);

                                    // UniqueList is keyed by message id, so remove
                                    // the temporary-key entry before Replace changes Id.
                                    album.Messages.RemoveAt(k);

                                    if (!album.Messages.Any(x => x.Id == sent.Id)) album.Messages.Add(sent);

                                    var first = album.Messages.FirstOrDefault();
                                    if (first != null)
                                    {
                                        item.UpdateWith(first);
                                    }

                                    album.Invalidate();
                                    Items.Insert(Math.Min(i, Items.Count), item);

                                    Delegate?.ViewVisibleMessages(false);
                                    return;
                                }
                            }

                            if (item.Id == update.OldMessageId)
                            {
                                var sent = PrepareSentMessage(item, update.Message);
                                Items.RemoveAt(i);
                                if (!Items.Any(x => x.Id == sent.Id)) Items.Insert(Math.Min(i, Items.Count), sent);

                                Delegate?.ViewVisibleMessages(false);
                                return;
                            }
                        }
                        // A temporary row may already have been evicted by another update.
                        // Confirm the final message still exists before restoring a single media row.
                        if (IsFirstSliceLoaded == true && update.Message.MediaAlbumId == 0 && FindConfirmedSentMessage(update.Message.Id) == null)
                        {
                            var confirmed = await ProtoService.SendAsync(new GetMessage(update.Message.ChatId, update.Message.Id)) as Message;
                            if (confirmed != null && confirmed.ChatId == _chat?.Id && CheckSchedulingState(confirmed)
                                && FindConfirmedSentMessage(confirmed.Id) == null)
                            {
                                var sent = PrepareSentMessage(_messageFactory.Create(this, confirmed), confirmed);
                                InsertMessageInOrder(Items, sent);
                                Delegate?.ViewVisibleMessages(false);
                            }
                        }
                    }
                });

                if (Settings.Notifications.InAppSounds)
                {
                    _pushService.PlaySound();
                }
            }
        }

        private MessageViewModel FindConfirmedSentMessage(long id)
        {
            return Items.FirstOrDefault(x => !(x.Content is MessageAlbum) && x.Id == id)
                ?? Items.Where(x => x.Content is MessageAlbum).SelectMany(x => ((MessageAlbum)x.Content).Messages)
                    .FirstOrDefault(x => x.Id == id);
        }

        private MessageViewModel PrepareSentMessage(MessageViewModel pending, Message message, MessageViewModel parent = null)
        {
            var existing = FindConfirmedSentMessage(message.Id);
            if (existing != null && !ReferenceEquals(existing, pending)) return existing;
            var sent = new MessageViewModel(pending.ProtoService, pending.PlaybackService, pending.Delegate, message)
            {
                GeneratedContentUnread = true, IsInitial = false, ReplyToMessage = pending.ReplyToMessage
            };
            try { ProcessFiles(_chat, new[] { sent }, parent); }
            catch (Exception ex) { StartupDiagnostics.Failure(ex, "Message.sent.files"); }
            return sent;
        }

        public void Handle(UpdateFile update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            BeginOnUIThread(() =>
            {
                UpdateBotIntroImage(update.File);
                Delegate?.UpdateFile(update.File);
            });

            var header = _composerHeader;
            if (header?.EditingMessageMedia != null && header?.EditingMessageFileId == update.File.Id && update.File.Size == update.File.Remote.UploadedSize)
            {
                BeginOnUIThread(() => ComposerHeader = null);
                ProtoService.Send(new EditMessageMedia(chat.Id, header.EditingMessage.Id, null, header.EditingMessageMedia.Delegate(new InputFileId(update.File.Id), header.EditingMessageCaption)));
            }
        }

        private void Handle(long messageId, Action<MessageViewModel> update, Action<MessageBubble, MessageViewModel> action = null)
        {
            BeginOnUIThread(async () =>
            {
                var field = ListField;
                if (field == null)
                {
                    return;
                }

                using (await _loadMoreLock.WaitAsync())
                {
                    for (int i = 0; i < Items.Count; i++)
                    {
                        var message = Items[i];
                        if (message.Content is MessageAlbum album)
                        {
                            var found = false;

                            if (album.Messages.TryGetValue(messageId, out MessageViewModel child))
                            {
                                update(child);
                                found = true;

                                message.UpdateWith(album.Messages[0]);
                                album.Invalidate();

                                if (action == null)
                                {
                                    break;
                                }

                                var container = field.ContainerFromItem(message) as ListViewItem;
                                if (container == null)
                                {
                                    break;
                                }

                                var content = container.ContentTemplateRoot as FrameworkElement;
                                if (content is MessageBubble == false)
                                {
                                    content = content.FindName("Bubble") as FrameworkElement;
                                }

                                if (content is MessageBubble bubble)
                                {
                                    action(bubble, message);
                                }
                            }

                            if (found)
                            {
                                return;
                            }
                        }

                        if (message.Id == messageId)
                        {
                            update(message);

                            if (action == null)
                            {
                                return;
                            }

                            var container = field.ContainerFromItem(message) as ListViewItem;
                            if (container == null)
                            {
                                return;
                            }

                            var content = container.ContentTemplateRoot as FrameworkElement;
                            if (content is MessageBubble == false)
                            {
                                content = content.FindName("Bubble") as FrameworkElement;
                            }

                            if (content is MessageBubble bubble)
                            {
                                action(bubble, message);
                            }
                        }
                    }
                }
            });
        }

        private void Handle(long messageId, Action<MessageViewModel> update, Action<MessageBubble, MessageViewModel, bool> action, long? chatId = null)
        {
            BeginOnUIThread(async () =>
            {
                var field = ListField;
                if (field == null)
                {
                    return;
                }

                using (await _loadMoreLock.WaitAsync())
                {
                    for (int i = 0; i < Items.Count; i++)
                    {
                        var message = Items[i];
                        if (message.Content is MessageAlbum album)
                        {
                            var found = false;

                            foreach (var child in album.Messages)
                            {
                                if (child.Id == messageId && (!chatId.HasValue || child.ChatId == chatId.Value))
                                {
                                    update(child);
                                    found = true;

                                    message.UpdateWith(album.Messages[0]);
                                    album.Invalidate();

                                    var container = field.ContainerFromItem(message) as ListViewItem;
                                    if (container == null)
                                    {
                                        break;
                                    }

                                    var content = container.ContentTemplateRoot as FrameworkElement;
                                    if (content is MessageBubble == false)
                                    {
                                        content = content.FindName("Bubble") as FrameworkElement;
                                    }

                                    if (content is MessageBubble bubble)
                                    {
                                        action(bubble, message, false);
                                    }

                                    break;
                                }
                            }

                            if (found)
                            {
                                continue;
                            }
                        }


                        var matchesMessage = message.Id == messageId && (!chatId.HasValue || message.ChatId == chatId.Value);
                        var matchesReply = message.ReplyToMessageId == messageId && message.ReplyToMessage != null &&
                            (!chatId.HasValue || message.ReplyToMessage.ChatId == chatId.Value);
                        if (matchesMessage || matchesReply)
                        {
                            var isReply = !matchesMessage && matchesReply;
                            if (matchesMessage)
                            {
                                update(message);
                            }
                            else
                            {
                                update(message.ReplyToMessage);
                            }

                            var container = field.ContainerFromItem(message) as ListViewItem;
                            if (container == null)
                            {
                                continue;
                            }

                            var content = container.ContentTemplateRoot as FrameworkElement;
                            if (content is MessageBubble == false)
                            {
                                content = content.FindName("Bubble") as FrameworkElement;
                            }

                            if (content is MessageBubble bubble)
                            {
                                action(bubble, message, isReply);
                            }
                        }
                    }
                }
            });
        }

        private void Handle(MessageViewModel message, Action<MessageBubble> action1, Action<MessageService> action2)
        {
            var field = ListField;
            if (field == null)
            {
                return;
            }

            var container = field.ContainerFromItem(message) as ListViewItem;
            if (container == null)
            {
                return;
            }

            var content = container.ContentTemplateRoot as FrameworkElement;
            if (content is MessageBubble == false)
            {
                content = content.FindName("Bubble") as FrameworkElement;
            }

            if (content is MessageBubble bubble)
            {
                action1(bubble);
            }
            else if (content is MessageService service)
            {
                action2(service);
            }
        }

        private async void InsertMessage(Message message, long? oldMessageId = null)
        {
            using (await _loadMoreLock.WaitAsync())
            {
                //if (!IsFirstSliceLoaded)
                //{
                //    return;
                //}

                //if (IsEndReached())
                //if (endReached || IsEndReached())
                if (IsFirstSliceLoaded == true || Type == DialogType.ScheduledMessages)
                {
                    var messageCommon = _messageFactory.Create(this, message);
                    messageCommon.GeneratedContentUnread = true;
                    messageCommon.IsInitial = false;

                    var result = new List<MessageViewModel> { messageCommon };
                    await ProcessMessagesAsync(_chat, result);

                    if (result.Count > 0)
                    {
                        if (oldMessageId != null)
                        {
                            var oldMessage = Items.FirstOrDefault(x => x.Id == oldMessageId);
                            if (oldMessage != null)
                            {
                                Items.Remove(oldMessage);
                            }
                        }

                        InsertMessageInOrder(Items, result[0]);
                    }
                }
                else if (message.IsOutgoing)
                {
                    await LoadMessageSliceAsync(null, message.Id, VerticalAlignment.Bottom);
                }
            }
        }

        public static int InsertMessageInOrder(IList<MessageViewModel> messages, MessageViewModel message)
        {
            var position = -1;

            if (messages.Count == 0)
            {
                position = 0;
            }

            for (var i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].Id == 0)
                {
                    if (messages[i].Date < message.Date)
                    {
                        position = i + 1;
                        break;
                    }

                    continue;
                }

                if (messages[i].Id == message.Id)
                {
                    position = -1;
                    break;
                }
                if (messages[i].Id < message.Id)
                {
                    position = i + 1;
                    break;
                }
            }

            if (position != -1)
            {
                messages.Insert(position, message);
            }

            return position;
        }
    }
}
