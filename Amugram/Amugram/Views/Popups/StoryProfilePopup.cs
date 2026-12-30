using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class StoryProfilePopup : ProfileMediaGrid
    {
        private const int PageSize = 30;
        private readonly long _chatId;
        private readonly bool _own;
        private readonly string _profileTitle;
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly TextBlock _emptyState = new TextBlock
        {
            Text = Strings.Resources.NoResult,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 16,
            Margin = new Thickness(24, 20, 24, 20),
            Visibility = Visibility.Collapsed
        };
        private readonly Button _retry;
        private int _from;
        private bool _archive;
        private int _generation;
        private bool _mutating;

        public StoryProfilePopup(IProtoService service, long chatId, bool own)
            : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText248"), false)
        {
            _chatId = chatId;
            _own = own;
            _profileTitle = Title;
            UseDesktopStoryTemplate();

            if (own)
            {
                Action(Symbol.Send, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText123"), CreateStoryAsync);
            }
            _retry = Action(Symbol.Refresh, Strings.Resources.Retry, RetryAsync);
            _retry.Visibility = Visibility.Collapsed;
            Panel.Children.Add(_emptyState);
            UpdateModeLabel();
            Closed += (sender, args) => ++_generation;
        }

        private void UpdateModeLabel()
        {
            Title = _archive
                ? Amugram.Services.LocaleService.Current.GetString("Desktop.ProfileStoriesArchive")
                : _profileTitle;
        }

        private async Task CreateStoryAsync()
        {
            await new CreateStoryPopup(Service).ShowQueuedAsync();
            await Task.Yield();
            if (IsClosed) return;
            ResetStories();
            await LoadMoreSafelyAsync();
        }

        private async Task SwitchArchiveAsync()
        {
            if (IsClosed || !_own) return;
            _archive = !_archive;
            UpdateModeLabel();
            ResetStories();
            await LoadMoreSafelyAsync();
        }

        private void ResetStories()
        {
            ++_generation;
            _from = 0;
            End = false;
            _seen.Clear();
            Tiles.Clear();
            _emptyState.Visibility = Visibility.Collapsed;
            _retry.Visibility = Visibility.Collapsed;
            Status.Text = string.Empty;
            Status.Visibility = Visibility.Collapsed;
        }

        private async Task RetryAsync()
        {
            if (IsClosed) return;
            _retry.Visibility = Visibility.Collapsed;
            Status.Visibility = Visibility.Collapsed;
            await LoadMoreSafelyAsync();
        }

        protected override async Task LoadMoreAsync()
        {
            if (IsClosed || End) return;
            var generation = _generation;
            var archive = _archive;
            Status.Text = Strings.Resources.Loading;
            Status.Visibility = Visibility.Visible;
            _emptyState.Visibility = Visibility.Collapsed;
            _retry.Visibility = Visibility.Collapsed;
            try
            {
                var result = await Request(archive
                    ? (Function)new GetChatArchivedStories(_chatId, _from, PageSize)
                    : new GetChatPostedToChatPageStories(_chatId, _from, PageSize)) as Stories;
                if (IsClosed) return;
                if (generation != _generation || archive != _archive)
                {
                    _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, async () =>
                    {
                        if (!IsClosed && !Loading && !End) await LoadMoreSafelyAsync();
                    });
                    return;
                }
                if (result?.StoriesValue == null)
                    throw new InvalidOperationException(Strings.Resources.UnknownError);

                var page = result.StoriesValue
                    .Where(story => story != null && (_from == 0 || story.Id < _from))
                    .ToArray();
                if (page.Length == 0)
                {
                    // A repeated cursor must remain retryable without discarding loaded stories.
                    if (result.StoriesValue.Any(story => story != null))
                        throw new InvalidOperationException(Strings.Resources.UnknownError);
                    End = true;
                    Status.Text = string.Empty;
                    Status.Visibility = Visibility.Collapsed;
                    _emptyState.Visibility = Tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                    return;
                }

                foreach (var story in page)
                {
                    if (!_seen.Add(story.Id)) continue;
                    var photo = story.Content as StoryContentPhoto;
                    var video = story.Content as StoryContentVideo;
                    var date = DateTimeOffset.FromUnixTimeSeconds(story.Date).LocalDateTime;
                    Tiles.Add(new ProfileMediaTile
                    {
                        Item = story,
                        Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText350") + date.ToString("g"),
                        Badge = date.ToString("d"),
                        Icon = story.PrivacySettings is StoryPrivacySettingsCloseFriends ? "\uEA23"
                            : story.PrivacySettings is StoryPrivacySettingsSelectedUsers ? "\uEA27"
                            : story.PrivacySettings is StoryPrivacySettingsContacts ? "\uEA26" : string.Empty,
                        File = photo?.Photo?.GetSmall()?.Photo ?? video?.Video?.Thumbnail?.File,
                        Webp = video?.Video?.Thumbnail?.Format is ThumbnailFormatWebp
                    });
                }

                _from = page.Min(story => story.Id);
                End = false;
                Status.Text = string.Empty;
                Status.Visibility = Visibility.Collapsed;
                _emptyState.Visibility = Visibility.Collapsed;
            }
            catch
            {
                if (!IsClosed && generation == _generation && archive == _archive)
                {
                    Status.Visibility = Visibility.Visible;
                    _retry.Visibility = Visibility.Visible;
                    _emptyState.Visibility = Visibility.Collapsed;
                }
                throw;
            }
        }

        protected override MenuFlyout CreateTileMenu(ProfileMediaTile tile)
        {
            if (!_own || !(tile?.Item is Story story)) return null;

            var menu = new MenuFlyout();
            var manage = new MenuFlyoutItem
            {
                Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText351")
            };
            manage.Click += async (sender, args) =>
            {
                if (IsClosed) return;
                await new StoryManagementPopup(Service, story).ShowQueuedAsync();
                if (!IsClosed)
                {
                    ResetStories();
                    await LoadMoreSafelyAsync();
                }
            };
            menu.Items.Add(manage);

            if (story.CanToggleIsPostedToChatPage)
            {
                var profile = new MenuFlyoutItem
                {
                    Text = Amugram.Services.LocaleService.Current.GetString(story.IsPostedToChatPage
                        ? "Additional.BackportText352"
                        : "Additional.BackportText353")
                };
                profile.Click += async (sender, args) => await ToggleProfileAsync(story, tile, profile);
                menu.Items.Add(profile);
            }

            return menu;
        }

        private async Task ToggleProfileAsync(Story story, ProfileMediaTile tile, MenuFlyoutItem item)
        {
            if (!_own || _mutating || IsClosed || story == null || !story.CanToggleIsPostedToChatPage) return;
            var generation = _generation;
            var posted = !story.IsPostedToChatPage;
            _mutating = true;
            item.IsEnabled = false;
            try
            {
                var result = await Request(new ToggleStoryIsPostedToChatPage(_chatId, story.Id, posted));
                if (IsClosed || generation != _generation) return;
                if (!(result is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                story.IsPostedToChatPage = posted;
                item.Text = Amugram.Services.LocaleService.Current.GetString(posted
                    ? "Additional.BackportText352"
                    : "Additional.BackportText353");
                if (!_archive && !posted) Tiles.Remove(tile);
            }
            catch (Exception ex)
            {
                if (!IsClosed && generation == _generation)
                {
                    Status.Text = ex.Message;
                    Status.Visibility = Visibility.Visible;
                    await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK);
                }
            }
            finally
            {
                _mutating = false;
                if (!IsClosed && generation == _generation) item.IsEnabled = true;
            }
        }

        protected override async Task OpenAsync(ProfileMediaTile tile)
        {
            if (IsClosed || !(tile?.Item is Story story)) return;
            var sequence = Tiles
                .Select(item => item.Item as Story)
                .Where(item => item != null)
                .Select(item => new StoryInfo(item.Id, item.Date, false, false))
                .ToList();
            try
            {
                await StoryPreviewWindow.ShowAsync(Service, _chatId, story.Id, sequence);
            }
            catch (Exception ex)
            {
                if (!IsClosed)
                {
                    Status.Text = ex.Message;
                    Status.Visibility = Visibility.Visible;
                    await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK);
                }
            }
        }
    }
    public sealed class StoryAlbumsPopup : ModernFeaturePopup
    {
        private readonly long _chatId;
        private readonly bool _own;
        private readonly bool _canEdit;
        private readonly Windows.UI.Xaml.Controls.Button _create;
        private readonly Windows.UI.Xaml.Controls.Button _retry;
        private readonly System.Collections.Generic.List<Windows.UI.Xaml.Controls.Button> _albumButtons = new System.Collections.Generic.List<Windows.UI.Xaml.Controls.Button>();
        private bool _loading;
        private int _generation;

        public StoryAlbumsPopup(IProtoService service, long chatId, bool own, bool canEdit)
            : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText248"))
        {
            _chatId = chatId;
            _own = own;
            _canEdit = canEdit;
            Action(Symbol.Pictures, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText230"), async () =>
                await new ProfileStoriesGrid(Service, _chatId, _own).ShowQueuedAsync());
            _create = _canEdit ? Action(Symbol.Add, Strings.Resources.Create + " " + Strings.Resources.Folder, CreateAlbumAsync) : null;
            _retry = Action(Symbol.Refresh, Strings.Resources.Retry, LoadAlbumsAsync);
            _retry.Visibility = Visibility.Collapsed;
            Opened += async (sender, args) =>
            {
                Amugram.Common.MediaTrace.WriteImmediate("stories.albums.opened", "event=begin");
                await LoadAlbumsAsync();
                Amugram.Common.MediaTrace.WriteImmediate("stories.albums.opened", "event=complete");
            };
            Closed += (sender, args) => ++_generation;
        }

        private async Task LoadAlbumsAsync()
        {
            if (_loading || IsClosed) return;
            _loading = true;
            Amugram.Common.MediaTrace.WriteImmediate("stories.albums.load.begin", "own=" + _own + ",canEdit=" + _canEdit);
            var generation = ++_generation;
            Status.Visibility = Visibility.Visible;
            Status.Text = Strings.Resources.Loading;
            _retry.Visibility = Visibility.Collapsed;
            foreach (var button in _albumButtons) Panel.Children.Remove(button);
            _albumButtons.Clear();

            try
            {
                var result = await Request(new GetChatStoryAlbums(_chatId)) as StoryAlbums;
                if (IsClosed || generation != _generation) return;
                var albums = result == null ? null : result.Albums;
                Amugram.Common.MediaTrace.Write("stories.albums.load.complete", "count=" + (albums?.Count ?? 0));
                if (albums != null)
                {
                    foreach (var album in albums)
                    {
                        if (album == null) continue;
                        var button = Action(Symbol.Pictures, album.Name ?? Strings.Resources.Folder, async () =>
                            await new StoryAlbumStoriesPopup(Service, _chatId, album, _canEdit).ShowQueuedAsync());
                        if (_canEdit) AddAlbumMenu(button, album);
                        _albumButtons.Add(button);
                        var target = _create ?? _retry;
                        Panel.Children.Remove(button);
                        Panel.Children.Insert(Panel.Children.IndexOf(target), button);
                    }
                }
                var count = albums == null ? 0 : albums.Count;
                Status.Text = count == 0 ? Strings.Resources.NoResult : string.Empty;
                Status.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                Amugram.Common.MediaTrace.Write("stories.albums.load.failed", "error=" + ex.GetType().Name + ",message=" + ex.Message);
                if (!IsClosed && generation == _generation)
                {
                    Status.Text = ex.Message;
                    Status.Visibility = Visibility.Visible;
                    _retry.Visibility = Visibility.Visible;
                }
            }
            finally { _loading = false; }
        }

        private async Task CreateAlbumAsync()
        {
            if (IsClosed || !_canEdit) return;
            var generation = _generation;
            var name = new Windows.UI.Xaml.Controls.TextBox
            {
                Header = Strings.Resources.EnterListName,
                PlaceholderText = Strings.Resources.Folder,
                MaxLength = 12,
                Margin = new Thickness(12, 12, 12, 0)
            };
            var dialog = new Amugram.Controls.ContentPopup
            {
                Title = Strings.Resources.Create + " " + Strings.Resources.Folder,
                PrimaryButtonText = Strings.Resources.Create,
                SecondaryButtonText = Strings.Resources.Cancel,
                IsPrimaryButtonEnabled = false,
                Content = name
            };
            name.TextChanged += (sender, args) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(name.Text);
            if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary || IsClosed || generation != _generation || !_canEdit) return;
            var albumName = (name.Text ?? string.Empty).Trim();
            if (albumName.Length == 0) return;
            var album = await Request(new CreateStoryAlbum(_chatId, albumName, new int[0])) as StoryAlbum;
            if (IsClosed || generation != _generation || !_canEdit) return;
            if (album == null) throw new InvalidOperationException(Strings.Resources.UnknownError);
            Status.Visibility = Visibility.Collapsed;
            var button = Action(Symbol.Pictures, album.Name ?? albumName, async () =>
                await new StoryAlbumStoriesPopup(Service, _chatId, album, _canEdit).ShowQueuedAsync());
            AddAlbumMenu(button, album);
            _albumButtons.Add(button);
            var target = _create ?? _retry;
            Panel.Children.Remove(button);
            Panel.Children.Insert(Panel.Children.IndexOf(target), button);
        }

        private void AddAlbumMenu(Button button, StoryAlbum album)
        {
            var menu = new MenuFlyout();
            var rename = new MenuFlyoutItem { Text = Strings.Resources.EditName };
            rename.Click += async (sender, args) =>
            {
                try { await RenameAlbumAsync(album, button); }
                catch (Exception ex) { if (!IsClosed) await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
            };
            menu.Items.Add(rename);
            var delete = new MenuFlyoutItem { Text = Strings.Resources.Delete };
            delete.Click += async (sender, args) =>
            {
                if (!_canEdit || IsClosed) return;
                var generation = _generation;
                var confirm = new Amugram.Controls.ContentPopup
                {
                    Title = Strings.Resources.Delete,
                    Content = new TextBlock { Text = album.Name, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12) },
                    PrimaryButtonText = Strings.Resources.Delete,
                    SecondaryButtonText = Strings.Resources.Cancel
                };
                if (await confirm.ShowQueuedAsync() != ContentDialogResult.Primary || IsClosed || generation != _generation) return;
                button.IsEnabled = false;
                try
                {
                    var result = await Request(new DeleteStoryAlbum(_chatId, album.Id));
                    if (!(result is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                    if (IsClosed || generation != _generation) return;
                    Panel.Children.Remove(button);
                    _albumButtons.Remove(button);
                }
                catch (Exception ex)
                {
                    if (!IsClosed && generation == _generation)
                        await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK);
                }
                finally { button.IsEnabled = true; }
            };
            menu.Items.Add(delete);
            button.ContextFlyout = menu;
        }

        private async Task RenameAlbumAsync(StoryAlbum album, Button button)
        {
            if (!_canEdit || IsClosed || album == null || button == null) return;
            var generation = _generation;
            var name = new Windows.UI.Xaml.Controls.TextBox
            {
                Header = Strings.Resources.EditName,
                Text = album.Name ?? string.Empty,
                MaxLength = 12,
                Margin = new Thickness(12, 12, 12, 0)
            };
            var dialog = new Amugram.Controls.ContentPopup
            {
                Title = Strings.Resources.EditName,
                PrimaryButtonText = Strings.Resources.Save,
                SecondaryButtonText = Strings.Resources.Cancel,
                IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(name.Text),
                Content = name
            };
            name.TextChanged += (sender, args) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(name.Text);
            if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary || IsClosed || generation != _generation || !_canEdit) return;
            var albumName = (name.Text ?? string.Empty).Trim();
            if (albumName.Length == 0 || string.Equals(albumName, album.Name, StringComparison.Ordinal)) return;
            var result = await Request(new SetStoryAlbumName(_chatId, album.Id, albumName));
            if (IsClosed || generation != _generation || !_canEdit) return;
            if (!(result is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
            album.Name = albumName;
            button.Content = new TextBlock { Text = albumName, TextWrapping = TextWrapping.Wrap, FontFamily = TextFont };
        }
    }

    internal sealed class StoryAlbumStoriesPopup : ModernFeaturePopup
    {
        private const int PageSize = 30;
        private readonly long _chatId;
        private readonly StoryAlbum _album;
        private readonly bool _canEdit;
        private readonly Windows.UI.Xaml.Controls.Button _more;
        private readonly Windows.UI.Xaml.Controls.Button _add;
        private readonly System.Collections.Generic.List<Story> _stories = new System.Collections.Generic.List<Story>();
        private readonly System.Collections.Generic.List<FrameworkElement> _storyRows = new System.Collections.Generic.List<FrameworkElement>();
        private readonly System.Collections.Generic.HashSet<int> _storyIds = new System.Collections.Generic.HashSet<int>();
        private int _fromStoryId;
        private int _generation;
        private bool _loading;
        private bool _end;
        private bool _mutating;
        private bool _initialized;

        internal StoryAlbumStoriesPopup(IProtoService service, long chatId, StoryAlbum album, bool canEdit)
            : base(service, album?.Name ?? Strings.Resources.Folder)
        {
            _chatId = chatId;
            _album = album;
            _canEdit = canEdit;
            _add = _canEdit ? Action(Symbol.Add, Strings.Resources.Add, AddStoriesAsync) : null;
            _more = Action(Symbol.More, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText349"), LoadMoreAsync);
            _more.Visibility = Visibility.Collapsed;
            Opened += async (sender, args) =>
            {
                if (_initialized) return;
                _initialized = true;
                await LoadMoreAsync();
            };
            Closed += (sender, args) => ++_generation;
        }

        private async Task AddStoriesAsync()
        {
            if (!_canEdit || IsClosed) return;
            var picker = new StoryAlbumAddStoriesPopup(Service, _chatId, _album);
            await picker.ShowQueuedAsync();
            if (!IsClosed && picker.AddedStories)
            {
                ResetStories();
                await LoadMoreAsync();
            }
        }

        private void ResetStories()
        {
            ++_generation;
            _stories.Clear();
            _storyIds.Clear();
            _storyRows.Clear();
            _fromStoryId = 0;
            _end = false;
            foreach (var row in Panel.Children.OfType<FrameworkElement>().Where(x => x != Status && x != _more && x != _add).ToArray())
                Panel.Children.Remove(row);
            _more.Visibility = Visibility.Visible;
            _more.Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText349");
        }

        private async Task LoadMoreAsync()
        {
            if (_loading || _end || IsClosed || _album == null) return;
            _loading = true;
            var generation = ++_generation;
            Status.Visibility = Visibility.Visible;
            Status.Text = Strings.Resources.Loading;
            _more.IsEnabled = false;
            try
            {
                var result = await Request(new GetStoryAlbumStories(_chatId, _album.Id, _fromStoryId, PageSize)) as Stories;
                if (IsClosed || generation != _generation) return;
                var page = result?.StoriesValue;
                var valid = page == null ? new Story[0] : page.Where(x => x != null).ToArray();
                if (valid.Length == 0)
                {
                    _end = true;
                    _more.Visibility = Visibility.Collapsed;
                    Status.Text = _stories.Count == 0 ? Strings.Resources.NoResult : string.Empty;
                    Status.Visibility = _stories.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                    UpdateReorderControls();
                    return;
                }
                foreach (var story in valid)
                {
                    if (!_storyIds.Add(story.Id)) continue;
                    _stories.Add(story);
                    AddStoryRow(story);
                }
                _fromStoryId = valid.Min(x => x.Id);
                Status.Text = string.Empty;
                Status.Visibility = Visibility.Collapsed;
                _more.Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText349");
                _more.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                if (!IsClosed && generation == _generation)
                {
                    Status.Text = ex.Message;
                    Status.Visibility = Visibility.Visible;
                    _more.Content = Strings.Resources.Retry;
                    _more.Visibility = Visibility.Visible;
                }
            }
            finally
            {
                _loading = false;
                if (!IsClosed) _more.IsEnabled = !_end;
            }
        }

        private void AddStoryRow(Story story)
        {
            var row = new Amugram.Controls.MobileStackPanel { ItemSpacing = 4 };
            var preview = new Button
            {
                Content = ActionContent(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText350")
                    + DateTimeOffset.FromUnixTimeSeconds(story.Date).LocalDateTime.ToString("g"), Symbol.Pictures),
                MinHeight = 48,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            preview.Click += async (sender, args) =>
            {
                try
                {
                    var sequence = _stories.Select(x => new StoryInfo(x.Id, x.Date, false, false)).ToList();
                    await StoryPreviewWindow.ShowAsync(Service, _chatId, story.Id, sequence);
                }
                catch (Exception ex) { if (!IsClosed) await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
            };
            row.Children.Add(preview);
            if (_canEdit)
            {
                var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                var remove = new Button { Content = Strings.Resources.FilterRemoveFrom, MinHeight = 48 };
                remove.Click += async (sender, args) =>
                {
                    try { await RemoveStoryAsync(story); }
                    catch (Exception ex) { if (!IsClosed) await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
                };
                controls.Children.Add(remove);
                var index = _stories.IndexOf(story);
                var up = new Button { Content = "↑", MinWidth = 56, MinHeight = 48, Visibility = _end && index > 0 ? Visibility.Visible : Visibility.Collapsed };
                up.Click += async (sender, args) =>
                {
                    try { await MoveStoryAsync(story, -1); }
                    catch (Exception ex) { if (!IsClosed) await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
                };
                controls.Children.Add(up);
                var down = new Button { Content = "↓", MinWidth = 56, MinHeight = 48, Visibility = _end && index >= 0 && index < _stories.Count - 1 ? Visibility.Visible : Visibility.Collapsed };
                down.Click += async (sender, args) =>
                {
                    try { await MoveStoryAsync(story, 1); }
                    catch (Exception ex) { if (!IsClosed) await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
                };
                controls.Children.Add(down);
                row.Children.Add(controls);
            }
            _storyRows.Add(row);
            var target = _more;
            Panel.Children.Insert(Panel.Children.IndexOf(target), row);
        }

        private void UpdateReorderControls()
        {
            if (!_end || !_canEdit) return;
            for (var i = 0; i < _storyRows.Count; i++)
            {
                var row = _storyRows[i] as StackPanel;
                var controls = row?.Children.OfType<StackPanel>().LastOrDefault();
                if (controls == null || controls.Children.Count < 3) continue;
                var up = controls.Children[1] as Button;
                var down = controls.Children[2] as Button;
                if (up != null) up.Visibility = i > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (down != null) down.Visibility = i < _storyRows.Count - 1 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private async Task RemoveStoryAsync(Story story)
        {
            if (!_canEdit || _mutating || IsClosed || story == null || !_storyIds.Contains(story.Id)) return;
            var generation = _generation;
            if (await MessagePopup.ShowAsync(Strings.Resources.FilterRemoveFrom + " — " + Title + "?", Title,
                Strings.Resources.FilterRemoveFrom, Strings.Resources.Cancel) != ContentDialogResult.Primary
                || IsClosed || generation != _generation || !_canEdit || _mutating || !_storyIds.Contains(story.Id)) return;
            _mutating = true;
            try
            {
                var result = await Request(new RemoveStoryAlbumStories(_chatId, _album.Id, new[] { story.Id }));
                if (IsClosed || generation != _generation || !_canEdit) return;
                if (!(result is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                var index = _stories.IndexOf(story);
                if (index >= 0)
                {
                    _stories.RemoveAt(index);
                    _storyIds.Remove(story.Id);
                    var row = _storyRows[index];
                    _storyRows.RemoveAt(index);
                    Panel.Children.Remove(row);
                    UpdateReorderControls();
                    if (_stories.Count == 0 && _end)
                    {
                        Status.Text = Strings.Resources.NoResult;
                        Status.Visibility = Visibility.Visible;
                    }
                }
            }
            finally { _mutating = false; }
        }

        private async Task MoveStoryAsync(Story story, int delta)
        {
            if (!_canEdit || _mutating || IsClosed || !_end || story == null) return;
            var index = _stories.IndexOf(story);
            var target = index + delta;
            if (index < 0 || target < 0 || target >= _stories.Count) return;
            var reordered = _stories.ToList();
            var moving = reordered[index];
            reordered.RemoveAt(index);
            reordered.Insert(target, moving);
            var generation = _generation;
            _mutating = true;
            try
            {
                var result = await Request(new ReorderStoryAlbumStories(_chatId, _album.Id, reordered.Select(x => x.Id).ToArray()));
                if (IsClosed || generation != _generation || !_canEdit) return;
                if (!(result is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                _stories.Clear();
                _stories.AddRange(reordered);
                RebuildStoryRows();
            }
            finally { _mutating = false; }
        }

        private void RebuildStoryRows()
        {
            foreach (var row in _storyRows) Panel.Children.Remove(row);
            _storyRows.Clear();
            foreach (var story in _stories) AddStoryRow(story);
            UpdateReorderControls();
        }
    }

    internal sealed class StoryAlbumAddStoriesPopup : ModernFeaturePopup
    {
        private const int PageSize = 30;
        private readonly long _chatId;
        private readonly int _albumId;
        private readonly Windows.UI.Xaml.Controls.Button _more;
        private readonly Windows.UI.Xaml.Controls.Button _add;
        private readonly System.Collections.Generic.HashSet<int> _seen = new System.Collections.Generic.HashSet<int>();
        private readonly System.Collections.Generic.HashSet<int> _selected = new System.Collections.Generic.HashSet<int>();
        private int _fromStoryId;
        private int _generation;
        private bool _archive;
        private bool _loading;
        private bool _end;
        private int _candidateCount;
        internal bool AddedStories { get; private set; }

        internal StoryAlbumAddStoriesPopup(IProtoService service, long chatId, StoryAlbum album)
            : base(service, Strings.Resources.Add + " " + (album?.Name ?? Strings.Resources.Folder))
        {
            _chatId = chatId;
            _albumId = album?.Id ?? 0;
            _more = Action(Symbol.More, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText349"), LoadMoreAsync);
            _add = Action(Symbol.Add, Strings.Resources.Add, AddSelectedAsync);
            _add.Visibility = Visibility.Collapsed;
            _more.Visibility = Visibility.Collapsed;
            Opened += async (sender, args) => await LoadMoreAsync();
            Closed += (sender, args) => ++_generation;
        }

        private async Task LoadMoreAsync()
        {
            if (_loading || _end || IsClosed) return;
            _loading = true;
            var generation = ++_generation;
            Status.Visibility = Visibility.Visible;
            Status.Text = Strings.Resources.Loading;
            _more.IsEnabled = false;
            var switchToArchive = false;
            try
            {
                var result = await Request(_archive
                    ? (Function)new GetChatArchivedStories(_chatId, _fromStoryId, PageSize)
                    : new GetChatPostedToChatPageStories(_chatId, _fromStoryId, PageSize)) as Stories;
                if (IsClosed || generation != _generation) return;
                var page = result?.StoriesValue;
                var valid = page == null ? new Story[0] : page.Where(x => x != null).ToArray();
                if (valid.Length == 0)
                {
                    if (!_archive)
                    {
                        _archive = true;
                        _fromStoryId = 0;
                        switchToArchive = true;
                    }
                    else
                    {
                        _end = true;
                        _more.Visibility = Visibility.Collapsed;
                        Status.Text = _candidateCount == 0 ? Strings.Resources.NoResult : string.Empty;
                        Status.Visibility = _candidateCount == 0 ? Visibility.Visible : Visibility.Collapsed;
                    }
                    return;
                }
                foreach (var story in valid)
                {
                    if (!_seen.Add(story.Id) || !story.CanBeAddedToAlbum || story.AlbumIds != null && story.AlbumIds.Contains(_albumId)) continue;
                    _candidateCount++;
                    var check = new CheckBox
                    {
                        Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText350")
                            + DateTimeOffset.FromUnixTimeSeconds(story.Date).LocalDateTime.ToString("g"),
                        MinHeight = 48,
                        Tag = story.Id,
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    };
                    check.Checked += (sender, args) => { _selected.Add(story.Id); UpdateSelection(); };
                    check.Unchecked += (sender, args) => { _selected.Remove(story.Id); UpdateSelection(); };
                    var target = _more;
                    Panel.Children.Insert(Panel.Children.IndexOf(target), check);
                }
                _fromStoryId = valid.Min(x => x.Id);
                Status.Text = string.Empty;
                Status.Visibility = Visibility.Collapsed;
                _more.Visibility = Visibility.Visible;
                _more.Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText349");
            }
            catch (Exception ex)
            {
                if (!IsClosed && generation == _generation)
                {
                    Status.Text = ex.Message;
                    Status.Visibility = Visibility.Visible;
                    _more.Content = Strings.Resources.Retry;
                    _more.Visibility = Visibility.Visible;
                }
            }
            finally
            {
                _loading = false;
                if (!IsClosed) _more.IsEnabled = !_end;
                if (switchToArchive && !IsClosed && generation == _generation) await LoadMoreAsync();
            }
        }

        private void UpdateSelection()
        {
            _add.Visibility = _selected.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _add.Content = ActionContent(Strings.Resources.Add + " (" + _selected.Count + ")", Symbol.Add);
        }

        private async Task AddSelectedAsync()
        {
            if (IsClosed || _selected.Count == 0) return;
            var generation = _generation;
            var result = await Request(new AddStoryAlbumStories(_chatId, _albumId, _selected.ToArray()));
            if (IsClosed || generation != _generation) return;
            if (!(result is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
            AddedStories = true;
            Hide();
        }
    }
}
