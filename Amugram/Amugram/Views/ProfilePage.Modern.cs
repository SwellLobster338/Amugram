using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Views.Popups;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views
{
    public sealed partial class ProfilePage
    {
        private Audio _profileAudio;
        private BadgeButton _profileStoriesButton;
        private bool _profileStoriesCanEdit;
        private void UpdateProfileAudio(Audio audio)
        {
            _profileAudio = audio;
            ModernProfileAudio.Visibility = audio == null ? Visibility.Collapsed : Visibility.Visible;
            if (audio != null)
                ModernProfileAudioTitle.Text = string.IsNullOrEmpty(audio.Performer)
                    ? (string.IsNullOrEmpty(audio.Title) ? audio.FileName : audio.Title)
                    : audio.Performer + " — " + (string.IsNullOrEmpty(audio.Title) ? audio.FileName : audio.Title);
        }
        private void UpdateModernProfileFeatures(Chat chat)
        {
            UpdateProfileAudio(null);
            var own = chat != null && (ViewModel.IsMyProfile || ViewModel.ProtoService.IsSavedMessages(chat));
            var channel = chat?.Type is ChatTypeSupergroup type && type.IsChannel;
            SharedMedia.SetModernTabs(chat, ViewModel.NavigationService);
            ModernProfileFeatures.Visibility = chat?.Type is ChatTypePrivate || channel ? Visibility.Visible : Visibility.Collapsed;
            if (_profileStoriesButton == null)
            {
                _profileStoriesButton = new BadgeButton
                {
                    Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText248"),
                    Tag = "stories",
                    Glyph = ((char)Symbol.Pictures).ToString(),
                    FontFamily = new Windows.UI.Xaml.Media.FontFamily("Segoe MDL2 Assets"),
                    Style = Application.Current.Resources["GlyphBadgeButtonStyle"] as Style,
                    MinHeight = 48
                };
                _profileStoriesButton.Click += ModernProfile_Click;
                ModernProfileFeatures.Items.Add(_profileStoriesButton);
            }
            ModernSendGift.Visibility = !own ? Visibility.Visible : Visibility.Collapsed;
            ModernCreateStory.Visibility = Visibility.Collapsed;
            ModernChannelMessages.Visibility = channel ? Visibility.Visible : Visibility.Collapsed;
            var group = ViewModel.ProtoService.GetSupergroup(chat);
            _profileStoriesCanEdit = own || channel && (group?.Status is ChatMemberStatusCreator
                || group?.Status is ChatMemberStatusAdministrator storyAdmin && storyAdmin.Rights?.CanEditStories == true);
            ModernChannelMessagesSettings.Visibility = channel && (group?.Status is ChatMemberStatusCreator
                || group?.Status is ChatMemberStatusAdministrator directMessagesAdmin && directMessagesAdmin.Rights.CanManageDirectMessages) ? Visibility.Visible : Visibility.Collapsed;
        }
        private async void ModernProfile_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null) return;
            var feature = (sender as FrameworkElement)?.Tag as string;
            MediaTrace.Write("profile.action.begin", "feature=" + (feature ?? "unknown") + ",chatType=" + chat.Type.GetType().Name);
            try
            {
                switch (feature)
                {
                    case "profileAudio":
                        if (_profileAudio != null)
                        {
                            var player = TLContainer.Current.Resolve<Amugram.Services.IPlaybackService>(ViewModel.ProtoService.SessionId);
                            player.Enqueue(new Message { Id = -_profileAudio.AudioValue.Id, ChatId = 0,
                                Content = new MessageAudio(_profileAudio, new FormattedText(string.Empty, new TextEntity[0])) });
                            if (chat.Type is ChatTypePrivate privateChat)
                                await new ProfileAudioList(ViewModel.ProtoService, privateChat.UserId, _profileAudio)
                                    .ShowQueuedAsync(ViewModel.NavigationService);
                        }
                        break;
                    case "gifts": await new ProfileGiftsGrid(ViewModel.ProtoService, chat.Id).ShowQueuedAsync(ViewModel.NavigationService); break;
                    case "sendGift": await new SendGiftPopup(ViewModel.ProtoService, chat.Id).ShowQueuedAsync(ViewModel.NavigationService); break;
                    case "stories":
                        MediaTrace.WriteImmediate("profile.stories.construct.begin", "chatType=" + chat.Type.GetType().Name);
                        var albums = new StoryAlbumsPopup(ViewModel.ProtoService, chat.Id,
                            ViewModel.IsMyProfile || ViewModel.ProtoService.IsSavedMessages(chat), _profileStoriesCanEdit);
                        MediaTrace.WriteImmediate("profile.stories.construct.complete", "feature=stories");
                        MediaTrace.WriteImmediate("profile.stories.show.begin", "feature=stories");
                        await albums.ShowQueuedAsync(ViewModel.NavigationService);
                        MediaTrace.WriteImmediate("profile.stories.show.complete", "feature=stories");
                        MediaTrace.WriteImmediate("profile.action.completed", "feature=stories");
                        break;
                    case "createStory": await new CreateStoryPopup(ViewModel.ProtoService).ShowQueuedAsync(ViewModel.NavigationService); break;
                    case "messagesSettings":
                        if (chat.Type is ChatTypeSupergroup channel) await new ChannelDirectMessagesPopup(ViewModel.ProtoService, chat.Id, channel.SupergroupId).ShowQueuedAsync(ViewModel.NavigationService); break;
                    case "messages":
                        var type = chat.Type as ChatTypeSupergroup;
                        if (type == null) return;
                        var result = await ViewModel.ProtoService.SendAsync(new GetSupergroupFullInfo(type.SupergroupId));
                        if (result is Error error) throw new InvalidOperationException(error.Message);
                        var full = result as SupergroupFullInfo;
                        if (full == null || full.DirectMessagesChatId == 0) throw new InvalidOperationException("В этом канале сообщения отключены.");
                        var directChat = await ViewModel.ProtoService.SendAsync(new GetChat(full.DirectMessagesChatId)) as Chat;
                        if (directChat == null) throw new InvalidOperationException("Не удалось открыть сообщения каналу.");
                        var group = ViewModel.ProtoService.GetSupergroup(directChat);
                        if (group?.IsAdministeredDirectMessagesGroup == true)
                            await new ModernListsPopup(ViewModel.ProtoService, ModernListKind.DirectMessages, directChat.Id,
                                (id, messageId) => ViewModel.NavigationService.NavigateToChat(id, messageId)).ShowQueuedAsync(ViewModel.NavigationService);
                        else await new TopicHistoryPopup(ViewModel.ProtoService, directChat, chat.Title,
                            (id, messageId) => ViewModel.NavigationService.NavigateToChat(id, messageId)).ShowQueuedAsync(ViewModel.NavigationService);
                        break;
                }
            }
            catch (Exception ex)
            {
                MediaTrace.Write("profile.action.failed", "feature=" + (feature ?? "unknown") + ",error=" + ex.GetType().Name + ",message=" + ex.Message);
                await MessagePopup.ShowAsync(ex.Message, "Ошибка", Strings.Resources.OK);
            }
        }
    }

    internal sealed class ProfileAudioList : ModernFeaturePopup
    {
        private const string DragFileIdKey = "Amugram.ProfileAudioFileId";
        private readonly long _userId;
        private readonly Dictionary<int, int> _positionsByFileId = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _fileIdsByPosition = new Dictionary<int, int>();
        private readonly List<Message> _tracks = new List<Message>();
        private readonly Button _more;
        private Audio _initialSeed;
        private Guid _playbackQueueToken;
        private int _offset;
        private int _totalCount;
        private bool _mutating;
        private Task _loadTask;

        internal ProfileAudioList(Amugram.Services.IProtoService service, long userId, Audio first)
            : base(service, Strings.Resources.SharedMusicTab)
        {
            _userId = userId;
            if (first?.AudioValue != null)
            {
                _initialSeed = first;
                AddAudio(first, 0);
            }
            _more = Action(Symbol.More, Strings.Resources.Loading, LoadAsync);
            Opened += async (s, e) =>
            {
                try { await LoadAsync(); }
                catch (Exception ex) { if (!IsClosed) { Status.Visibility = Visibility.Visible; Status.Text = ex.Message; _more.Content = Strings.Resources.Retry; } }
            };
        }

        private void AddAudio(Audio audio, int serverPosition)
        {
            if (audio?.AudioValue == null || serverPosition < 0) return;
            var fileId = audio.AudioValue.Id;
            if (_positionsByFileId.ContainsKey(fileId) || _fileIdsByPosition.ContainsKey(serverPosition)) return;
            _positionsByFileId[fileId] = serverPosition;
            _fileIdsByPosition[serverPosition] = fileId;
            var title = string.IsNullOrEmpty(audio.Title) ? audio.FileName : audio.Title;
            var label = (string.IsNullOrEmpty(audio.Performer) ? title : audio.Performer + " — " + title)
                + "   " + TimeSpan.FromSeconds(audio.Duration).ToString(@"m\:ss");
            var track = new Message { Id = -audio.AudioValue.Id, ChatId = 0,
                Content = new MessageAudio(audio, new FormattedText(string.Empty, new TextEntity[0])) };
            _tracks.Add(track);
            var button = Action(Symbol.Play, label, () =>
            {
                _playbackQueueToken = TLContainer.Current.Resolve<Amugram.Services.IPlaybackService>(Service.SessionId)
                    .EnqueueProfileAudio(_tracks, track);
                return Task.CompletedTask;
            });
            button.Tag = fileId;
            if (_userId == Service.Options.MyId)
            {
                // Keep the localized movement commands in the context menu as an
                // accessible alternative; drag-and-drop is an additional touch path.
                button.CanDrag = true;
                button.AllowDrop = true;
                button.DragStarting += Track_DragStarting;
                button.DragOver += Track_DragOver;
                button.Drop += Track_Drop;
            }
            var menu = new MenuFlyout();
            var save = new MenuFlyoutItem { Text = Strings.Additional.Resource.GetString("ProfileMusicSave") };
            save.Click += async (sender, args) =>
            {
                try { await Request(new AddProfileAudio(new InputAudio(new InputFileId(audio.AudioValue.Id), null,
                    audio.Duration, audio.Title ?? string.Empty, audio.Performer ?? string.Empty))); }
                catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
            };
            menu.Items.Add(save);
            if (_userId == Service.Options.MyId)
            {
                var first = new MenuFlyoutItem { Text = Strings.Additional.Resource.GetString("ProfileMusicFirst") };
                first.Click += async (sender, args) =>
                {
                    await SetPositionAsync(audio.AudioValue.Id, 0);
                };
                var moveUp = new MenuFlyoutItem { Text = Strings.Additional.Resource.GetString("ProfileMusicMoveUp") };
                moveUp.Click += async (sender, args) =>
                {
                    await MoveAsync(audio.AudioValue.Id, -1);
                };
                var moveDown = new MenuFlyoutItem { Text = Strings.Additional.Resource.GetString("ProfileMusicMoveDown") };
                moveDown.Click += async (sender, args) =>
                {
                    await MoveAsync(audio.AudioValue.Id, 1);
                };
                menu.Items.Add(first); menu.Items.Add(moveUp); menu.Items.Add(moveDown);
                var remove = new MenuFlyoutItem { Text = Strings.Resources.Delete };
                remove.Click += async (sender, args) =>
                {
                    if (_mutating) return;
                    if (await MessagePopup.ShowAsync(Strings.Additional.Resource.GetString("ProfileMusicRemoveConfirm"), Title,
                        Strings.Resources.Delete, Strings.Resources.Cancel) != ContentDialogResult.Primary || _mutating || IsClosed) return;
                    _mutating = true;
                    try
                    {
                        if (_loadTask != null) await _loadTask;
                        if (IsClosed) return;
                        var result = await Request(new RemoveProfileAudio(audio.AudioValue.Id));
                        if (!(result is Ok)) throw new InvalidOperationException("The server did not confirm removing this track.");
                        var loadedCount = _offset;
                        Reset();
                        await ReloadLoadedAsync(loadedCount);
                    }
                    catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
                    finally { _mutating = false; }
                };
                menu.Items.Add(remove);
            }
            button.ContextFlyout = menu;
            if (_more != null)
            {
                Panel.Children.Remove(button);
                Panel.Children.Insert(Panel.Children.IndexOf(_more), button);
            }
        }

        private void Reset()
        {
            _initialSeed = null;
            _offset = 0; _totalCount = 0; _positionsByFileId.Clear(); _fileIdsByPosition.Clear(); _tracks.Clear();
            for (int i = Panel.Children.Count - 1; i >= 0; i--)
                if (Panel.Children[i] != Status && Panel.Children[i] != _more) Panel.Children.RemoveAt(i);
        }

        private async Task SetPositionAsync(int fileId, int afterFileId)
        {
            if (_mutating || IsClosed) return;
            _mutating = true;
            try
            {
                if (_loadTask != null) await _loadTask;
                if (IsClosed) return;
                var result = await Request(new SetProfileAudioPosition(fileId, afterFileId));
                if (!(result is Ok)) throw new InvalidOperationException("The server did not confirm changing this track's position.");
                var loadedCount = _offset;
                Reset();
                await ReloadLoadedAsync(loadedCount);
            }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
            finally { _mutating = false; }
        }

        private async Task MoveAsync(int fileId, int direction)
        {
            if (_mutating || IsClosed || (direction != -1 && direction != 1)) return;
            _mutating = true;
            try
            {
                if (_loadTask != null) await _loadTask;
                if (IsClosed) return;
                int position;
                if (!_positionsByFileId.TryGetValue(fileId, out position)) return;
                if (direction < 0)
                {
                    if (position == 0) return;
                    int afterFileId = 0;
                    if (position > 1 && !_fileIdsByPosition.TryGetValue(position - 2, out afterFileId)) return;
                    await SetPositionAndRefreshAsync(fileId, afterFileId);
                    return;
                }

                while (position + 1 >= _offset && _offset < _totalCount && !IsClosed)
                {
                    var previousOffset = _offset;
                    await LoadAsync(true);
                    if (_offset <= previousOffset) break;
                    if (!_positionsByFileId.TryGetValue(fileId, out position)) return;
                }
                if (IsClosed || position + 1 >= _totalCount) return;
                int nextFileId;
                if (!_fileIdsByPosition.TryGetValue(position + 1, out nextFileId)) return;
                await SetPositionAndRefreshAsync(fileId, nextFileId);
            }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
            finally { _mutating = false; }
        }

        private async Task SetPositionAndRefreshAsync(int fileId, int afterFileId)
        {
            var result = await Request(new SetProfileAudioPosition(fileId, afterFileId));
            if (!(result is Ok)) throw new InvalidOperationException("The server did not confirm changing this track's position.");
            var loadedCount = _offset;
            Reset();
            await ReloadLoadedAsync(loadedCount);
        }

        private void Track_DragStarting(UIElement sender, DragStartingEventArgs args)
        {
            var button = sender as Button;
            if (_userId != Service.Options.MyId || button?.Tag == null || _mutating || IsClosed)
            {
                args.Cancel = true;
                return;
            }

            args.Data.Properties[DragFileIdKey] = (int)button.Tag;
            args.Data.RequestedOperation = DataPackageOperation.Move;
        }

        private void Track_DragOver(object sender, DragEventArgs args)
        {
            int fileId;
            if (_userId == Service.Options.MyId && !IsClosed && TryGetDraggedFileId(args.DataView, out fileId)
                && _positionsByFileId.ContainsKey(fileId))
            {
                args.AcceptedOperation = DataPackageOperation.Move;
            }
            else
            {
                args.AcceptedOperation = DataPackageOperation.None;
            }
            args.Handled = true;
        }

        private async void Track_Drop(object sender, DragEventArgs args)
        {
            var target = sender as Button;
            int fileId;
            if (_userId != Service.Options.MyId || IsClosed || _mutating || target?.Tag == null
                || !TryGetDraggedFileId(args.DataView, out fileId) || !(target.Tag is int targetFileId)
                || fileId == targetFileId)
            {
                return;
            }

            int sourcePosition;
            int targetPosition;
            if (!_positionsByFileId.TryGetValue(fileId, out sourcePosition)
                || !_positionsByFileId.TryGetValue(targetFileId, out targetPosition))
            {
                return;
            }

            var afterTarget = args.GetPosition(target).Y >= target.ActualHeight / 2;
            var dropPosition = targetPosition + (afterTarget ? 1 : 0) - (sourcePosition < targetPosition ? 1 : 0);
            var afterFileId = GetDropAfterFileId(fileId, targetFileId, sourcePosition, targetPosition, afterTarget);
            args.Handled = true;
            if (dropPosition == sourcePosition) return;
            await SetPositionAsync(fileId, afterFileId);
        }

        private static bool TryGetDraggedFileId(DataPackageView data, out int fileId)
        {
            fileId = 0;
            object value;
            return data != null && data.Properties.TryGetValue(DragFileIdKey, out value)
                && value is int && (fileId = (int)value) > 0;
        }

        private int GetDropAfterFileId(int movingFileId, int targetFileId, int movingPosition, int targetPosition, bool afterTarget)
        {
            // TDLib positions the moving file after a stable file id (or at the
            // beginning for zero). Resolve the predecessor after conceptually
            // removing the dragged row so crossing over itself stays correct.
            var insertionPosition = targetPosition + (afterTarget ? 1 : 0);
            if (movingPosition < targetPosition)
            {
                insertionPosition--;
            }

            var predecessorPosition = insertionPosition - 1;
            if (predecessorPosition >= movingPosition)
            {
                predecessorPosition++;
            }
            int predecessorId;
            if (predecessorPosition < 0)
            {
                return 0;
            }

            return _fileIdsByPosition.TryGetValue(predecessorPosition, out predecessorId)
                && predecessorId != movingFileId ? predecessorId : 0;
        }

        private async Task ReloadLoadedAsync(int loadedCount)
        {
            try
            {
                while (!IsClosed && (_offset < loadedCount && (_totalCount == 0 || _offset < _totalCount)
                    || _offset == 0 && _totalCount > 0))
                {
                    var previousOffset = _offset;
                    await LoadAsync(true);
                    if (_offset <= previousOffset) break;
                }
            }
            catch (Exception ex)
            {
                if (!IsClosed)
                {
                    Status.Visibility = Visibility.Visible;
                    Status.Text = ex.Message;
                    _more.Content = Strings.Resources.Retry;
                    _more.Visibility = Visibility.Visible;
                }
                throw;
            }
        }

        private Task LoadAsync()
        {
            return LoadAsync(false);
        }

        private Task LoadAsync(bool duringMutation)
        {
            if (IsClosed || _mutating && !duringMutation) return Task.CompletedTask;
            if (_loadTask != null) return _loadTask;
            var completion = new TaskCompletionSource<bool>();
            _loadTask = completion.Task;
            CompleteLoadAsync(completion);
            return completion.Task;
        }

        private async void CompleteLoadAsync(TaskCompletionSource<bool> completion)
        {
            Exception failure = null;
            try
            {
                var result = await Request(new GetUserProfileAudios(_userId, _offset, 20)) as Audios;
                if (!IsClosed && result != null)
                {
                    var audios = result.AudiosValue ?? new List<Audio>();
                    if (_offset == 0 && _initialSeed != null)
                    {
                        var firstServerAudio = audios.Count == 0 ? null : audios[0];
                        if (firstServerAudio?.AudioValue == null || firstServerAudio.AudioValue.Id != _initialSeed.AudioValue.Id)
                        {
                            // The profile row supplied a cache snapshot. The offset-zero
                            // response owns both the contents and the server positions.
                            Reset();
                        }
                        _initialSeed = null;
                    }
                    var pageTracks = new List<Message>();
                    for (var i = 0; i < audios.Count; i++)
                    {
                        var count = _tracks.Count;
                        AddAudio(audios[i], _offset + i);
                        if (_tracks.Count > count)
                        {
                            pageTracks.Add(_tracks[_tracks.Count - 1]);
                        }
                    }
                    if (pageTracks.Count > 0 && _playbackQueueToken != Guid.Empty)
                    {
                        TLContainer.Current.Resolve<Amugram.Services.IPlaybackService>(Service.SessionId)
                            .TryAppendProfileAudioPage(_playbackQueueToken, pageTracks);
                    }
                    _offset += audios.Count;
                    _totalCount = Math.Max(0, result.TotalCount);
                    _more.Visibility = audios.Count != 0 && _offset < _totalCount ? Visibility.Visible : Visibility.Collapsed;
                    _more.Content = Strings.Additional.Resource.GetString("ProfileMusicMore");
                    Status.Visibility = Visibility.Collapsed;
                }
            }
            catch (Exception ex) { failure = ex; }
            finally
            {
                if (object.ReferenceEquals(_loadTask, completion.Task)) _loadTask = null;
            }

            // Release waiters only after publishing that this request is no longer
            // the active load. A mutation may resume inline and immediately start
            // a refresh; it must not reuse this already-completed task.
            if (failure == null) completion.TrySetResult(true);
            else completion.TrySetException(failure);
        }
    }
}
