using System;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media.Imaging;
using Windows.Media.Editing;
using Windows.Media.Core;
using Windows.Media;
using System.Threading;
using System.Threading.Tasks;

namespace Amugram.Views.Popups
{
    public sealed class StoryManagementPopup : ModernFeaturePopup
    {
        public StoryManagementPopup(IProtoService service, Story story) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText340"))
        {
            var section = Panel.Children.Count;
            if (story.CanBeEdited)
            {
                var caption = new FormattedTextBox
                {
                    PlaceholderText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText143"),
                    TextWrapping = Windows.UI.Xaml.TextWrapping.Wrap,
                    MinHeight = 64
                };
                if (story.Caption != null) caption.SetText(story.Caption);
                Panel.Children.Add(caption);
                Action(Symbol.Save, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText341"), async () =>
                {
                    var value = caption.GetFormattedText();
                    var limit = await Request(new GetOption("story_caption_length_max")) as OptionValueInteger;
                    if (limit == null || value.Text.Length > limit.Value)
                        throw new InvalidOperationException(Strings.Resources.UnknownError);
                    var entities = await Request(new GetOption("can_use_text_entities_in_story_caption")) as OptionValueBoolean;
                    if (entities?.Value != true) value = ModernMessageHelper.Text(value.Text);
                    var result = await Request(new EditStory(story.PosterChatId, story.Id, null, null, value));
                    if (!(result is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                    Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
                });
                if (story.Content is StoryContentVideo)
                    Action(Symbol.Pictures, Strings.Resources.ChooseCover, async () =>
                        await new StoryCoverEditor(service, story).ShowQueuedAsync());
            }
            if (Panel.Children.Count > section) { Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText143")); section = Panel.Children.Count; }
            if (story.CanSetPrivacySettings)
            {
                var privacy = new ComboBox { Items = { Amugram.Services.LocaleService.Current.GetString("Additional.BackportText145"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText049"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText146"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText342") }, SelectedIndex = story.PrivacySettings is StoryPrivacySettingsEveryone ? 0 : story.PrivacySettings is StoryPrivacySettingsContacts ? 1 : story.PrivacySettings is StoryPrivacySettingsCloseFriends ? 2 : 3 };
                Panel.Children.Add(privacy);
                var everyoneExcept = (story.PrivacySettings as StoryPrivacySettingsEveryone)?.ExceptUserIds?.ToArray() ?? new long[0];
                var contactsExcept = (story.PrivacySettings as StoryPrivacySettingsContacts)?.ExceptUserIds?.ToArray() ?? new long[0];
                var exclude = Action(Symbol.People, Amugram.Services.LocaleService.Current.GetString("Desktop.StoryPrivacyAlertExcludedContactsTitle"), async () =>
                {
                    var everyone = privacy.SelectedIndex == 0;
                    var existing = everyone ? everyoneExcept : contactsExcept;
                    foreach (var id in existing)
                    {
                        var result = await service.SendAsync(new CreatePrivateChat(id, true));
                        if (!(result is Chat)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                    }
                    var chats = await SharePopup.PickChatsAsync(Amugram.Services.LocaleService.Current.GetString("Desktop.StoryPrivacyAlertExcludedContactsTitle"), existing);
                    if (chats == null) return;
                    var ids = chats.Select(chat => service.GetUser(chat)).Where(user => user != null && !service.IsSavedMessages(user)).Select(user => user.Id).Distinct().ToArray();
                    if (everyone) everyoneExcept = ids; else contactsExcept = ids;
                });
                void UpdateExceptionsVisibility() => exclude.Visibility = privacy.SelectedIndex < 2 ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;
                privacy.SelectionChanged += (sender, args) => UpdateExceptionsVisibility();
                UpdateExceptionsVisibility();
                Action(Symbol.Save, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText343"), async () =>
                {
                    if (privacy.SelectedIndex == 3)
                    {
                        var existing = (story.PrivacySettings as StoryPrivacySettingsSelectedUsers)?.UserIds?.ToArray() ?? new long[0];
                        foreach (var id in existing)
                        {
                            var result = await service.SendAsync(new CreatePrivateChat(id, true));
                            if (!(result is Chat)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                        }
                        var chats = await SharePopup.PickChatsAsync(Amugram.Services.LocaleService.Current.GetString("Desktop.StoryPrivacyAlertSelectContactsTitle"), existing);
                        if (chats == null) return;
                        var ids = chats.Select(chat => service.GetUser(chat)).Where(user => user != null && !service.IsSavedMessages(user)).Select(user => user.Id).Distinct().ToArray();
                        if (ids.Length == 0) return;
                        await Request(new SetStoryPrivacySettings(story.Id, new StoryPrivacySettingsSelectedUsers(ids)));
                        Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
                        return;
                    }
                    StoryPrivacySettings selected = story.PrivacySettings;
                    if (privacy.SelectedIndex == 0) selected = new StoryPrivacySettingsEveryone(everyoneExcept);
                    if (privacy.SelectedIndex == 1) selected = new StoryPrivacySettingsContacts(contactsExcept);
                    if (privacy.SelectedIndex == 2) selected = new StoryPrivacySettingsCloseFriends();
                    await Request(new SetStoryPrivacySettings(story.Id, selected)); Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
                });
            }
            if (Panel.Children.Count > section) { Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText344")); section = Panel.Children.Count; }
            if (story.CanBeDeleted)
            {
                var delete = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText345") }; Panel.Children.Add(delete);
                Action(Symbol.Delete, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText266"), async () =>
                {
                    if (delete.IsChecked != true) return;
                    await Request(new DeleteStory(story.PosterChatId, story.Id)); Hide();
                });
            }
            if (Panel.Children.Count > section) Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText346"));
        }
    }

    internal sealed class StoryCoverEditor : ModernFeaturePopup
    {
        private readonly Story _story;
        private readonly Image _preview = new Image { Width = 144, Height = 256, Stretch = Windows.UI.Xaml.Media.Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly Slider _position = new Slider { MinWidth = 160, Margin = new Thickness(12) };
        private readonly TextBlock _time = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
        private readonly DispatcherTimer _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        private readonly SemaphoreSlim _frames = new SemaphoreSlim(1);
        private MediaComposition _composition;
        private int _version;
        private bool _ready;
        private bool _loading;
        private Button _retry;
        private Button _save;

        internal StoryCoverEditor(IProtoService service, Story story) : base(service, Strings.Resources.ChooseCover)
        {
            _story = story;
            Panel.Children.Add(_preview);
            Panel.Children.Add(_time);
            Panel.Children.Add(_position);
            _position.IsEnabled = false;
            _save = Action(Symbol.Save, Strings.Resources.Save, async () =>
            {
                if (!_ready || IsClosed) return;
                var result = await Request(new EditStoryCover(story.PosterChatId, story.Id, _position.Value));
                if (!(result is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                Hide();
            });
            _save.IsEnabled = false;
            _retry = Action(Symbol.Refresh, Strings.Resources.Retry, LoadAsync);
            _retry.Visibility = Visibility.Collapsed;
            _position.ValueChanged += (sender, args) =>
            {
                _time.Text = TimeSpan.FromSeconds(args.NewValue).ToString(@"mm\:ss\.f");
                ++_version;
                if (_ready) { _debounce.Stop(); _debounce.Start(); }
            };
            _debounce.Tick += async (sender, args) =>
            {
                _debounce.Stop();
                await PreviewAsync();
            };
            Closed += (sender, args) => { ++_version; _debounce.Stop(); };
            Opened += async (sender, args) => await LoadAsync();
        }

        private async Task LoadAsync()
        {
            if (_loading || _ready || IsClosed) return;
            _loading = true;
            _retry.Visibility = Visibility.Collapsed;
            Status.Text = Strings.Resources.Loading;
            Status.Visibility = Visibility.Visible;
            try
            {
                    var video = (_story.Content as StoryContentVideo)?.Video;
                    if (video?.Video == null || video.Duration <= 0) throw new InvalidOperationException(Strings.Resources.UnknownError);
                    var file = video.Video;
                    if (file.Local?.IsDownloadingCompleted != true)
                        file = await Request(new DownloadFile(file.Id, 16, 0, 0, true)) as File;
                    if (IsClosed) return;
                    if (file?.Local?.IsDownloadingCompleted != true) throw new InvalidOperationException(Strings.Resources.UnknownError);
                    var storage = await Service.GetFileAsync(file);
                    if (IsClosed) return;
                    if (storage == null) throw new InvalidOperationException(Strings.Resources.UnknownError);
                    var clip = await MediaClip.CreateFromFileAsync(storage);
                    if (IsClosed) return;
                    _composition = new MediaComposition();
                    _composition.Clips.Add(clip);
                    _position.Maximum = Math.Max(0, Math.Min(video.Duration, clip.OriginalDuration.TotalSeconds) - 0.05);
                    _position.StepFrequency = 0.1;
                    _position.Value = Math.Min(_position.Maximum, Math.Max(0, video.CoverFrameTimestamp));
                    _time.Text = TimeSpan.FromSeconds(_position.Value).ToString(@"mm\:ss\.f");
                    _ready = true;
                    _position.IsEnabled = _save.IsEnabled = true;
                    Status.Visibility = Visibility.Collapsed;
                    await PreviewAsync();
            }
            catch (Exception ex)
            {
                if (!IsClosed) { Status.Text = ex.Message; Status.Visibility = Visibility.Visible; _retry.Visibility = Visibility.Visible; }
            }
            finally { _loading = false; }
        }

        private async Task PreviewAsync()
        {
            var version = _version;
            await _frames.WaitAsync();
            try
            {
                if (IsClosed || version != _version || _composition == null) return;
                using (var frame = await _composition.GetThumbnailAsync(TimeSpan.FromSeconds(_position.Value), 144, 256, VideoFramePrecision.NearestFrame))
                {
                    if (IsClosed || version != _version) return;
                    var bitmap = new BitmapImage();
                    await bitmap.SetSourceAsync(frame);
                    if (!IsClosed && version == _version) _preview.Source = bitmap;
                }
            }
            catch (Exception ex) { if (!IsClosed && version == _version) { Status.Text = ex.Message; Status.Visibility = Visibility.Visible; } }
            finally { _frames.Release(); }
        }
    }
}
