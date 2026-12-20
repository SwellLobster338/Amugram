using System;
using Windows.UI.Xaml;
using Amugram.Controls;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class ProfileStoriesGrid : ProfileMediaGrid
    {
        private readonly long _chatId;
        private readonly bool _own;
        private bool _archive;
        private int _from;
        private int _generation;
        private readonly HashSet<int> _storyIds = new HashSet<int>();
        public ProfileStoriesGrid(IProtoService service, long chatId, bool own, bool archive = false) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText230"), false)
        {
            _chatId = chatId; _own = own; _archive = archive;
            UseDesktopStoryTemplate();
            SetEmptyState(LocaleService.Current.GetString("Additional.ProfileStoriesEmpty"));
            if (archive) Title = LocaleService.Current.GetString("Desktop.ProfileStoriesArchive");
            if (own && !archive)
            {
                Action(Symbol.Send, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText123"), async () =>
                {
                    await new CreateStoryPopup(service).ShowQueuedAsync();
                    await Task.Yield(); // Let Frame finish restoring the parent before refreshing it.
                    if (IsClosed) return;
                    _from = 0; End = false; ++_generation; Tiles.Clear(); _storyIds.Clear();
                    await LoadMoreSafelyAsync();
                });
                var start = Panel.Children.Count;
                Action(Symbol.Clock, LocaleService.Current.GetString("Desktop.ProfileStoriesArchive"),
                    async () => await new ProfileStoriesGrid(service, chatId, true, true).ShowQueuedAsync());
                Section(start, null, LocaleService.Current.GetString("Desktop.ProfileStoriesArchiveHint"));
            }
        }
        protected override async Task LoadMoreAsync()
        {
            var generation = _generation;
            var page = await Request(_archive ? (Function)new GetChatArchivedStories(_chatId, _from, 30)
                : new GetChatPostedToChatPageStories(_chatId, _from, 30)) as Stories;
            if (IsClosed || page == null) return;
            if (generation != _generation) { await LoadMoreAsync(); return; }
            foreach (var story in page.StoriesValue)
            {
                if (_storyIds.Contains(story.Id)) continue;
                var photo = story.Content as StoryContentPhoto;
                var video = story.Content as StoryContentVideo;
                Tiles.Add(new ProfileMediaTile
                {
                    Item = story, Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText249") + System.DateTimeOffset.FromUnixTimeSeconds(story.Date).LocalDateTime.ToString("g"),
                    Badge = video == null ? string.Empty : TimeSpan.FromSeconds(video.Video.Duration).ToString(@"m\:ss"),
                    Icon = story.PrivacySettings is StoryPrivacySettingsCloseFriends ? "\uEA23"
                        : story.PrivacySettings is StoryPrivacySettingsSelectedUsers ? "\uEA27"
                        : story.PrivacySettings is StoryPrivacySettingsContacts ? "\uEA26" : string.Empty,
                    DownloadPriority = 32,
                    File = photo?.Photo?.GetSmall()?.Photo ?? video?.Video?.Thumbnail?.File,
                    Webp = video?.Video?.Thumbnail?.Format is ThumbnailFormatWebp
                });
                _storyIds.Add(story.Id);
            }
            if (page.StoriesValue.Count > 0) _from = page.StoriesValue.Min(x => x.Id);
            End = page.StoriesValue.Count == 0;
        }
        private bool _editing;
        protected override MenuFlyout CreateTileMenu(ProfileMediaTile tile)
        {
            if (!_own || !(tile.Item is Story story)) return null;
            var menu = new MenuFlyout();
            if (story.CanToggleIsPostedToChatPage)
            {
                var profile = new MenuFlyoutItem { Text = Strings.Additional.Resource.GetString(story.IsPostedToChatPage ? "StoryRemoveProfile" : "StoryShowProfile") };
                profile.Click += async (sender, args) =>
                {
                    if (_editing || IsClosed) return;
                    _editing = true;
                    try
                    {
                        var posted = !story.IsPostedToChatPage;
                        await Request(new ToggleStoryIsPostedToChatPage(_chatId, story.Id, posted));
                        if (IsClosed) return;
                        story.IsPostedToChatPage = posted;
                        profile.Text = Strings.Additional.Resource.GetString(posted ? "StoryRemoveProfile" : "StoryShowProfile");
                        if (!_archive && !posted)
                        {
                            Tiles.Remove(tile);
                            _storyIds.Remove(story.Id);
                        }
                    }
                    catch (Exception ex) { if (!IsClosed) await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
                    finally { _editing = false; }
                };
                menu.Items.Add(profile);
            }
            if (story.CanBeDeleted)
            {
                var remove = new MenuFlyoutItem { Text = Strings.Resources.Delete };
                remove.Click += async (sender, args) =>
                {
                    if (_editing || IsClosed) return;
                    _editing = true;
                    try
                    {
                        if (await MessagePopup.ShowAsync(Strings.Additional.Resource.GetString("StoryDeleteConfirm"), Title,
                            Strings.Resources.Delete, Strings.Resources.Cancel) != ContentDialogResult.Primary || IsClosed) return;
                        await Request(new DeleteStory(_chatId, story.Id));
                        if (!IsClosed)
                        {
                            Tiles.Remove(tile);
                            _storyIds.Remove(story.Id);
                        }
                    }
                    catch (Exception ex) { if (!IsClosed) await MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
                    finally { _editing = false; }
                };
                menu.Items.Add(remove);
            }
            return menu.Items.Count == 0 ? null : menu;
        }

        protected override Task OpenAsync(ProfileMediaTile tile)
        {
            var story = (Story)tile.Item;
            var sequence = Tiles.Select(x => (Story)x.Item).Select(x => new StoryInfo(x.Id, x.Date, false, false)).ToList();
            return StoryPreviewWindow.ShowAsync(Service, _chatId, story.Id, sequence);
        }
    }
}
