using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Services;
using Amugram.Views;
using Amugram.Views.Payments;
using Amugram.Views.Popups;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.ViewModels
{
    public partial class DialogViewModel
    {
        #region Reply

        public RelayCommand MessageReplyPreviousCommand { get; }
        private async void MessageReplyPreviousExecute()
        {
            MessageViewModel last = null;

            var data = _composerHeader;
            if (data != null && data.ReplyToMessage != null)
            {
                last = Items.Reverse().FirstOrDefault(x => x.Id != 0 && x.Id < data.ReplyToMessage.Id) ?? Items.LastOrDefault();
            }
            else
            {
                last = Items.LastOrDefault();
            }

            if (last != null)
            {
                MessageReplyCommand.Execute(last);
                await ListField?.ScrollToItem(last, VerticalAlignment.Center, true);
            }
        }

        public RelayCommand MessageReplyNextCommand { get; }
        private async void MessageReplyNextExecute()
        {
            MessageViewModel last = null;

            var data = _composerHeader;
            if (data != null && data.ReplyToMessage != null)
            {
                last = Items.FirstOrDefault(x => x.Id != 0 && x.Id > data.ReplyToMessage.Id);
            }

            if (last != null)
            {
                MessageReplyCommand.Execute(last);
                await ListField?.ScrollToItem(last, VerticalAlignment.Center, true);
            }
            else
            {
                ClearReplyCommand.Execute();
            }
        }

        public RelayCommand<MessageViewModel> MessageReplyCommand { get; }
        private void MessageReplyExecute(MessageViewModel message)
        {
            DisposeSearch();

            if (message == null)
            {
                return;
            }

            if (message.Content is MessageAlbum album)
            {
                message = album.Messages.FirstOrDefault();
            }

            ComposerHeader = new MessageComposerHeader { ReplyToMessage = message };
            TextField?.Focus(FocusState.Keyboard);
        }

        public void QuoteToMessage(MessageViewModel message, FormattedText quote, int position)
        {
            DisposeSearch();

            if (message == null || quote == null || string.IsNullOrEmpty(quote.Text))
            {
                return;
            }

            if (message.Content is MessageAlbum album)
            {
                message = album.Messages.FirstOrDefault();
                if (message == null)
                {
                    return;
                }
            }

            ComposerHeader = new MessageComposerHeader
            {
                ReplyToMessage = message,
                ReplyToQuote = new InputTextQuote(quote, new Telegram.Td.Api.RichText[0], position)
            };

            TextField?.Focus(FocusState.Keyboard);
        }

        #endregion

        #region Delete

        public RelayCommand<MessageViewModel> MessageDeleteCommand { get; }
        private void MessageDeleteExecute(MessageViewModel message)
        {
            if (message == null)
            {
                return;
            }

            var chat = message.GetChat();
            if (chat == null)
            {
                return;
            }

            //if (message != null && message.Media is TLMessageMediaGroup groupMedia)
            //{
            //    ExpandSelection(new[] { message });
            //    MessagesDeleteExecute();
            //    return;
            //}

            MessagesDelete(chat, new[] { message });

            TextField?.Focus(FocusState.Programmatic);
        }

        private async void MessagesDelete(Chat chat, IList<MessageViewModel> messages)
        {
            var first = messages.FirstOrDefault();
            if (first == null)
            {
                return;
            }

            var items = messages.Select(x => x.Get()).ToArray();

            var response = await ProtoService.SendAsync(new GetMessages(chat.Id, items.Select(x => x.Id).ToArray()));
            if (response is Messages updated)
            {
                for (int i = 0; i < updated.MessagesValue.Count; i++)
                {
                    items[i] = updated.MessagesValue[i];
                }
            }

            var sameUser = messages.All(x => x.SenderId.IsEqual(first.SenderId));
            var dialog = new DeleteMessagesPopup(CacheService, items.Where(x => x != null).ToArray());

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            SelectionMode = ListViewSelectionMode.None;

            if (dialog.DeleteAll && sameUser)
            {
                ProtoService.Send(new DeleteChatMessagesBySender(chat.Id, first.SenderId));
            }
            else
            {
                ProtoService.Send(new DeleteMessages(chat.Id, messages.Select(x => x.Id).ToList(), dialog.Revoke));
            }

            if (dialog.BanUser && sameUser)
            {
                ProtoService.Send(new SetChatMemberStatus(chat.Id, first.SenderId, new ChatMemberStatusBanned()));
            }

            if (dialog.ReportSpam && sameUser && chat.Type is ChatTypeSupergroup supertype)
            {
                ProtoService.Send(new ReportSupergroupSpam(supertype.SupergroupId, messages.Select(x => x.Id).ToList()));
            }
        }

        #endregion

        #region Ephemeral content

        private readonly HashSet<(long ChatId, long MessageId)> _pendingEphemeralUndo = new HashSet<(long, long)>();

        public async void RevertMessage(MessageViewModel message)
        {
            if (message == null || !message.IsOutgoing || message.EphemeralContent == null || message.Id == 0) return;
            var key = (ChatId: message.ChatId, MessageId: message.Id);
            if (!_pendingEphemeralUndo.Add(key)) return;
            try
            {
                var response = await ProtoService.SendAsync(new DeleteMessageEphemeralContent(key.ChatId, key.MessageId));
                if (response is Error error)
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (Exception)
            {
                await MessagePopup.ShowAsync(Strings.Resources.UnknownError, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally { _pendingEphemeralUndo.Remove(key); }
        }
        #endregion

        #region Forward

        public RelayCommand<MessageViewModel> MessageForwardCommand { get; }
        private async void MessageForwardExecute(MessageViewModel message)
        {
            //if (messageBase is TLMessage message)
            //{
            //    if (message.Media is TLMessageMediaGroup groupMedia)
            //    {
            //        ExpandSelection(new[] { message });
            //        MessagesForwardExecute();
            //        return;
            //    }

            //    Search = null;
            //    SelectionMode = ListViewSelectionMode.None;

            //    await ShareView.GetForCurrentView().ShowAsync(message);
            //}

            DisposeSearch();
            SelectionMode = ListViewSelectionMode.None;

            if (message.Content is MessageAlbum album)
                await SharePopup.GetForCurrentView().ShowAsync(album.Messages.Select(x => x.Get()).ToList());
            else await SharePopup.GetForCurrentView().ShowAsync(message.Get());

            TextField?.Focus(FocusState.Programmatic);
        }

        #endregion

        #region Share

        public RelayCommand<MessageViewModel> MessageShareCommand { get; }
        private async void MessageShareExecute(MessageViewModel message)
        {
            if (message.Content is MessageAlbum album)
            {
                await SharePopup.GetForCurrentView().ShowAsync(album.Messages.Select(x => x.Get()).ToList());
            }
            else
            {
                await SharePopup.GetForCurrentView().ShowAsync(message.Get());
            }
        }

        #endregion

        #region Multiple Delete

        public RelayCommand MessagesDeleteCommand { get; }
        private void MessagesDeleteExecute()
        {
            var messages = new List<MessageViewModel>(SelectedItems);

            var first = messages.FirstOrDefault();
            if (first == null)
            {
                return;
            }

            var chat = first.GetChat();
            if (chat == null)
            {
                return;
            }

            MessagesDelete(chat, messages);
        }

        private bool MessagesDeleteCanExecute()
        {
            return SelectedItems.Count > 0 && SelectedItems.All(x => x.CanBeDeletedForAllUsers || x.CanBeDeletedOnlyForSelf);
        }

        #endregion

        #region Multiple Forward

        public RelayCommand MessagesForwardCommand { get; }
        private async void MessagesForwardExecute()
        {
            var messages = SelectedItems.Where(x => x.CanBeForwarded)
                .SelectMany(x => x.Content is MessageAlbum album ? album.Messages.Select(item => item.Get()) : new[] { x.Get() })
                .GroupBy(x => new { x.ChatId, x.Id }).Select(x => x.First()).OrderBy(x => x.Id).ToList();
            if (messages.Count > 0)
            {
                DisposeSearch();
                SelectionMode = ListViewSelectionMode.None;

                await SharePopup.GetForCurrentView().ShowAsync(messages);

                TextField?.Focus(FocusState.Programmatic);
            }
        }

        private bool MessagesForwardCanExecute()
        {
            return SelectedItems.Count > 0 && SelectedItems.All(x => x.CanBeForwarded);
        }

        #endregion

        #region Multiple Copy

        public RelayCommand MessagesCopyCommand { get; }
        private void MessagesCopyExecute()
        {
            var messages = SelectedItems.OrderBy(x => x.Id).ToList();
            if (messages.Count > 0)
            {
                var builder = new StringBuilder();
                SelectionMode = ListViewSelectionMode.None;

                foreach (var message in messages)
                {
                    var chat = message.GetChat();
                    var title = chat.Title;

                    if (CacheService.TryGetUser(message.SenderId, out Telegram.Td.Api.User senderUser))
                    {
                        title = senderUser.GetFullName();
                    }
                    else if (CacheService.TryGetChat(message.SenderId, out Chat senderChat))
                    {
                        title = ProtoService.GetTitle(senderChat);
                    }

                    var date = BindConvert.Current.DateTime(message.Date);
                    builder.AppendLine(string.Format("{0}, [{1} {2}]", title, BindConvert.Current.ShortDate.Format(date), BindConvert.Current.ShortTime.Format(date)));

                    if (message.ForwardInfo?.Origin is MessageOriginChat fromChat)
                    {
                        var from = ProtoService.GetChat(fromChat.SenderChatId);
                        builder.AppendLine($"[{Strings.Resources.ForwardedMessage}]");
                        builder.AppendLine($"[{Strings.Resources.From} {ProtoService.GetTitle(from)}]");
                    }
                    else if (message.ForwardInfo?.Origin is MessageOriginChannel forwardedPost)
                    {
                        var from = ProtoService.GetChat(forwardedPost.ChatId);
                        builder.AppendLine($"[{Strings.Resources.ForwardedMessage}]");
                        builder.AppendLine($"[{Strings.Resources.From} {ProtoService.GetTitle(from)}]");
                    }
                    else if (message.ForwardInfo?.Origin is MessageOriginUser forwardedFromUser)
                    {
                        var from = ProtoService.GetUser(forwardedFromUser.SenderUserId);
                        builder.AppendLine($"[{Strings.Resources.ForwardedMessage}]");
                        builder.AppendLine($"[{Strings.Resources.From} {from.GetFullName()}]");
                    }
                    else if (message.ForwardInfo?.Origin is MessageOriginHiddenUser forwardedFromHiddenUser)
                    {
                        builder.AppendLine($"[{Strings.Resources.ForwardedMessage}]");
                        builder.AppendLine($"[{Strings.Resources.From} {forwardedFromHiddenUser.SenderName}]");
                    }

                    if (message.ReplyToMessage != null)
                    {
                        if (CacheService.TryGetUser(message.ReplyToMessage.SenderId, out Telegram.Td.Api.User replyUser))
                        {
                            builder.AppendLine($"[In reply to {replyUser.GetFullName()}]");
                        }
                        else if (CacheService.TryGetChat(message.ReplyToMessage.SenderId, out Chat replyChat))
                        {
                            builder.AppendLine($"[In reply to {replyChat.Title}]");
                        }
                    }

                    if (message.Content is MessagePhoto photo)
                    {
                        builder.Append($"[{Strings.Resources.AttachPhoto}]");

                        if (photo.Caption != null && !string.IsNullOrEmpty(photo.Caption.Text))
                        {
                            builder.AppendLine();
                            builder.AppendLine(photo.Caption.Text);
                        }
                    }
                    else if (message.Content is MessageVoiceNote voiceNote)
                    {
                        builder.Append($"[{Strings.Resources.AttachAudio}]");

                        if (voiceNote.Caption != null && !string.IsNullOrEmpty(voiceNote.Caption.Text))
                        {
                            builder.AppendLine();
                            builder.AppendLine(voiceNote.Caption.Text);
                        }
                    }
                    else if (message.Content is MessageVideo video)
                    {
                        builder.Append($"[{Strings.Resources.AttachVideo}]");

                        if (video.Caption != null && !string.IsNullOrEmpty(video.Caption.Text))
                        {
                            builder.AppendLine();
                            builder.AppendLine(video.Caption.Text);
                        }
                    }
                    else if (message.Content is MessageVideoNote)
                    {
                        builder.Append($"[{Strings.Resources.AttachRound}]");
                    }
                    else if (message.Content is MessageAnimation animation)
                    {
                        builder.Append($"[{Strings.Resources.AttachGif}]");

                        if (animation.Caption != null && !string.IsNullOrEmpty(animation.Caption.Text))
                        {
                            builder.AppendLine();
                            builder.AppendLine(animation.Caption.Text);
                        }
                    }
                    else if (message.Content is MessageSticker sticker)
                    {
                        if (!string.IsNullOrEmpty(sticker.Sticker.Emoji))
                        {
                            builder.AppendLine($"[{sticker.Sticker.Emoji} {Strings.Resources.AttachSticker}]");
                        }
                        else
                        {
                            builder.AppendLine($"[{Strings.Resources.AttachSticker}]");
                        }
                    }
                    else if (message.Content is MessageAudio audio)
                    {
                        builder.Append($"[{Strings.Resources.AttachMusic}]");

                        if (audio.Caption != null && !string.IsNullOrEmpty(audio.Caption.Text))
                        {
                            builder.AppendLine();
                            builder.AppendLine(audio.Caption.Text);
                        }
                    }
                    else if (message.Content is MessageLocation location)
                    {
                        builder.AppendLine($"[{Strings.Resources.AttachLocation}]");
                        builder.AppendLine(string.Format(CultureInfo.InvariantCulture, "https://www.bing.com/maps/?pc=W8AP&FORM=MAPXSH&where1=44.312783,9.33426&locsearch=1", location.Location.Latitude, location.Location.Longitude));
                    }
                    else if (message.Content is MessageVenue venue)
                    {
                        builder.AppendLine($"[{Strings.Resources.AttachLocation}]");
                        builder.AppendLine(venue.Venue.Title);
                        builder.AppendLine(venue.Venue.Address);
                        builder.AppendLine(string.Format(CultureInfo.InvariantCulture, "https://www.bing.com/maps/?pc=W8AP&FORM=MAPXSH&where1=44.312783,9.33426&locsearch=1", venue.Venue.Location.Latitude, venue.Venue.Location.Longitude));
                    }
                    else if (message.Content is MessageContact contact)
                    {
                        builder.AppendLine($"[{Strings.Resources.AttachContact}]");
                        builder.AppendLine(contact.Contact.GetFullName());
                        builder.AppendLine(PhoneNumber.Format(contact.Contact.PhoneNumber));
                    }
                    else if (message.Content is MessagePoll poll)
                    {
                        builder.AppendLine($"[{Strings.Resources.Poll}: {poll.Poll.Question.Text}");

                        foreach (var option in poll.Poll.Options)
                        {
                            builder.AppendLine($"- {option.Text}");
                        }
                    }
                    else if (message.Content is MessageText text)
                    {
                        builder.AppendLine(text.Text.Text);
                    }

                    if (message != messages.Last())
                    {
                        builder.AppendLine();
                    }
                }

                var dataPackage = new DataPackage();
                dataPackage.SetText(builder.ToString());
                ClipboardEx.TrySetContent(dataPackage);
            }
        }

        private bool MessagesCopyCanExecute()
        {
            return SelectedItems.Count > 0;
        }

        #endregion

        #region Multiple Report

        public RelayCommand MessagesReportCommand { get; }
        private async void MessagesReportExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var myId = CacheService.Options.MyId;
            var messages = SelectedItems
                .Where(x => x.SenderId is MessageSenderChat || (x.SenderId is MessageSenderUser senderUser && senderUser.UserId != myId))
                .OrderBy(x => x.Id).Select(x => x.Id).ToList();
            if (messages.Count < 1)
            {
                return;
            }

            var items = new[]
            {
                new SelectRadioItem(new ReportReasonSpam(), Strings.Resources.ReportChatSpam, true),
                new SelectRadioItem(new ReportReasonViolence(), Strings.Resources.ReportChatViolence, false),
                new SelectRadioItem(new ReportReasonPornography(), Strings.Resources.ReportChatPornography, false),
                new SelectRadioItem(new ReportReasonChildAbuse(), Strings.Resources.ReportChatChild, false),
                new SelectRadioItem(new ReportReasonCustom(), Strings.Resources.ReportChatOther, false)
            };

            var dialog = new SelectRadioPopup(items);
            dialog.Title = Strings.Resources.ReportChat;
            dialog.PrimaryButtonText = Strings.Resources.OK;
            dialog.SecondaryButtonText = Strings.Resources.Cancel;

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            var reason = dialog.SelectedIndex as ReportReason;
            if (reason == null)
            {
                return;
            }

            var text = string.Empty;
            var input = new InputDialog();
            input.Title = Strings.Resources.ReportChat;
            input.PlaceholderText = Strings.Resources.ReportChatDescription;
            input.IsPrimaryButtonEnabled = true;
            input.IsSecondaryButtonEnabled = true;
            input.PrimaryButtonText = Strings.Resources.OK;
            input.SecondaryButtonText = Strings.Resources.Cancel;

            var inputResult = await input.ShowQueuedAsync();
            if (inputResult == ContentDialogResult.Primary)
            {
                text = input.Text;
            }
            else
            {
                return;
            }

            ProtoService.Send(new ReportChat(chat.Id, new byte[0], messages, text));
        }

        private bool MessagesReportCanExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return false;
            }

            var myId = CacheService.Options.MyId;
            return chat.CanBeReported && SelectedItems.Count > 0
                && SelectedItems.All(x => x.SenderId is MessageSenderChat || (x.SenderId is MessageSenderUser senderUser && senderUser.UserId != myId));
        }

        #endregion

        #region Select

        public RelayCommand<MessageViewModel> MessageSelectCommand { get; }
        private void MessageSelectExecute(MessageViewModel message)
        {
            DisposeSearch();

            if (message.MediaAlbumId != 0 && _groupedMessages.TryGetValue(message.MediaAlbumId, out MessageViewModel group))
            {
                message = group;
            }

            SelectionMode = ListViewSelectionMode.Multiple;
            ListField?.SelectedItems.Add(message);

            ExpandSelection(new[] { message });
        }

        #endregion

        #region Retry

        public RelayCommand<MessageViewModel> MessageRetryCommand { get; }
        private readonly HashSet<(long ChatId, long MessageId)> _pendingMessageRetries = new HashSet<(long, long)>();
        private async void MessageRetryExecute(MessageViewModel message)
        {
            if (message == null || Chat?.Id != message.ChatId)
                return;

            var key = (ChatId: message.ChatId, MessageId: message.Id);
            if (!_pendingMessageRetries.Add(key)) return;
            try
            {
                var options = await PreparePaidSendAsync(Chat, null);
                if (options != null && Chat?.Id == message.ChatId)
                {
                    var result = await ProtoService.SendAsync(new ResendMessages(message.ChatId, new[] { message.Id }, null, options.PaidMessageStarCount));
                    if (result is Error error && Chat?.Id == message.ChatId)
                        await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
                }
            }
            catch (Exception ex)
            {
                StartupDiagnostics.TraceImmediate("message.retry.exception type=" + ex.GetType().Name);
                if (Chat?.Id == message.ChatId)
                    await MessagePopup.ShowAsync(Strings.Resources.UnknownError, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally
            {
                _pendingMessageRetries.Remove(key);
            }
        }

        #endregion

        #region Copy

        public RelayCommand<MessageViewModel> MessageCopyCommand { get; }
        private async void MessageCopyExecute(MessageViewModel message)
        {
            if (message == null)
            {
                return;
            }

            var input = message.Content.GetCaption();
            if (message.Content is MessageText text)
            {
                input = text.Text;
            }
            else if (message.Content is MessageContact contact)
            {
                input = new FormattedText(PhoneNumber.Format(contact.Contact.PhoneNumber), new TextEntity[0]);
            }

            if (input != null)
            {
                var dataPackage = new DataPackage();
                dataPackage.SetText(input.Text);
                dataPackage.SetData(FormattedTextClipboard.Format, FormattedTextClipboard.Encode(input));

                if (input.Entities.Count > 0)
                {
                    var stream = new InMemoryRandomAccessStream();
                    using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
                    {
                        writer.WriteInt32(input.Entities.Count(x => x.IsEditable()));

                        foreach (var entity in input.Entities.Where(x => x.IsEditable()))
                        {
                            writer.WriteInt32(entity.Offset);
                            writer.WriteInt32(entity.Length);

                            switch (entity.Type)
                            {
                                case TextEntityTypeBold bold:
                                    writer.WriteByte(1);
                                    break;
                                case TextEntityTypeItalic italic:
                                    writer.WriteByte(2);
                                    break;
                                case TextEntityTypeCode code:
                                case TextEntityTypePre pre:
                                case TextEntityTypePreCode preCode:
                                    writer.WriteByte(3);
                                    break;
                                case TextEntityTypeTextUrl textUrl:
                                    writer.WriteByte(4);
                                    writer.WriteInt32(textUrl.Url.Length);
                                    writer.WriteString(textUrl.Url);
                                    break;
                                case TextEntityTypeMentionName mentionName:
                                    writer.WriteByte(5);
                                    writer.WriteInt64(mentionName.UserId);
                                    break;
                            }
                        }

                        await writer.FlushAsync();
                        await writer.StoreAsync();
                    }

                    stream.Seek(0);
                    dataPackage.SetData("application/x-tl-field-tags", stream.CloneStream());
                }

                ClipboardEx.TrySetContent(dataPackage);
            }
        }

        #endregion

        #region Copy media

        public RelayCommand<MessageViewModel> MessageCopyMediaCommand { get; }
        private async void MessageCopyMediaExecute(MessageViewModel message)
        {
            var photo = message.GetPhoto();
            if (photo == null)
            {
                return;
            }

            var big = photo.GetBig();
            if (big == null)
            {
                return;
            }

            if (big.Photo.Local.IsDownloadingCompleted)
            {
                try
                {
                    var temp = await StorageFile.GetFileFromPathAsync(big.Photo.Local.Path);

                    var dataPackage = new DataPackage();
                    dataPackage.SetBitmap(RandomAccessStreamReference.CreateFromFile(temp));
                    ClipboardEx.TrySetContent(dataPackage);
                }
                catch { }
            }
        }

        #endregion

        #region Copy link

        public RelayCommand<MessageViewModel> MessageCopyLinkCommand { get; }
        private async void MessageCopyLinkExecute(MessageViewModel message)
        {
            if (message == null)
            {
                return;
            }

            var chat = message.GetChat();
            if (chat == null)
            {
                return;
            }

            BaseObject response;
            try
            {
                response = await ProtoService.SendAsync(new GetMessageLink(chat.Id, message.Id, 0, 0, string.Empty, false, _threadId != 0));
            }
            catch (Exception ex)
            {
                if (Chat?.Id == chat.Id) await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK);
                return;
            }
            if (Chat?.Id != chat.Id) return;
            if (response is MessageLink link)
            {
                var dataPackage = new DataPackage();
                dataPackage.SetText(link.Link);
                ClipboardEx.TrySetContent(dataPackage);

                if (!link.IsPublic)
                {
                    await MessagePopup.ShowAsync(Strings.Resources.LinkCopiedPrivate, Strings.Resources.AppName, Strings.Resources.OK);
                }
            }
            else if (response is Error error)
            {
                await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        #endregion

        #region Edit

        public RelayCommand MessageEditLastCommand { get; }
        private async void MessageEditLastExecute()
        {
            var last = Items.LastOrDefault(x => x.CanBeEdited);
            if (last != null)
            {
                MessageEditCommand.Execute(last);
                await ListField?.ScrollToItem(last, VerticalAlignment.Center, true);
            }
        }

        public RelayCommand<MessageViewModel> MessageEditCommand { get; }
        private void MessageEditExecute(MessageViewModel message)
        {
            CurrentInlineBot = null;
            DisposeSearch();
            SaveDraft();

            var container = new MessageComposerHeader { EditingMessage = message };
            var input = message.Content.GetCaption();

            if (message.Content is MessageText text)
            {
                input = text.Text;
                container.WebPagePreview = text.LinkPreview;
                container.WebPageUrl = text.LinkPreview?.Url;
            }

            ComposerHeader = container;
            SetText(input);

            //if (message?.Media is TLMessageMediaGroup groupMedia)
            //{
            //    message = groupMedia.Layout.Messages.FirstOrDefault();
            //}

            //if (message == null)
            //{
            //    return;
            //}

            //var response = await LegacyService.GetMessageEditDataAsync(Peer, message.Id);
            //if (response.IsSucceeded)
            //{
            //    BeginOnUIThread(() =>
            //    {
            //        var messageEditText = GetMessageEditText(response.Result, message);
            //        StartEditMessage(messageEditText, message);
            //    });
            //}
            //else
            //{
            //    BeginOnUIThread(() =>
            //    {
            //        //this.IsWorking = false;
            //        //if (error.CodeEquals(ErrorCode.BAD_REQUEST) && error.TypeEquals(ErrorType.MESSAGE_ID_INVALID))
            //        //{
            //        //    MessageBox.Show(Strings.Additional.EditMessageError, Strings.Additional.Error, 0);
            //        //    return;
            //        //}
            //        Logs.Log.Write("messages.getMessageEditData error " + response.Error);
            //    });
            //}
        }

        #endregion

        #region View thread

        public RelayCommand<MessageViewModel> MessageThreadCommand { get; }
        private async void MessageThreadExecute(MessageViewModel message)
        {
            var response = await ProtoService.SendAsync(new GetMessageThread(message.ChatId, message.Id));
            if (response is MessageThreadInfo)
            {
                NavigationService.NavigateToThread(message.ChatId, message.Id, message.Id);
            }
        }

        #endregion

        #region Pin

        public RelayCommand<MessageViewModel> MessagePinCommand { get; }
        private async void MessagePinExecute(MessageViewModel message)
        {
            var chat = message.GetChat();
            if (chat == null)
            {
                return;
            }

            if (message.IsPinned)
            {
                var confirm = await MessagePopup.ShowAsync(Strings.Resources.UnpinMessageAlert, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                if (confirm == ContentDialogResult.Primary)
                {
                    ProtoService.Send(new UnpinChatMessage(chat.Id, message.Id));
                }
            }
            else
            {
                var channel = chat.Type is ChatTypeSupergroup super && super.IsChannel;
                var self = chat.Type is ChatTypePrivate privata && privata.UserId == CacheService.Options.MyId;

                var last = PinnedMessages.LastOrDefault();

                var dialog = new MessagePopup();
                dialog.Title = Strings.Resources.PinMessageAlertTitle;

                if (last != null && last.Id > message.Id)
                {
                    dialog.Message = Strings.Resources.PinOldMessageAlert;
                }
                else if (channel)
                {
                    dialog.Message = Strings.Resources.PinMessageAlertChannel;
                }
                else if (chat.Type is ChatTypePrivate)
                {
                    dialog.Message = Strings.Resources.PinMessageAlertChat;
                }
                else
                {
                    dialog.Message = Strings.Resources.PinMessageAlert;
                }

                dialog.PrimaryButtonText = Strings.Resources.OK;
                dialog.SecondaryButtonText = Strings.Resources.Cancel;

                if (chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup && !channel)
                {
                    dialog.CheckBoxLabel = Strings.Resources.PinNotify;
                    dialog.IsChecked = true;
                }
                else if (chat.Type is ChatTypePrivate && !self)
                {
                    dialog.CheckBoxLabel = string.Format(Strings.Resources.PinAlsoFor, chat.Title);
                    dialog.IsChecked = false;
                }

                var confirm = await dialog.ShowQueuedAsync();
                if (confirm == ContentDialogResult.Primary)
                {
                    var disableNotification = false;
                    var onlyForSelf = false;

                    if (chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup && !channel)
                    {
                        disableNotification = dialog.IsChecked == false;
                    }
                    else if (chat.Type is ChatTypePrivate && !self)
                    {
                        onlyForSelf = dialog.IsChecked == false;
                    }

                    ProtoService.Send(new PinChatMessage(chat.Id, message.Id, disableNotification, onlyForSelf));
                }
            }
        }

        #endregion

        #region Report

        public RelayCommand<MessageViewModel> MessageReportCommand { get; }
        private async void MessageReportExecute(MessageViewModel message)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var items = new[]
            {
                new SelectRadioItem(new ReportReasonSpam(), Strings.Resources.ReportChatSpam, true),
                new SelectRadioItem(new ReportReasonViolence(), Strings.Resources.ReportChatViolence, false),
                new SelectRadioItem(new ReportReasonPornography(), Strings.Resources.ReportChatPornography, false),
                new SelectRadioItem(new ReportReasonChildAbuse(), Strings.Resources.ReportChatChild, false),
                new SelectRadioItem(new ReportReasonCustom(), Strings.Resources.ReportChatOther, false)
            };

            var dialog = new SelectRadioPopup(items);
            dialog.Title = Strings.Resources.ReportChat;
            dialog.PrimaryButtonText = Strings.Resources.OK;
            dialog.SecondaryButtonText = Strings.Resources.Cancel;

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            var reason = dialog.SelectedIndex as ReportReason;
            if (reason == null)
            {
                return;
            }

            var text = string.Empty;
            var input = new InputDialog();
            input.Title = Strings.Resources.ReportChat;
            input.PlaceholderText = Strings.Resources.ReportChatDescription;
            input.IsPrimaryButtonEnabled = true;
            input.IsSecondaryButtonEnabled = true;
            input.PrimaryButtonText = Strings.Resources.OK;
            input.SecondaryButtonText = Strings.Resources.Cancel;

            var inputResult = await input.ShowQueuedAsync();
            if (inputResult == ContentDialogResult.Primary)
            {
                text = input.Text;
            }
            else
            {
                return;
            }

            ProtoService.Send(new ReportChat(chat.Id, new byte[0], new[] { message.Id }, text));
        }

        #endregion

        #region Send now

        public RelayCommand<MessageViewModel> MessageSendNowCommand { get; }
        private void MessageSendNowExecute(MessageViewModel message)
        {
            ProtoService.Send(new EditMessageSchedulingState(message.ChatId, message.Id, null));
        }

        #endregion

        #region Reschedule

        public RelayCommand<MessageViewModel> MessageRescheduleCommand { get; }
        private async void MessageRescheduleExecute(MessageViewModel message)
        {
            var options = await PickMessageSendOptionsAsync(true);
            if (options?.SchedulingState == null)
            {
                return;
            }

            ProtoService.Send(new EditMessageSchedulingState(message.ChatId, message.Id, options.SchedulingState));
        }

        #endregion

        #region Keyboard button

        private async System.Threading.Tasks.Task OpenMiniAppAsync(MessageViewModel message, string url, string buttonText, bool keyboard = false)
        {
            var origin = NavigationService.Content;
            var bot = message.GetViaBotUser();
            if (keyboard && bot == null && CacheService.TryGetUser(message.SenderId, out Telegram.Td.Api.User sender))
                bot = sender;
            if (bot == null || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
                !string.IsNullOrEmpty(uri.UserInfo))
                return;

            var parameters = new WebAppOpenParameters { ApplicationName = "Amugram", Theme = MiniAppTheme.Create() };
            string openedUrl = null;
            long launchId = 0;
            try
            {
                if (keyboard)
                {
                    StartupDiagnostics.Trace("miniapp.keyboard request.begin");
                    var response = await ProtoService.SendAsync(new GetWebAppUrl(bot.Id, url, parameters));
                    StartupDiagnostics.Trace("miniapp.keyboard request.complete type=" + (response?.GetType().Name ?? "null"));
                    if (response is WebAppUrl webAppUrl)
                        openedUrl = webAppUrl.Url;
                }
                else
                {
                    var service = ProtoService;
                    var chatId = Chat?.Id;
                    bool IsCurrent() => ReferenceEquals(origin, NavigationService.Content) &&
                        ReferenceEquals(service, ProtoService) && Chat?.Id == chatId;
                    if (!await ConfirmMiniAppLaunchAsync(service, bot, IsCurrent) || !IsCurrent()) return;
                    var response = await ProtoService.SendAsync(new OpenWebApp
                    {
                        ChatId = message.ChatId,
                        BotUserId = bot.Id,
                        Url = url,
                        Parameters = parameters
                    });
                    if (response is WebAppInfo info)
                    {
                        openedUrl = info.Url?.Url;
                        launchId = info.LaunchId;
                    }
                }
                if (!ReferenceEquals(origin, NavigationService.Content))
                {
                    StartupDiagnostics.Trace("miniapp.navigation.stale");
                    return;
                }
                if (Uri.TryCreate(openedUrl, UriKind.Absolute, out var opened) && opened.Scheme == "https" &&
                    string.IsNullOrEmpty(opened.UserInfo))
                {
                    StartupDiagnostics.Trace("miniapp.response.valid");
                    StartupDiagnostics.Trace("miniapp.navigation.begin");
                    NavigationService.Navigate(typeof(MiniAppPage), new Dictionary<string, object>
                    {
                        ["service"] = ProtoService, ["url"] = openedUrl, ["launchId"] = launchId,
                        ["botId"] = bot.Id, ["buttonText"] = buttonText, ["keyboard"] = keyboard,
                        ["sourceChatId"] = Chat?.Id ?? 0L
                    });
                    StartupDiagnostics.Trace("miniapp.navigation.complete");
                }
                else
                {
                    StartupDiagnostics.Trace("miniapp.response.invalid");
                    await MessagePopup.ShowAsync(LocaleService.Current.GetString("Additional.RichUnsupportedAction"), Strings.Resources.AppName, Strings.Resources.OK);
                }
            }
            catch (Exception exception)
            {
                StartupDiagnostics.Trace("miniapp.open.failed type=" + exception.GetType().Name);
                try
                {
                    await MessagePopup.ShowAsync(LocaleService.Current.GetString("Additional.RichUnsupportedAction"), Strings.Resources.AppName, Strings.Resources.OK);
                }
                catch (Exception popupException)
                {
                    StartupDiagnostics.Trace("miniapp.error_dialog.failed type=" + popupException.GetType().Name);
                }
            }
        }

        private bool _openingBotMenuWebApp;
        private bool _openingBotMainWebApp;
        private static int _miniAppDisclaimerOpen;

        private static async System.Threading.Tasks.Task<bool> ConfirmMiniAppLaunchAsync(
            IProtoService service, Telegram.Td.Api.User bot, Func<bool> isCurrent)
        {
            if (service == null || bot == null || bot.Id <= 0 || isCurrent == null || !isCurrent()) return false;
            var myId = service.Options?.MyId ?? 0;
            bool SameAccount() => (service.Options?.MyId ?? 0) == myId && isCurrent();
            var key = "miniapp.disclaimer." + myId.ToString(CultureInfo.InvariantCulture) + "." +
                bot.Id.ToString(CultureInfo.InvariantCulture);
            try
            {
                var values = ApplicationData.Current.LocalSettings.Values;
                if (myId > 0 && values.TryGetValue(key, out var value) && value is bool accepted && accepted) return SameAccount();
            }
            catch (Exception) { }

            if (System.Threading.Interlocked.CompareExchange(ref _miniAppDisclaimerOpen, 1, 0) != 0) return false;
            try
            {
                if (!SameAccount()) return false;
                var text = string.Format(Strings.Resources.BotPermissionGameAlert, bot.GetFullName());
                var result = await MessagePopup.ShowAsync(text, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                if (result != ContentDialogResult.Primary || !SameAccount()) return false;
                // Remember only an explicit acceptance for this account and bot.
                try { if (myId > 0) ApplicationData.Current.LocalSettings.Values[key] = true; }
                catch (Exception) { }
                return true;
            }
            catch (Exception) { return false; }
            finally { System.Threading.Interlocked.Exchange(ref _miniAppDisclaimerOpen, 0); }
        }

        public async System.Threading.Tasks.Task<bool> OpenBotMainWebAppAsync()
        {
            if (_openingBotMainWebApp) return true;
            var chat = Chat;
            if (!(chat?.Type is ChatTypePrivate peer)) return false;
            var service = ProtoService;
            var user = service.GetUser(peer.UserId);
            if (!(user?.Type is UserTypeBot bot) || !bot.HasMainWebApp) return false;

            var origin = NavigationService.Content;
            bool IsCurrent() => Chat?.Id == chat.Id && ReferenceEquals(service, ProtoService) &&
                ReferenceEquals(origin, NavigationService.Content);
            _openingBotMainWebApp = true;
            try
            {
                var response = await service.SendAsync(new GetMainWebApp(chat.Id, user.Id, string.Empty,
                    new WebAppOpenParameters { ApplicationName = "Amugram", Theme = MiniAppTheme.Create() }));
                if (!IsCurrent()) return true;
                if (response is MainWebApp app && Uri.TryCreate(app.Url?.Url, UriKind.Absolute, out var uri) &&
                    uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo))
                {
                    NavigationService.Navigate(typeof(MiniAppPage), new Dictionary<string, object>
                    {
                        ["service"] = service, ["url"] = uri.AbsoluteUri, ["launchId"] = 0L,
                        ["botId"] = user.Id, ["buttonText"] = string.Empty, ["keyboard"] = false,
                        ["sourceChatId"] = chat.Id
                    });
                }
                else await ShowBotMenuOpenErrorAsync();
                return true;
            }
            catch (Exception exception)
            {
                StartupDiagnostics.Trace("miniapp.bot_main.open.failed type=" + exception.GetType().Name);
                if (IsCurrent()) await ShowBotMenuOpenErrorAsync();
                return true;
            }
            finally { _openingBotMainWebApp = false; }
        }

        public async System.Threading.Tasks.Task<bool> OpenBotMenuWebAppAsync()
        {
            if (_openingBotMenuWebApp) return true;
            var chat = Chat;
            if (!(chat?.Type is ChatTypePrivate peer)) return false;
            var bot = ProtoService.GetUser(peer.UserId);
            if (!(bot?.Type is UserTypeBot)) return false;

            var origin = NavigationService.Content;
            _openingBotMenuWebApp = true;
            try
            {
                var menu = await MessageHelper.GetBotWebAppMenuAsync(ProtoService, bot.Id);
                if (Chat?.Id != chat.Id || !ReferenceEquals(origin, NavigationService.Content)) return true;
                if (!MessageHelper.TryGetBotMenuWebAppUri(menu, out var menuUri)) return false;
                if (Chat?.Id != chat.Id || !ReferenceEquals(origin, NavigationService.Content)) return true;

                var service = ProtoService;
                bool IsCurrent() => Chat?.Id == chat.Id && ReferenceEquals(service, ProtoService) &&
                    ReferenceEquals(origin, NavigationService.Content);
                if (!await ConfirmMiniAppLaunchAsync(service, bot, IsCurrent) || !IsCurrent()) return true;

                var linkType = await ProtoService.SendAsync(new GetInternalLinkType(menuUri.OriginalString));
                StartupDiagnostics.Trace("miniapp.bot_menu.link type=" + (linkType?.GetType().Name ?? "null"));
                if (Chat?.Id != chat.Id || !ReferenceEquals(origin, NavigationService.Content)) return true;
                // Ordinary HTTPS app URLs are not Telegram internal links. Open them
                // through OpenWebApp even when classification returns an error.
                if (linkType is InternalLinkTypeWebApp || linkType is InternalLinkTypeMainWebApp)
                {
                    MessageHelper.OpenTelegramUrl(ProtoService, NavigationService, menuUri, Chat?.Id ?? 0L);
                    return true;
                }

                var opened = await ProtoService.SendAsync(new OpenWebApp
                {
                    ChatId = chat.Id,
                    BotUserId = bot.Id,
                    // TDLib uses menu:// to set from_bot_menu on the request.
                    Url = "menu://" + menuUri.OriginalString,
                    Parameters = new WebAppOpenParameters { ApplicationName = "Amugram", Theme = MiniAppTheme.Create() }
                }) as WebAppInfo;
                StartupDiagnostics.Trace("miniapp.bot_menu.open result=" + (opened == null ? "unavailable" : "available"));
                if (Chat?.Id != chat.Id || !ReferenceEquals(origin, NavigationService.Content)) return true;
                if (opened?.Url != null && Uri.TryCreate(opened.Url.Url, UriKind.Absolute, out var authorized) &&
                    authorized.Scheme == "https" && string.IsNullOrEmpty(authorized.UserInfo))
                {
                    NavigationService.Navigate(typeof(MiniAppPage), new Dictionary<string, object>
                    {
                        ["service"] = ProtoService, ["url"] = authorized.AbsoluteUri, ["launchId"] = opened.LaunchId,
                        ["botId"] = bot.Id, ["buttonText"] = menu.Text ?? string.Empty, ["keyboard"] = false,
                        ["sourceChatId"] = chat.Id
                    });
                }
                else await ShowBotMenuOpenErrorAsync();
                return true;
            }
            catch (Exception exception)
            {
                StartupDiagnostics.Trace("miniapp.bot_menu.open.failed type=" + exception.GetType().Name);
                await ShowBotMenuOpenErrorAsync();
                return true;
            }
            finally { _openingBotMenuWebApp = false; }
        }
        private async System.Threading.Tasks.Task ShowBotMenuOpenErrorAsync()
        {
            try
            {
                await MessagePopup.ShowAsync(Strings.Resources.MiniAppLoadFailed, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (Exception popupException)
            {
                StartupDiagnostics.Trace("miniapp.bot_menu.error_dialog.failed type=" + popupException.GetType().Name);
            }
        }
        public async void KeyboardButtonExecute(MessageViewModel message, object button)
        {
            if (button is InlineKeyboardButton inline)
            {
                if (message.SchedulingState != null)
                {
                    await MessagePopup.ShowAsync(Strings.Resources.MessageScheduledBotAction, Strings.Resources.AppName, Strings.Resources.OK);
                    return;
                }

                var chat = message.GetChat();
                if (chat == null)
                {
                    return;
                }

                if (inline.Type is InlineKeyboardButtonTypeWebApp webApp)
                {
                    await OpenMiniAppAsync(message, webApp.Url, inline.Text);
                }
                else if (inline.Type is InlineKeyboardButtonTypeBuy buy)
                {
                    if (message.Content is MessageInvoice invoice && invoice.ReceiptMessageId != 0)
                    {
                        //var response = await ProtoService.SendAsync(new GetPaymentReceipt(chat.Id, invoice.ReceiptMessageId));
                        //if (response is PaymentReceipt receipt)
                        //{
                        //    NavigationService.Navigate(typeof(PaymentReceiptPage), TLTuple.Create(message, receipt));
                        //}

                        NavigationService.Navigate(typeof(PaymentReceiptPage), new ReceiptNavigation(chat.Id, invoice.ReceiptMessageId));
                    }
                    else
                    {
                        // TODO:
                        await MessagePopup.ShowAsync("Payments are coming soon!", Strings.Resources.AppName, "OK");
                        return;
                    }
                }
                else if (inline.Type is InlineKeyboardButtonTypeLoginUrl loginUrl)
                {
                    var response = await ProtoService.SendAsync(new GetLoginUrlInfo(chat.Id, message.Id, loginUrl.Id));
                    if (response is LoginUrlInfoOpen infoOpen)
                    {
                        OpenUrl(infoOpen.Url, !infoOpen.SkipConfirmation);
                    }
                    else if (response is LoginUrlInfoRequestConfirmation requestConfirmation)
                    {
                        var dialog = new LoginUrlInfoPopup(CacheService, requestConfirmation);
                        var confirm = await dialog.ShowQueuedAsync();
                        if (confirm != ContentDialogResult.Primary || !dialog.HasAccepted)
                        {
                            return;
                        }

                        response = await ProtoService.SendAsync(new GetLoginUrl(chat.Id, message.Id, loginUrl.Id, dialog.HasWriteAccess));
                        if (response is HttpUrl httpUrl)
                        {
                            if (MessageHelper.TryCreateUri(httpUrl.Url, out Uri uri))
                            {
                                await Launcher.LaunchUriAsync(uri);
                            }
                        }
                        else if (response is Error)
                        {
                            if (MessageHelper.TryCreateUri(loginUrl.Url, out Uri uri))
                            {
                                await Launcher.LaunchUriAsync(uri);
                            }
                        }
                    }
                }
                else if (inline.Type is InlineKeyboardButtonTypeSwitchInline switchInline)
                {
                    var bot = message.GetViaBotUser();
                    if (bot == null)
                    {
                        return;
                    }

                    if (switchInline.TargetChat is TargetChatCurrent)
                    {
                        SetText(string.Format("@{0} {1}", bot.GetActiveUsername(), switchInline.Query), focus: true);
                        ResolveInlineBot(bot.GetActiveUsername(), switchInline.Query);
                    }
                    else
                    {
                        await SharePopup.GetForCurrentView().ShowAsync(switchInline, bot);
                    }
                }
                else if (inline.Type is InlineKeyboardButtonTypeUrl urlButton)
                {
                    if (MessageHelper.TryCreateUri(urlButton.Url, out Uri uri))
                    {
                        if (MessageHelper.IsTelegramUrl(uri))
                        {
                            MessageHelper.OpenTelegramUrl(ProtoService, NavigationService, uri, Chat?.Id ?? 0L);
                        }
                        else
                        {
                            var confirm = await MessagePopup.ShowAsync(string.Format(Strings.Resources.OpenUrlAlert, urlButton.Url), Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                            if (confirm != ContentDialogResult.Primary)
                            {
                                return;
                            }

                            await Launcher.LaunchUriAsync(uri);
                        }
                    }
                }
                else if (inline.Type is InlineKeyboardButtonTypeCallback callback)
                {
                    var bot = message.GetViaBotUser();
                    if (bot != null)
                    {
                        InformativeMessage = _messageFactory.Create(this, Amugram.Common.TdExtensions.CreateLegacyMessage(0, new MessageSenderUser(bot.Id), 0, null, null, false, false, false, false, false, true, false, false, false, false, false, false, false, false, 0, 0, null, null, 0, 0, 0, 0, 0, 0, string.Empty, 0, string.Empty, Amugram.Common.TdExtensions.CreateLegacyMessageText(new FormattedText(Strings.Resources.Loading, new TextEntity[0]), null), null));
                    }

                    var response = await ProtoService.SendAsync(new GetCallbackQueryAnswer(chat.Id, message.Id, new CallbackQueryPayloadData(callback.Data)));
                    if (response is CallbackQueryAnswer answer)
                    {
                        if (!string.IsNullOrEmpty(answer.Text))
                        {
                            if (answer.ShowAlert)
                            {
                                await new MessagePopup(answer.Text).ShowQueuedAsync();
                            }
                            else
                            {
                                if (bot == null)
                                {
                                    // TODO:
                                    await new MessagePopup(answer.Text).ShowQueuedAsync();
                                    return;
                                }

                                InformativeMessage = _messageFactory.Create(this, Amugram.Common.TdExtensions.CreateLegacyMessage(0, new MessageSenderUser(bot.Id), 0, null, null, false, false, false, false, false, true, false, false, false, false, false, false, false, false, 0, 0, null, null, 0, 0, 0, 0, 0, 0, string.Empty, 0, string.Empty, Amugram.Common.TdExtensions.CreateLegacyMessageText(new FormattedText(answer.Text, new TextEntity[0]), null), null));
                            }
                        }
                        else if (!string.IsNullOrEmpty(answer.Url))
                        {
                            if (MessageHelper.TryCreateUri(answer.Url, out Uri uri))
                            {
                                if (MessageHelper.IsTelegramUrl(uri))
                                {
                                    MessageHelper.OpenTelegramUrl(ProtoService, NavigationService, uri, Chat?.Id ?? 0L);
                                }
                                else
                                {
                                    //var dialog = new MessagePopup(response.Result.Url, "Open this link?");
                                    //dialog.PrimaryButtonText = "OK";
                                    //dialog.SecondaryButtonText = "Cancel";

                                    //var result = await dialog.ShowQueuedAsync();
                                    //if (result != ContentDialogResult.Primary)
                                    //{
                                    //    return;
                                    //}

                                    await Launcher.LaunchUriAsync(uri);
                                }
                            }
                        }
                    }
                }
                else if (inline.Type is InlineKeyboardButtonTypeCallbackGame)
                {
                    var game = message.Content as MessageGame;
                    if (game == null)
                    {
                        return;
                    }

                    var response = await ProtoService.SendAsync(new GetCallbackQueryAnswer(chat.Id, message.Id, new CallbackQueryPayloadGame(game.Game.ShortName)));
                    if (response is CallbackQueryAnswer answer && !string.IsNullOrEmpty(answer.Url))
                    {
                        var bundle = new Dictionary<string, object>();
                        bundle.Add("title", game.Game.Title);
                        bundle.Add("url", answer.Url);
                        bundle.Add("message", message.Id);
                        bundle.Add("chat", message.ChatId);

                        var viaBot = message.GetViaBotUser();
                        if (viaBot != null)
                        {
                            bundle.Add("username", viaBot.GetActiveUsername());
                        }

                        ChatActionManager.SetTyping(new ChatActionStartPlayingGame());
                        NavigationService.Navigate(typeof(GamePage), bundle);
                    }
                }
            }
            else if (button is KeyboardButton keyboardButton)
            {
                if (keyboardButton.Type is KeyboardButtonTypeWebApp webApp)
                {
                    await OpenMiniAppAsync(message, webApp.Url, keyboardButton.Text, true);
                }
                else if (keyboardButton.Type is KeyboardButtonTypeRequestPhoneNumber)
                {
                    var response = await ProtoService.SendAsync(new GetMe());
                    if (response is Telegram.Td.Api.User cached)
                    {
                        var chat = CacheService.GetChat(message?.ChatId ?? _chat?.Id ?? 0);
                        if (chat == null)
                        {
                            return;
                        }

                        var content = Strings.Resources.AreYouSureShareMyContactInfo;
                        if (chat.Type is ChatTypePrivate privata)
                        {
                            var withUser = ProtoService.GetUser(privata.UserId);
                            if (withUser != null)
                            {
                                content = withUser.Type is UserTypeBot ? Strings.Resources.AreYouSureShareMyContactInfoBot : string.Format(Strings.Resources.AreYouSureShareMyContactInfoUser, PhoneNumber.Format(cached.PhoneNumber), withUser.GetFullName());
                            }
                        }

                        var confirm = await MessagePopup.ShowAsync(content, Strings.Resources.ShareYouPhoneNumberTitle, Strings.Resources.OK, Strings.Resources.Cancel);
                        if (confirm == ContentDialogResult.Primary)
                        {
                            await SendContactAsync(chat, new Contact(cached.PhoneNumber, cached.FirstName, cached.LastName, string.Empty, cached.Id), null);
                        }
                    }
                }
                else if (keyboardButton.Type is KeyboardButtonTypeRequestLocation)
                {
                    var confirm = await MessagePopup.ShowAsync(Strings.Resources.ShareYouLocationInfo, Strings.Resources.ShareYouLocationTitle, Strings.Resources.OK, Strings.Resources.Cancel);
                    if (confirm == ContentDialogResult.Primary)
                    {
                        var location = await _locationService.GetPositionAsync();
                        if (location != null)
                        {
                            var chat = CacheService.GetChat(message.ChatId);
                            if (chat == null)
                            {
                                return;
                            }

                            await SendMessageAsync(chat, 0, new InputMessageLocation(location), null);
                        }
                    }
                }
                else if (keyboardButton.Type is KeyboardButtonTypeRequestPoll requestPoll)
                {
                    await SendPollAsync(requestPoll.ForceQuiz, requestPoll.ForceRegular, _chat?.Type is ChatTypeSupergroup super && super.IsChannel);
                }
                else if (keyboardButton.Type is KeyboardButtonTypeText)
                {
                    await SendMessageAsync(keyboardButton.Text);
                }
            }
        }

        #endregion

        #region Sticker info

        public RelayCommand<MessageViewModel> MessageAddStickerCommand { get; }
        private void MessageAddStickerExecute(MessageViewModel message)
        {
            if (message.Content is MessageSticker sticker && sticker.Sticker.SetId != 0)
            {
                OpenSticker(sticker.Sticker);
            }
            else if (message.Content is MessageText text && text.LinkPreview?.GetSticker() != null && text.LinkPreview.GetSticker().SetId != 0)
            {
                OpenSticker(text.LinkPreview.GetSticker());
            }
        }

        #endregion

        #region Fave sticker

        public RelayCommand<MessageViewModel> MessageFaveStickerCommand { get; }
        private void MessageFaveStickerExecute(MessageViewModel message)
        {
            var sticker = message.Content as MessageSticker;
            if (sticker == null)
            {
                return;
            }

            ProtoService.Send(new AddFavoriteSticker(new InputFileId(sticker.Sticker.StickerValue.Id)));
        }

        #endregion

        #region Unfave sticker

        public RelayCommand<MessageViewModel> MessageUnfaveStickerCommand { get; }
        private void MessageUnfaveStickerExecute(MessageViewModel message)
        {
            var sticker = message.Content as MessageSticker;
            if (sticker == null)
            {
                return;
            }

            ProtoService.Send(new RemoveFavoriteSticker(new InputFileId(sticker.Sticker.StickerValue.Id)));
        }

        #endregion

        #region Save file as

        public RelayCommand<MessageViewModel> MessageSaveMediaCommand { get; }
        private async void MessageSaveMediaExecute(MessageViewModel message)
        {
            var result = message.Get().GetFileAndName(true);

            var file = result.File;
            if (file == null || !file.Local.IsDownloadingCompleted)
            {
                return;
            }

            var cached = await ProtoService.GetFileAsync(file);
            if (cached == null)
            {
                return;
            }

            var fileName = result.FileName;
            if (string.IsNullOrEmpty(fileName))
            {
                fileName = Path.GetFileName(file.Local.Path);
            }

            var clean = ProtoService.Execute(new CleanFileName(fileName));
            if (clean is Text text && !string.IsNullOrEmpty(text.TextValue))
            {
                fileName = text.TextValue;
            }

            var extension = Path.GetExtension(fileName);
            if (string.IsNullOrEmpty(extension))
            {
                extension = ".dat";
            }

            try
            {
                var picker = new FileSavePicker();
                picker.FileTypeChoices.Add($"{extension.TrimStart('.').ToUpper()} File", new[] { extension });
                picker.SuggestedStartLocation = PickerLocationId.Downloads;
                picker.SuggestedFileName = fileName;

                var picked = await picker.PickSaveFileAsync();
                if (picked != null)
                {
                    await cached.CopyAndReplaceAsync(picked);
                }
            }
            catch { }
        }

        #endregion

        #region Save to GIFs

        public RelayCommand<MessageViewModel> MessageSaveAnimationCommand { get; }
        private void MessageSaveAnimationExecute(MessageViewModel message)
        {
            if (message.Content is MessageAnimation animation)
            {
                ProtoService.Send(new AddSavedAnimation(new InputFileId(animation.Animation.AnimationValue.Id)));
            }
            else if (message.Content is MessageText text && text.LinkPreview != null && text.LinkPreview.GetAnimation() != null)
            {
                ProtoService.Send(new AddSavedAnimation(new InputFileId(text.LinkPreview.GetAnimation().AnimationValue.Id)));
            }
        }

        #endregion

        #region Open with

        public RelayCommand<MessageViewModel> MessageOpenWithCommand { get; }
        private async void MessageOpenWithExecute(MessageViewModel message)
        {
            var result = message.Get().GetFileAndName(true);

            var file = result.File;
            if (file == null || !file.Local.IsDownloadingCompleted)
            {
                return;
            }

            var item = await ProtoService.GetFileAsync(file);
            if (item != null)
            {
                var options = new LauncherOptions();
                options.DisplayApplicationPicker = true;

                await Launcher.LaunchFileAsync(item, options);
            }
        }

        public RelayCommand<MessageViewModel> MessageOpenWithVlcCommand { get; }
        private async void MessageOpenWithVlcExecute(MessageViewModel message)
        {
            var result = message.Get().GetFileAndName(true);

            var file = result.File;
            if (file == null || !file.Local.IsDownloadingCompleted)
            {
                return;
            }

            var item = await ProtoService.GetFileAsync(file);
            if (item != null)
            {
                var copiedFile = await item.CopyAsync(KnownFolders.VideosLibrary, "OpenWithVLCtmp.UnigramMobile", NameCollisionOption.ReplaceExisting);
                var uriVlc = new Uri(@"vlc://openstream/?from=url&url=" + copiedFile.Path);
                await Launcher.LaunchUriAsync(uriVlc);
            }
        }

        #endregion

        #region Show in folder

        public RelayCommand<MessageViewModel> MessageOpenFolderCommand { get; }
        private async void MessageOpenFolderExecute(MessageViewModel message)
        {
            var result = message.Get().GetFileAndName(true);

            var file = result.File;
            if (file == null || !file.Local.IsDownloadingCompleted)
            {
                return;
            }

            var item = await ProtoService.GetFileAsync(file);
            if (item != null)
            {
                try
                {
                    var folder = await item.GetParentAsync();

                    var options = new FolderLauncherOptions();
                    options.ItemsToSelect.Add(item);

                    await Launcher.LaunchFolderAsync(folder, options);
                }
                catch { }
            }
        }

        #endregion

        #region Add contact

        public RelayCommand<MessageViewModel> MessageAddContactCommand { get; }
        private async void MessageAddContactExecute(MessageViewModel message)
        {
            var contact = message.Content as MessageContact;
            if (contact == null)
            {
                return;
            }

            var user = CacheService.GetUser(contact.Contact.UserId);
            if (user == null)
            {
                return;
            }

            var fullInfo = CacheService.GetUserFull(contact.Contact.UserId);
            if (fullInfo == null)
            {
                fullInfo = await ProtoService.SendAsync(new GetUserFullInfo(contact.Contact.UserId)) as UserFullInfo;
            }

            if (fullInfo == null)
            {
                return;
            }

            var dialog = new EditUserNamePopup(user.FirstName, user.LastName, fullInfo.NeedPhoneNumberPrivacyException);

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary)
            {
                ProtoService.Send(new AddContact(user.Id, new Telegram.Td.Api.ImportedContact { PhoneNumber = user.PhoneNumber, FirstName = dialog.FirstName, LastName = dialog.LastName, Note = null },
                    fullInfo.NeedPhoneNumberPrivacyException ? dialog.SharePhoneNumber : true));
            }
        }

        #endregion

        #region Service message

        public RelayCommand<MessageViewModel> MessageServiceCommand { get; }
        private async void MessageServiceExecute(MessageViewModel message)
        {
            if (message.Content is MessageHeaderDate)
            {
                var date = BindConvert.Current.DateTime(message.Date);

                var dialog = new CalendarPopup();
                dialog.MaxDate = DateTimeOffset.Now.Date;
                dialog.SelectedDates.Add(date);

                var confirm = await dialog.ShowQueuedAsync();
                if (confirm == ContentDialogResult.Primary && dialog.SelectedDates.Count > 0)
                {
                    var first = dialog.SelectedDates.FirstOrDefault();
                    var offset = first.Date.ToTimestamp();

                    await LoadDateSliceAsync(offset);
                }
            }
            else if (message.Content is MessagePinMessage pinMessage && pinMessage.MessageId != 0)
            {
                await LoadMessageSliceAsync(message.Id, pinMessage.MessageId);
            }
            else if (message.Content is MessageGameScore gameScore && gameScore.GameMessageId != 0)
            {
                await LoadMessageSliceAsync(message.Id, gameScore.GameMessageId);
            }
        }

        #endregion

        #region Unvote poll

        public RelayCommand<MessageViewModel> MessageUnvotePollCommand { get; }
        private async void MessageUnvotePollExecute(MessageViewModel message)
        {
            var poll = message.Content as MessagePoll;
            if (poll == null)
            {
                return;
            }

            if (!poll.Poll.AllowsRevoting || poll.Poll.IsClosed) return;
            await SetPollAnswerAsync(message, new int[0]);
        }

        #endregion

        #region Stop poll

        public RelayCommand<MessageViewModel> MessageStopPollCommand { get; }
        private readonly HashSet<(long ChatId, long MessageId)> _stoppingPolls = new HashSet<(long, long)>();
        private async void MessageStopPollExecute(MessageViewModel message)
        {
            var poll = message?.Content as MessagePoll;
            if (poll == null || poll.Poll.IsClosed)
            {
                return;
            }
            var key = (ChatId: message.ChatId, MessageId: message.Id);
            if (!_stoppingPolls.Add(key)) return;
            try
            {
                var confirm = await MessagePopup.ShowAsync(Strings.Resources.StopPollAlertText, Strings.Resources.StopPollAlertTitle, Strings.Resources.Stop, Strings.Resources.Cancel);
                if (confirm != ContentDialogResult.Primary) return;
                var response = await ProtoService.SendAsync(new StopPoll(message.ChatId, message.Id, null));
                if (response is Error error)
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (Exception ex)
            {
                await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally
            {
                _stoppingPolls.Remove(key);
            }
        }

        #endregion
    }
}
