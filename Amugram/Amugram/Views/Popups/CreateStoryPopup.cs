using System;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices.WindowsRuntime;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.ViewManagement;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Media.Effects;
using Windows.Media.MediaProperties;
using Microsoft.Graphics.Canvas;
using System.Numerics;

namespace Amugram.Views.Popups
{
    public sealed class CreateStoryPopup : ModernFeaturePopup
    {
        // TDLib requires photo stories to be 1080x1920 and video stories to be 720x1280.
        // Keep the editor preview small for Lumia, and render to the server's required size only
        // when the user publishes.
        private const int StoryPhotoWidth = 1080;
        private const int StoryPhotoHeight = 1920;
        private const int StoryVideoWidth = 720;
        private const int StoryVideoHeight = 1280;
        private const double StoryVideoMaximumDurationSeconds = 59;
        private const int StoryTimelineThumbnailCount = 5;
        public override bool HasOwnHeader => true;
        private StorageFile _file;
        private StorageFile _sourceFile;
        private Amugram.Controls.DesktopImageCropperState _photoCropState;
        private StorageFile _music;
        private Amugram.Controls.DesktopPaintTabs _paintTabs;
        private Amugram.Controls.DesktopEditorHistory _editorHistory;
        private Button _undoButton, _redoButton;
        private readonly Grid _preview = new Grid { MaxWidth = 288, Height = 512, Background = new SolidColorBrush(Windows.UI.Colors.Black) };
        private readonly Image _image = new Image { Stretch = Stretch.UniformToFill };
        private readonly StackPanel _trimPanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(12, 4, 12, 8) };
        private readonly Grid _trimFrames = new Grid { Height = 48 };
        private readonly Amugram.Controls.VideoRangeSlider _trimSlider = new Amugram.Controls.VideoRangeSlider { Height = 48, MinHeight = 48, VerticalAlignment = VerticalAlignment.Stretch };
        private readonly TextBlock _trimRangeLabel = new TextBlock { FontSize = 14, Foreground = new SolidColorBrush(Windows.UI.Colors.White), Margin = new Thickness(2, 0, 2, 4) };
        private readonly TextBlock _trimHint = new TextBlock { FontSize = 12, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 170, 170, 170)), Margin = new Thickness(2, 4, 2, 0), TextWrapping = Windows.UI.Xaml.TextWrapping.Wrap };
        private readonly List<Image> _trimImages = new List<Image>();
        private readonly HashSet<StorageFile> _temporaryMediaFiles = new HashSet<StorageFile>();
        private readonly SemaphoreSlim _timelineLoadGate = new SemaphoreSlim(1, 1);
        private readonly Amugram.Controls.DesktopMedia.PencilCanvas _ink = new Amugram.Controls.DesktopMedia.PencilCanvas { IsHitTestVisible = false };
        private readonly Amugram.Controls.DesktopPaintEntityLayer _entities = new Amugram.Controls.DesktopPaintEntityLayer { Width = 288, Height = 512 };
        private bool _publishing;
        private bool _postStoryStarted;
        private bool _postStorySucceeded;
        private Amugram.Views.Desktop.DesktopPostStoryPopup _postOptions;
        private System.Threading.CancellationTokenSource _renderCancellation;
        private Button _publishButton;
        private Grid _editorViewport;
        private Border _editorFooter;
        private InputPane _editorInputPane;
        private TimeSpan _videoDuration;
        private int _mediaSelectionVersion;
        private double _preparedCoverFrameTimestamp;
        public CreateStoryPopup(IProtoService service, string initialCaption = "", string initialLink = "") : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText123"))
        {
            var section = Panel.Children.Count;
            var fileLabel = new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText124"), TextWrapping = Windows.UI.Xaml.TextWrapping.Wrap };
            Panel.Children.Add(fileLabel);
            _preview.Children.Add(_image); _preview.Children.Add(_ink); _preview.Children.Add(_entities);
            Panel.Children.Add(_preview);

            Opened += (s, e) => AttachEditorInputPane();
            Closed += (s, e) => CloseEditor();
            Closed += (s, e) => DetachEditorInputPane();
            Action(Symbol.Pictures, LocaleService.Current.GetString("Additional.BackportText125"), PickMediaAsync);
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText126")); section = Panel.Children.Count;
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText136")); section = Panel.Children.Count;
            var musicLabel = new TextBlock { TextWrapping = TextWrapping.Wrap }; Panel.Children.Add(musicLabel);
            Action(Symbol.MusicInfo, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText137"), async () =>
            {
                var picker = new FileOpenPicker(); foreach (var ext in new[] { ".mp3", ".m4a", ".wav" }) picker.FileTypeFilter.Add(ext);
                var music = await picker.PickSingleFileAsync(); if (music != null && !IsClosed) { _music = music; musicLabel.Text = music.Name; }
            });
            Action(Symbol.Clear, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText138"), () => { _music = null; musicLabel.Text = ""; return Task.CompletedTask; });
            var mute = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText141") }; Panel.Children.Add(mute);
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText142")); section = Panel.Children.Count;
            var caption = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText143"), initialCaption ?? "", true);
            var privacy = new ComboBox { Items = { Amugram.Services.LocaleService.Current.GetString("Additional.BackportText144"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText145"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText146") }, SelectedIndex = 0, Style = Application.Current.Resources["PlainComboBoxStyle"] as Style };
            Panel.Children.Add(new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText147") }); Panel.Children.Add(privacy);
            var profile = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText148") }; Panel.Children.Add(profile);
            var link = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText149"), initialLink ?? "");
            var reaction = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText150") }; Panel.Children.Add(reaction);
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText151"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText152"));
            var publish = Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText153"), async () =>
            {
                if (_publishing) return;
                if (_file == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText154"));
                _publishing = true; IsHitTestVisible = false;
                try
                {
                var areas = MakeAreas(link.Text, reaction.IsChecked == true);
                // Keep the exact same draft when backing out of privacy to the editor.
                var options = _postOptions ?? (_postOptions = new Amugram.Views.Desktop.DesktopPostStoryPopup(Service, ModernMessageHelper.Text(caption.Text)));
                if (!await options.ChooseAsync() || IsClosed) return;
                var me = await Request(new GetMe()) as User;
                if (IsClosed || me == null) return;
                var chat = await Request(new CreatePrivateChat(me.Id, true)) as Chat;
                if (IsClosed || chat == null) return;
                await CheckPostingAsync(chat.Id);
                if (IsClosed) return;
                var prepared = await PrepareAsync(mute.IsChecked == true);
                if (IsClosed) return;
                InputStoryContent content;
                if (prepared.FileType.Equals(".mp4", StringComparison.OrdinalIgnoreCase))
                {
                    var properties = await prepared.Properties.GetVideoPropertiesAsync();
                    content = new InputStoryContentVideo(new InputFileLocal(prepared.Path), new int[0], properties.Duration.TotalSeconds, _preparedCoverFrameTimestamp, false);
                }
                else content = new InputStoryContentPhoto(new InputFileLocal(prepared.Path), new int[0]);
                if (IsClosed) return;
                _postStoryStarted = true;
                var postStory = await Service.SendAsync(new PostStory(chat.Id, content, new InputStoryAreas(areas), options.Caption, options.PrivacySettings,
                    new int[0], options.ActivePeriod, null, options.IsPostedToChatPage, options.ProtectContent));
                CompletePostStory(postStory);
                Hide();
                }
                finally
                {
                    _publishing = false; IsHitTestVisible = true;
                    if (_postStorySucceeded || (IsClosed && !_postStoryStarted)) await CleanupTemporaryMediaAsync();
                }
            }, Symbol.Send);
            Primary(publish, Symbol.Send);
            ConfigureEditor(publish, caption, fileLabel);
        }

        internal async Task<bool> PrepareDraftAsync(StorageFile file)
        {
            if (file == null || _file != null || IsClosed) return false;
            await SetMediaAsync(file);
            return _file != null;
        }

        internal Task DiscardDraftAsync()
        {
            CloseEditor();
            return CleanupTemporaryMediaAsync();
        }

        public new async Task ShowQueuedAsync(Amugram.Navigation.Services.INavigationService navigation = null)
        {
            // StoryListViewModel.AddStory: eligibility, picker, editor, then post options.
            // Do not open a blank recorder in place of the Desktop edit workflow.
            if (_file == null)
            {
                var me = await Request(new GetMe()) as User;
                if (me == null) return;
                var chat = await Request(new CreatePrivateChat(me.Id, true)) as Chat;
                if (chat == null) return;
                await CheckPostingAsync(chat.Id);
                var picker = new FileOpenPicker { ViewMode = PickerViewMode.Thumbnail,
                    SuggestedStartLocation = PickerLocationId.PicturesLibrary };
                foreach (var extension in new[] { ".jpg", ".jpeg", ".png", ".mp4" }) picker.FileTypeFilter.Add(extension);
                var file = await picker.PickSingleFileAsync();
                if (file == null) return;
                await SetMediaAsync(file);
            }
            await base.ShowQueuedAsync(navigation);
        }

        private async Task CheckPostingAsync(long chatId)
        {
            var result = await Request(new CanPostStory(chatId));
            string key;
            if (result is CanPostStoryResultOk) return;
            if (result is CanPostStoryResultPremiumNeeded) key = "StoryPostPremium";
            else if (result is CanPostStoryResultBoostNeeded) key = "StoryPostBoost";
            else if (result is CanPostStoryResultWeeklyLimitExceeded || result is CanPostStoryResultMonthlyLimitExceeded) key = "StoryPostPeriodLimit";
            else key = "StoryPostActiveLimit";
            throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional." + key));
        }

        private async Task SetMediaAsync(StorageFile selected)
        {
            var selectionVersion = ++_mediaSelectionVersion;
            // Picker grants access to StorageFile, not native TDLib fopen.
            // Keep a local copy that remains readable through upload/resume.
            selected = await CopySelectedMediaAsync(selected, selectionVersion);
            if (selected == null) return;

            _file = _sourceFile = selected;
            _photoCropState = null;
            _videoDuration = TimeSpan.Zero;
            _preparedCoverFrameTimestamp = 0;
            _image.Source = null;
            _trimPanel.Visibility = IsVideo ? Visibility.Visible : Visibility.Collapsed;
            _trimPanel.IsHitTestVisible = !IsVideo;
            _trimHint.Text = IsVideo ? LocaleService.Current.GetString("Additional.StoryVideoTimelineLoading") : string.Empty;
            _trimRangeLabel.Text = string.Empty;
            foreach (var image in _trimImages) image.Source = null;
            if (_publishButton != null) _publishButton.IsEnabled = !IsVideo;
            _paintTabs.SetPhotoEnabled(!IsVideo);
            _paintTabs.Select(1);
            _ink.Strokes = new Amugram.Controls.DesktopMedia.SmoothPathBuilder[0];
            _editorHistory.Reset(); _entities.Clear(); _entities.IsHitTestVisible = false;
            TryGoBack(); UpdateDrawingHistory();

            if (!IsVideo)
            {
                var size = await selected.Properties.GetImagePropertiesAsync();
                if (IsClosed || selectionVersion != _mediaSelectionVersion) return;
                var scale = Math.Min(1, Math.Min(720.0 / Math.Max(1, size.Width), 1280.0 / Math.Max(1, size.Height)));
                using (var stream = await selected.OpenReadAsync())
                {
                    var bitmap = new BitmapImage { DecodePixelWidth = Math.Max(1, (int)(size.Width * scale)), DecodePixelHeight = Math.Max(1, (int)(size.Height * scale)) };
                    await bitmap.SetSourceAsync(stream);
                    if (!IsClosed && selectionVersion == _mediaSelectionVersion) _image.Source = bitmap;
                }
            }
            else
            {
                using (var thumb = await selected.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.VideosView, 480))
                {
                    if (thumb != null && !IsClosed && selectionVersion == _mediaSelectionVersion)
                    {
                        var bitmap = new BitmapImage { DecodePixelWidth = 288, DecodePixelHeight = 512 };
                        await bitmap.SetSourceAsync(thumb);
                        if (!IsClosed && selectionVersion == _mediaSelectionVersion)
                        {
                            _image.Source = bitmap;
                            foreach (var image in _trimImages) image.Source = bitmap;
                        }
                    }
                }
                if (IsClosed || selectionVersion != _mediaSelectionVersion) return;
                _ink.IsHitTestVisible = false;
                Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText156");
                _ = LoadVideoTimelineAsync(selected, selectionVersion);
            }

            _empty.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText157");
            _empty.Visibility = _image.Source == null ? Visibility.Visible : Visibility.Collapsed;
        }

        private async Task LoadVideoTimelineAsync(StorageFile file, int selectionVersion)
        {
            await _timelineLoadGate.WaitAsync();
            try
            {
                if (IsClosed || selectionVersion != _mediaSelectionVersion) return;
                var clip = await MediaClip.CreateFromFileAsync(file);
                if (IsClosed || selectionVersion != _mediaSelectionVersion) return;
                _videoDuration = clip.OriginalDuration;
                if (_videoDuration < TimeSpan.FromSeconds(1))
                {
                    _trimHint.Text = LocaleService.Current.GetString("Additional.BackportText164");
                    if (_publishButton != null) _publishButton.IsEnabled = false;
                    return;
                }

                var minimum = TimeSpan.FromSeconds(Math.Min(1, _videoDuration.TotalSeconds));
                var maximum = TimeSpan.FromSeconds(Math.Min(StoryVideoMaximumDurationSeconds, _videoDuration.TotalSeconds));
                _trimSlider.SetOriginalDuration(_videoDuration, minimum, maximum);
                _trimPanel.IsHitTestVisible = true;
                UpdateTrimRangeLabel();
                if (_publishButton != null) _publishButton.IsEnabled = true;
                _trimHint.Text = LocaleService.Current.GetString("Additional.StoryVideoTrimHint");

                var composition = new MediaComposition();
                composition.Clips.Add(clip);
                for (var index = 0; index < StoryTimelineThumbnailCount; index++)
                {
                    if (IsClosed || selectionVersion != _mediaSelectionVersion) return;
                    // Sample a few small frames once; dragging the trim handles never
                    // decodes video, which keeps the editor responsive on Lumia.
                    var fraction = StoryTimelineThumbnailCount == 1 ? 0.5 : (double)index / (StoryTimelineThumbnailCount - 1);
                    var timestamp = TimeSpan.FromTicks((long)Math.Max(0, Math.Min(_videoDuration.Ticks - 1, _videoDuration.Ticks * fraction)));
                    using (var thumbnail = await composition.GetThumbnailAsync(timestamp, 72, 128, VideoFramePrecision.NearestKeyFrame))
                    {
                        if (thumbnail == null || IsClosed || selectionVersion != _mediaSelectionVersion) continue;
                        var bitmap = new BitmapImage { DecodePixelWidth = 72, DecodePixelHeight = 128 };
                        await bitmap.SetSourceAsync(thumbnail);
                        if (!IsClosed && selectionVersion == _mediaSelectionVersion)
                        {
                            _trimImages[index].Source = bitmap;
                            if (index == 0 && _image.Source == null)
                            {
                                _image.Source = bitmap;
                                _empty.Visibility = Visibility.Collapsed;
                            }
                        }
                    }
                }
            }
            catch
            {
                if (!IsClosed && selectionVersion == _mediaSelectionVersion)
                {
                    if (_videoDuration <= TimeSpan.Zero)
                    {
                        _trimHint.Text = LocaleService.Current.GetString("Additional.StoryVideoOpenFailed");
                        if (_publishButton != null) _publishButton.IsEnabled = false;
                    }
                    else _trimHint.Text = LocaleService.Current.GetString("Additional.StoryVideoTimelineUnavailable");
                }
            }
            finally
            {
                _timelineLoadGate.Release();
            }
        }

        private void UpdateTrimRangeLabel()
        {
            if (_videoDuration <= TimeSpan.Zero) return;
            var duration = _videoDuration.TotalSeconds;
            var start = Math.Max(0, Math.Min(duration, _trimSlider.SelectionStart * duration));
            var end = Math.Max(start, Math.Min(duration, _trimSlider.SelectionEnd * duration));
            var cover = Math.Max(start, Math.Min(end, _trimSlider.CursorPosition * duration));
            _trimRangeLabel.Text = string.Format(LocaleService.Current.GetString("Additional.StoryVideoTrimRange"),
                FormatStoryTime(start), FormatStoryTime(end), FormatStoryTime(cover - start));
        }

        private static string FormatStoryTime(double seconds)
        {
            var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return ((int)time.TotalMinutes).ToString("00") + ":" + time.Seconds.ToString("00");
        }

        private readonly ContentControl _tools = new ContentControl { Visibility = Visibility.Collapsed };
        private readonly TextBlock _empty = new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText158"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = new SolidColorBrush(Windows.UI.Colors.White), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24) };
        private UIElement _selectedTool;
        public override bool TryGoBack()
        {
            if (_tools.Visibility == Visibility.Collapsed)
            {
                if (_entities.Selected == null) return false;
                _entities.Deselect(); _entities.IsHitTestVisible = false; return true;
            }
            _tools.Content = null; _tools.Visibility = Visibility.Collapsed; _selectedTool = null;
            _entities.Deselect(); _entities.IsHitTestVisible = false;
            _ink.IsHitTestVisible = false; return true;
        }
        private void ConfigureEditor(Button publish, TextBox caption, TextBlock fileLabel)
        {
            // Keep the 9:16 media frame dominant. Tool selection and publishing controls
            // stay together at the bottom, where they remain reachable one-handed on Lumia.
            var sections = Panel.Children.OfType<Amugram.Controls.HeaderedControl>().ToArray();
            var media = sections[0]; media.Items.Remove(_preview); media.Items.Remove(fileLabel);
            var gallery = media.Items.OfType<Button>().First(); media.Items.Remove(gallery);
            Panel.Children.Remove(publish);
            sections[3].Items.Remove(caption);
            var drawTools = new Amugram.Controls.DesktopDrawToolbar { Margin = new Thickness(0, 8, 0, 8) };
            void ApplyDrawingTool()
            {
                _ink.Tool = drawTools.Tool; _ink.Stroke = drawTools.Color;
                _ink.StrokeThickness = drawTools.Thickness; _ink.EraserThickness = drawTools.EraserThickness;
            }
            drawTools.Changed += (s, e) => ApplyDrawingTool(); ApplyDrawingTool();
            var textTools = new Amugram.Controls.DesktopTextToolbar { Margin = new Thickness(0, 8, 0, 8) };
            textTools.Changed += (s, e) => _entities.NotifyChanged();
            textTools.NewTextRequested += (s, e) => _entities.AddText();
            var shapeTools = new Amugram.Controls.DesktopShapeToolbar { Margin = new Thickness(0, 8, 0, 8) };
            var shapeColor = Windows.UI.Color.FromArgb(255, 255, 69, 58); float shapeWeight = .25f;
            shapeTools.Changed += (s, e) =>
            {
                if (_entities.Selected?.Type == Amugram.Controls.DesktopMedia.PaintEntityType.Shape)
                { shapeColor = _entities.Selected.Color; shapeWeight = _entities.Selected.ShapeWeight; }
                _entities.NotifyChanged();
            };
            _entities.SelectionChanged += (s, e) =>
            {
                var selected = _entities.Selected; textTools.Bind(selected); shapeTools.Bind(selected);
                if (selected?.Type == Amugram.Controls.DesktopMedia.PaintEntityType.Shape)
                {
                    _paintTabs?.Select(4); _paintTabs?.SetShapeFilled(selected.ShapeFilled); OpenTool(shapeTools, false, true, false);
                }
                else if (selected?.Type == Amugram.Controls.DesktopMedia.PaintEntityType.Text)
                { _paintTabs?.Select(2); OpenTool(textTools, false, true, false); }
                else if (selected != null && Amugram.Controls.DesktopMedia.PaintEntityRenderer.IsSticker(selected))
                { _paintTabs?.Select(3); OpenObjectLayer(); }
            };
            foreach (var section in sections) Panel.Children.Remove(section);
            _publishButton = publish;

            var root = new Grid { Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 23, 23, 23)), RequestedTheme = ElementTheme.Dark };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var header = new Grid { Height = 56, Padding = new Thickness(12, 0, 12, 0) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button Glyph(Symbol symbol, string label, RoutedEventHandler clicked)
            {
                var button = new Button { Width = 48, Height = 48, MinWidth = 48, MinHeight = 48, Padding = new Thickness(0), Style = Application.Current.Resources["EmptyButtonStyle"] as Style, Content = new SymbolIcon(symbol), UseSystemFocusVisuals = true };
                Windows.UI.Xaml.Automation.AutomationProperties.SetName(button, label); ToolTipService.SetToolTip(button, label); button.Click += clicked; return button;
            }
            actions.Children.Add(Glyph(Symbol.Back, Strings.Resources.Back, (s, e) => { if (!TryGoBack()) Hide(); }));
            _undoButton = Glyph(Symbol.Undo, LocaleService.Current.GetString("Desktop.Undo"), async (s, e) => await RunEditorActionAsync(() => _editorHistory.UndoAsync()));
            _redoButton = Glyph(Symbol.Redo, LocaleService.Current.GetString("Desktop.Redo"), async (s, e) => await RunEditorActionAsync(() => _editorHistory.RedoAsync()));
            actions.Children.Add(_undoButton); actions.Children.Add(_redoButton);
            Grid.SetColumn(actions, 0); header.Children.Add(actions);
            var editorTitle = new TextBlock
            {
                Text = Title ?? string.Empty,
                FontSize = 16,
                FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Windows.UI.Colors.White),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = Windows.UI.Xaml.TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(editorTitle, 1); header.Children.Add(editorTitle);
            var more = Glyph(Symbol.More, LocaleService.Current.GetString("Desktop.AccDescrMoreOptions"), (s, e) => { });
            var menu = new MenuFlyout();
            void Menu(string title, RoutedEventHandler click) { var item = new MenuFlyoutItem { Text = title }; item.Click += click; menu.Items.Add(item); }
            Menu(LocaleService.Current.GetString("Additional.BackportText161"), async (s, e) => await RunEditorActionAsync(PickMediaAsync));
            Menu(LocaleService.Current.GetString("Additional.BackportText159"), async (s, e) => await RunEditorActionAsync(CaptureMediaAsync));
            Menu(LocaleService.Current.GetString("Additional.BackportText142"), (s, e) => OpenTool(sections[2], false));
            Menu(LocaleService.Current.GetString("Additional.BackportText151"), (s, e) => OpenTool(sections[3], false));
            more.Flyout = menu; Grid.SetColumn(more, 2); header.Children.Add(more);
            root.Children.Add(header);
            _paintTabs = new Amugram.Controls.DesktopPaintTabs
            {
                Height = 56,
                MinHeight = 56,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 30, 30, 30))
            };
            _paintTabs.Loaded += (s, e) => EnsureEditorTabTouchTargets(_paintTabs);
            _paintTabs.SetService(Service);
            _paintTabs.StickerRequested += async sticker => await RunEditorActionAsync(() => AddStickerAsync(sticker));
            _paintTabs.AnimationRequested += async animation => await RunEditorActionAsync(() => _entities.AddStickerAsync(Service, animation.AnimationValue, animation.Width, animation.Height, false, true, null));
            _paintTabs.EmojiRequested += async emoji => await RunEditorActionAsync(async () =>
            {
                var animated = await Service.SendAsync(new GetAnimatedEmoji(emoji)) as AnimatedEmoji;
                if (IsClosed) return;
                if (animated?.Sticker != null) await AddStickerAsync(animated.Sticker);
                else
                {
                    var entity = _entities.AddText(emoji, false); entity.Frame = Amugram.Controls.DesktopMedia.PaintTextFrame.None;
                    _entities.NotifyChanged();
                }
            });
            _paintTabs.ShapeRequested += (kind, filled) => _entities.AddShape(kind, filled, shapeColor, shapeWeight);
            _paintTabs.ShapeFillChanged += filled =>
            {
                if (_entities.Selected?.Type == Amugram.Controls.DesktopMedia.PaintEntityType.Shape)
                { _entities.Selected.ShapeFilled = filled; _entities.NotifyChanged(); }
            };
            _paintTabs.SelectionChanged += async (s, e) =>
            {
                if (_paintTabs.SelectedIndex == 0)
                {
                    TryGoBack();
                    await RunEditorActionAsync(CropPhotoAsync);
                    _paintTabs.Select(1);
                }
                else if (_paintTabs.SelectedIndex == 2)
                {
                    OpenTool(textTools, false, true, false);
                    if (_entities.Selected?.Type == Amugram.Controls.DesktopMedia.PaintEntityType.Text) _entities.BeginEdit(_entities.Selected);
                    else _entities.AddText();
                }
                else if (_paintTabs.SelectedIndex == 3)
                { _entities.Deselect(); OpenObjectLayer(); }
                else if (_paintTabs.SelectedIndex == 4)
                { _entities.EndEdit(); OpenTool(shapeTools, false, true, false); }
                else OpenTool(drawTools, true, false, false);
            };
            var toolScroll = new ScrollViewer
            {
                Content = _tools,
                MaxHeight = 144,
                Margin = new Thickness(12, 0, 12, 4),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollMode = ScrollMode.Disabled,
                IsVerticalRailEnabled = true
            };
            toolScroll.Background = Application.Current.Resources["PageBackgroundDarkBrush"] as Brush;
            var viewport = _editorViewport = new Grid();
            // Keep ink coordinates fixed when a sheet or the keyboard changes the viewport.
            _preview.Width = 288; _preview.Height = 512; _preview.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, 288, 512) };
            var previewSurface = new Grid();
            previewSurface.Children.Add(new Viewbox { Child = _preview, Stretch = Stretch.Uniform });
            previewSurface.Children.Add(_empty);
            viewport.Children.Add(previewSurface);
            for (var index = 0; index < StoryTimelineThumbnailCount; index++)
            {
                _trimFrames.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var image = new Image { Stretch = Stretch.UniformToFill, Opacity = 0.72 };
                Grid.SetColumn(image, index);
                _trimFrames.Children.Add(image);
                _trimImages.Add(image);
            }
            _trimFrames.Children.Add(_trimSlider);
            _trimSlider.MinimumChanged += (s, e) => UpdateTrimRangeLabel();
            _trimSlider.MaximumChanged += (s, e) => UpdateTrimRangeLabel();
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_trimSlider, LocaleService.Current.GetString("Additional.StoryVideoTrimControlName"));
            Windows.UI.Xaml.Automation.AutomationProperties.SetHelpText(_trimSlider, LocaleService.Current.GetString("Additional.StoryVideoTrimControlHelp"));
            _trimPanel.Children.Add(_trimRangeLabel);
            _trimPanel.Children.Add(_trimFrames);
            _trimPanel.Children.Add(_trimHint);
            // Dock editor controls over the stage instead of consuming fixed
            // rows; the media canvas therefore keeps the available portrait
            // height when tools, trimming or the on-screen keyboard are active.
            var dock = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            dock.Children.Add(toolScroll);
            dock.Children.Add(_trimPanel);
            dock.Children.Add(_paintTabs);
            var dockSurface = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(232, 30, 30, 30)),
                Child = dock,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            viewport.Children.Add(dockSurface);
            Grid.SetRow(viewport, 1); root.Children.Add(viewport);
            var footer = _editorFooter = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(72, 255, 255, 255)),
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 30, 30, 30))
            };
            publish.Content = Strings.Resources.Next;
            publish.MinWidth = 0;
            publish.MinHeight = 56;
            publish.Margin = new Thickness(12, 8, 12, 12);
            publish.HorizontalAlignment = HorizontalAlignment.Stretch;
            publish.VerticalAlignment = VerticalAlignment.Stretch;
            publish.HorizontalContentAlignment = HorizontalAlignment.Center;
            publish.UseSystemFocusVisuals = true;
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(publish, Strings.Resources.Next);
            Grid.SetRow(publish, 0);
            footer.Child = publish;
            Grid.SetRow(footer, 2); root.Children.Add(footer);
            _editorHistory = new Amugram.Controls.DesktopEditorHistory(_ink.Undo, _ink.Redo, _ink.ClearRedo, entity => _entities.Remove(entity, false), _entities.RestoreAsync);
            _editorHistory.Changed += (s, e) => UpdateDrawingHistory();
            _ink.StrokeAdded += (s, e) => _editorHistory.StrokeAdded();
            _ink.StrokesChanged += (s, e) => UpdateDrawingHistory();
            _ink.StrokeStarted += (s, e) => _entities.Deselect();
            _ink.ShapeRecognized += (s, e) => _entities.AddRecognizedShape(e.Shape, e.Color, e.Weight);
            _entities.EntityCreated += _editorHistory.EntityCreated; _entities.EntityDeleted += _editorHistory.EntityDeleted;
            UpdateDrawingHistory(); Content = root;
        }
        private void AttachEditorInputPane()
        {
            if (_editorInputPane != null) return;
            _editorInputPane = InputPane.GetForCurrentView();
            _editorInputPane.Showing += EditorInputPane_Showing;
            _editorInputPane.Hiding += EditorInputPane_Hiding;
            UpdateEditorKeyboardLayout(GetEditorFooterOverlap(_editorInputPane.OccludedRect));
        }
        private void DetachEditorInputPane()
        {
            if (_editorInputPane == null) return;
            _editorInputPane.Showing -= EditorInputPane_Showing;
            _editorInputPane.Hiding -= EditorInputPane_Hiding;
            _editorInputPane = null;
            UpdateEditorKeyboardLayout(0);
        }
        private void EditorInputPane_Showing(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            // The editor moves its lower dock and primary action as one unit so the
            // focused caption/tool remains visible without hiding Next behind the keyboard.
            args.EnsuredFocusedElementInView = true;
            UpdateEditorKeyboardLayout(GetEditorFooterOverlap(args.OccludedRect));
        }
        private void EditorInputPane_Hiding(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            args.EnsuredFocusedElementInView = true;
            UpdateEditorKeyboardLayout(0);
        }
        private double GetEditorFooterOverlap(Windows.Foundation.Rect occludedRect)
        {
            if (_editorFooter == null || occludedRect.Height <= 0) return 0;
            var windowContent = Window.Current?.Content as UIElement;
            if (windowContent == null) return 0;
            try
            {
                var footerBottom = _editorFooter.TransformToVisual(windowContent)
                    .TransformPoint(new Windows.Foundation.Point(0, _editorFooter.ActualHeight)).Y;
                var overlap = footerBottom - occludedRect.Y;
                if (double.IsNaN(overlap) || double.IsInfinity(overlap)) return 0;
                return Math.Max(0, overlap);
            }
            catch { return 0; }
        }
        private void UpdateEditorKeyboardLayout(double overlap)
        {
            if (_editorViewport == null || _editorFooter == null) return;
            if (double.IsNaN(overlap) || double.IsInfinity(overlap) || overlap < 0) overlap = 0;
            _editorViewport.Margin = new Thickness(0, 0, 0, overlap);
            _editorFooter.RenderTransform = overlap > 0 ? new TranslateTransform { Y = -overlap } : null;
        }
        private static void EnsureEditorTabTouchTargets(DependencyObject parent)
        {
            for (var index = 0; index < Windows.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
            {
                var child = Windows.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, index);
                if (child is Amugram.Controls.GlyphToggleButton button)
                {
                    button.MinWidth = 48;
                    button.Height = 48;
                    button.MinHeight = 48;
                }
                else if (child is Amugram.Controls.GlyphButton glyphButton)
                {
                    glyphButton.MinWidth = 48;
                    glyphButton.MinHeight = 48;
                    if (!double.IsNaN(glyphButton.Width) && glyphButton.Width < 48) glyphButton.Width = 48;
                    glyphButton.Height = 48;
                }
                EnsureEditorTabTouchTargets(child);
            }
        }
        private Task AddStickerAsync(Sticker sticker)
        {
            if (sticker?.StickerValue == null) return Task.CompletedTask;
            var format = sticker.Format is StickerFormatTgs ? "tgs" : sticker.Format is StickerFormatWebm ? "webm" : "webp";
            var tinted = sticker.FullType is StickerFullTypeCustomEmoji custom && custom.NeedsRepainting;
            return _entities.AddStickerAsync(Service, sticker.StickerValue, sticker.Width, sticker.Height, tinted, false, format);
        }
        private void OpenObjectLayer()
        {
            _tools.Content = null; _tools.Visibility = Visibility.Collapsed; _selectedTool = null;
            _ink.IsHitTestVisible = false; _entities.IsHitTestVisible = _file != null && !IsVideo;
        }
        private bool _editing;
        private async Task RunEditorActionAsync(Func<Task> action)
        {
            if (_editing || _publishing || IsClosed) return;
            _editing = true; IsHitTestVisible = false;
            try { await action(); }
            catch (Exception ex) { if (!IsClosed) await Amugram.Controls.MessagePopup.ShowAsync(ex.Message, Title, Strings.Resources.OK); }
            finally { _editing = false; IsHitTestVisible = true; }
        }
        private async Task PickMediaAsync()
        {
            var picker = new FileOpenPicker { ViewMode = PickerViewMode.Thumbnail, SuggestedStartLocation = PickerLocationId.PicturesLibrary };
            foreach (var extension in new[] { ".jpg", ".jpeg", ".png", ".mp4" }) picker.FileTypeFilter.Add(extension);
            var selected = await picker.PickSingleFileAsync();
            if (selected != null && !IsClosed) await SetMediaAsync(selected);
        }
        private async Task CaptureMediaAsync()
        {
            var camera = new Windows.Media.Capture.CameraCaptureUI(); camera.VideoSettings.MaxDurationInSeconds = 60;
            var file = await camera.CaptureFileAsync(Windows.Media.Capture.CameraCaptureUIMode.PhotoOrVideo);
            if (file != null && !IsClosed) await SetMediaAsync(file);
        }
        private void OpenTool(UIElement content, bool drawing, bool entities = false, bool toggle = true)
        {
            if (toggle && _selectedTool == content) { TryGoBack(); return; }
            _tools.Content = null; _tools.Content = content; _tools.Visibility = Visibility.Visible; _selectedTool = content;
            EnsureEditorTabTouchTargets(content);
            _entities.IsHitTestVisible = entities && _file != null && !IsVideo;
            if (!entities) _entities.Deselect();
            _ink.IsHitTestVisible = drawing && _file != null && !IsVideo;
        }
        private void UpdateDrawingHistory()
        {
            if (_undoButton == null) return;
            _undoButton.IsEnabled = _editorHistory?.CanUndo == true; _redoButton.IsEnabled = _editorHistory?.CanRedo == true;
        }
        private sealed class CropHistoryStep : Amugram.Controls.IDesktopMediaHistoryStep
        {
            private readonly CreateStoryPopup _owner;
            private readonly StorageFile _file;
            private readonly Amugram.Controls.DesktopImageCropperState _state;
            internal CropHistoryStep(CreateStoryPopup owner) { _owner = owner; _file = owner._file; _state = owner._photoCropState; }
            public async Task<Amugram.Controls.IDesktopMediaHistoryStep> ApplyAsync()
            {
                var reverse = new CropHistoryStep(_owner); var bitmap = await LoadPhotoPreviewAsync(_file);
                if (_owner.IsClosed) throw new OperationCanceledException();
                _owner._file = _file; _owner._photoCropState = _state; _owner._image.Source = bitmap;
                return reverse;
            }
        }
        private static async Task<BitmapImage> LoadPhotoPreviewAsync(StorageFile file)
        {
            var size = await file.Properties.GetImagePropertiesAsync();
            var scale = Math.Min(1, Math.Min(720d / Math.Max(1, size.Width), 1280d / Math.Max(1, size.Height)));
            var bitmap = new BitmapImage { DecodePixelWidth = Math.Max(1, (int)(size.Width * scale)), DecodePixelHeight = Math.Max(1, (int)(size.Height * scale)) };
            using (var stream = await file.OpenReadAsync()) await bitmap.SetSourceAsync(stream);
            return bitmap;
        }
        private bool IsVideo => _file?.FileType.Equals(".mp4", StringComparison.OrdinalIgnoreCase) == true;

        private void CloseEditor()
        {
            // Invalidate picker/decode work even if this editor instance is later reopened.
            _mediaSelectionVersion++;
            _renderCancellation?.Cancel();
            if (!_publishing && (!_postStoryStarted || _postStorySucceeded)) _ = CleanupTemporaryMediaAsync();
        }

        private void CompletePostStory(BaseObject response)
        {
            if (response is Error error)
            {
                // A definite TDLib rejection did not accept the local media. The
                // editor may be retried while open, and close will remove its files.
                _postStoryStarted = false;
                throw new InvalidOperationException(error.Message);
            }

            if (!(response is Story))
            {
                _postStoryStarted = false;
                throw new InvalidOperationException(Strings.Resources.ErrorOccurred);
            }

            _postStorySucceeded = true;
        }

        private async Task CleanupTemporaryMediaAsync()
        {
            if (_publishing || (_postStoryStarted && !_postStorySucceeded)) return;
            while (_editing) await Task.Delay(16);

            await _timelineLoadGate.WaitAsync();
            try
            {
                if (_publishing || (_postStoryStarted && !_postStorySucceeded)) return;
                foreach (var file in _temporaryMediaFiles.ToArray())
                {
                    try { await file.DeleteAsync(StorageDeleteOption.PermanentDelete); }
                    catch { }
                }

                _temporaryMediaFiles.Clear();
                _file = _sourceFile = _music = null;
                _photoCropState = null;
                _videoDuration = TimeSpan.Zero;
                _preparedCoverFrameTimestamp = 0;
                _image.Source = null;
                foreach (var image in _trimImages) image.Source = null;
                _ink.Strokes = new Amugram.Controls.DesktopMedia.SmoothPathBuilder[0];
                _editorHistory?.Reset();
                _entities.Clear();
                UpdateDrawingHistory();
                _postStoryStarted = false;
                _postStorySucceeded = false;
            }
            finally
            {
                _timelineLoadGate.Release();
            }
        }

        private async Task<StorageFile> CopySelectedMediaAsync(StorageFile selected, int selectionVersion)
        {
            if (IsClosed || selectionVersion != _mediaSelectionVersion) return null;

            var copy = await selected.CopyAsync(ApplicationData.Current.TemporaryFolder,
                "story-source-" + Guid.NewGuid().ToString("N") + selected.FileType);
            if (IsClosed || selectionVersion != _mediaSelectionVersion)
            {
                // A picker can finish its uncancellable copy after the user has left the editor.
                // Delete that orphan instead of retaining a full photo/video in TemporaryFolder.
                try { await copy.DeleteAsync(StorageDeleteOption.PermanentDelete); }
                catch { }
                return null;
            }

            _temporaryMediaFiles.Add(copy);
            return copy;
        }

        private void DisposeRenderCancellation(CancellationTokenSource cancellation)
        {
            if (ReferenceEquals(_renderCancellation, cancellation)) _renderCancellation = null;
            cancellation.Dispose();
        }

        private async Task CropPhotoAsync()
        {
            if (_file == null || IsVideo || IsClosed) return;
            var previous = new CropHistoryStep(this);
            var popup = new Amugram.Views.Desktop.DesktopStoryCropPopup(_sourceFile ?? _file, _photoCropState);
            if (await popup.ShowAsync() != ContentDialogResult.Primary || popup.EditedFile == null || IsClosed) return;
            var bitmap = await LoadPhotoPreviewAsync(popup.EditedFile);
            if (IsClosed) return;
            _temporaryMediaFiles.Add(popup.EditedFile);
            // EditStoryPopup.InitializeFrame: placed objects and strokes belong
            // to the story frame; only the media underneath it is cropped.
            _file = popup.EditedFile; _photoCropState = popup.ResultState; _image.Source = bitmap;
            _editorHistory.CropChanged(previous);
        }
        internal static InputStoryArea[] MakeAreas(string link, bool reaction)
        {
            var areas = new System.Collections.Generic.List<InputStoryArea>();
            if (!string.IsNullOrWhiteSpace(link))
            {
                if (!Uri.TryCreate(link.Trim(), UriKind.Absolute, out Uri uri) || (uri.Scheme != "http" && uri.Scheme != "https")) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText162"));
                areas.Add(new InputStoryArea(new StoryAreaPosition(50, 80, 70, 8, 0, 10), new InputStoryAreaTypeLink(uri.AbsoluteUri)));
            }
            if (reaction) areas.Add(new InputStoryArea(new StoryAreaPosition(50, 65, 15, 10, 0, 50), new InputStoryAreaTypeSuggestedReaction(new ReactionTypeEmoji("❤️"), false, false)));
            return areas.ToArray();
        }
        private async Task<StorageFile> PrepareAsync(bool mute)
        {
            var file = _file;
            if (!IsVideo)
            {
                if (_preview.ActualWidth <= 0 || _image.Source == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText163"));
                _entities.EndEdit(); _ink.SaveState();
                var bitmap = new RenderTargetBitmap();
                _ink.Visibility = _entities.Visibility = Visibility.Collapsed;
                try { await bitmap.RenderAsync(_preview, StoryPhotoWidth, StoryPhotoHeight); }
                finally { _ink.Visibility = _entities.Visibility = Visibility.Visible; }
                var pixels = await bitmap.GetPixelsAsync();
                file = await ApplicationData.Current.TemporaryFolder.CreateFileAsync("story-" + Guid.NewGuid() + ".jpg");
                _temporaryMediaFiles.Add(file);
                await _entities.PrepareExportAsync();
                using (var stream = await file.OpenAsync(FileAccessMode.ReadWrite))
                // Win2D 1.25 accepts IBuffer directly; avoid a second full-frame
                // managed byte[] copy (about 7.9 MiB at 1080x1920 RGBA).
                using (var source = CanvasBitmap.CreateFromBytes(CanvasDevice.GetSharedDevice(), pixels, bitmap.PixelWidth, bitmap.PixelHeight, Windows.Graphics.DirectX.DirectXPixelFormat.B8G8R8A8UIntNormalized))
                using (var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), bitmap.PixelWidth, bitmap.PixelHeight, 96))
                using (var ink = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), bitmap.PixelWidth, bitmap.PixelHeight, 96))
                {
                    using (var drawing = target.CreateDrawingSession())
                    {
                        drawing.Clear(Windows.UI.Colors.Black); drawing.DrawImage(source);
                        using (var strokes = ink.CreateDrawingSession())
                        {
                            strokes.Clear(Windows.UI.Colors.Transparent);
                            foreach (var path in _ink.Strokes) Amugram.Controls.DesktopMedia.PencilCanvas.DrawPath(strokes, path, new Vector2(bitmap.PixelWidth, bitmap.PixelHeight));
                        }
                        drawing.DrawImage(ink);
                        drawing.Transform = Matrix3x2.CreateScale((float)(bitmap.PixelWidth / _preview.ActualWidth), (float)(bitmap.PixelHeight / _preview.ActualHeight));
                        _entities.Draw(drawing);
                    }
                    await target.SaveAsync(stream, CanvasBitmapFileFormat.Jpeg);
                }
                // Photo+music continues into a potentially long video transcode.
                // Drop the full-frame render buffer and bitmap before that await
                // chain so the async state machine does not retain them needlessly.
                pixels = null;
                bitmap = null;
            }
            if (IsClosed) return file;
            if (!IsVideo && _music == null) return file;
            var composition = new MediaComposition();
            var clip = IsVideo ? await MediaClip.CreateFromFileAsync(file) : await MediaClip.CreateFromImageFileAsync(file, TimeSpan.FromSeconds(15));
            if (IsVideo)
            {
                var sourceDuration = clip.OriginalDuration.TotalSeconds;
                if (sourceDuration < 1 || _videoDuration <= TimeSpan.Zero)
                    throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText164"));
                var begin = Math.Max(0, Math.Min(sourceDuration, _trimSlider.SelectionStart * sourceDuration));
                var end = Math.Max(begin, Math.Min(sourceDuration, _trimSlider.SelectionEnd * sourceDuration));
                var length = end - begin;
                if (length < 0.99 || length > StoryVideoMaximumDurationSeconds + 0.1)
                    throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText164"));
                var cursor = Math.Max(begin, Math.Min(end, _trimSlider.CursorPosition * sourceDuration));
                _preparedCoverFrameTimestamp = Math.Max(0, Math.Min(length, cursor - begin));
                var trimStart = TimeSpan.FromSeconds(begin);
                var trimEnd = TimeSpan.FromSeconds(end);
                clip.TrimTimeFromStart = trimStart;
                clip.TrimTimeFromEnd = clip.OriginalDuration - trimEnd;
                if (mute) clip.Volume = 0;

                // Stories use a 9:16 canvas. Preserve the source aspect ratio and letterbox
                // landscape clips instead of stretching them to portrait dimensions.
                var transform = new VideoTransformEffectDefinition
                {
                    OutputSize = new Windows.Foundation.Size(StoryVideoWidth, StoryVideoHeight),
                    PaddingColor = Windows.UI.Colors.Black
                };
                clip.VideoEffectDefinitions.Add(transform);
            }
            composition.Clips.Add(clip);
            if (_music != null)
            {
                var track = await BackgroundAudioTrack.CreateFromFileAsync(_music); track.Volume = 0.7;
                if (track.OriginalDuration > clip.TrimmedDuration) track.TrimTimeFromEnd = track.OriginalDuration - clip.TrimmedDuration;
                composition.BackgroundAudioTracks.Add(track);
            }
            var output = await ApplicationData.Current.TemporaryFolder.CreateFileAsync("story-" + Guid.NewGuid() + ".mp4");
            _temporaryMediaFiles.Add(output);
            Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText166");
            var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.Wvga);
            if (!IsVideo) { profile.Video.Width = StoryVideoWidth; profile.Video.Height = StoryVideoHeight; }
            else
            {
                profile.Video.Width = StoryVideoWidth;
                profile.Video.Height = StoryVideoHeight;
                profile.Video.Bitrate = 1800000;
            }
            if (IsClosed) return output;
            var cancellation = new System.Threading.CancellationTokenSource();
            _renderCancellation = cancellation;
            try
            {
                var result = await composition.RenderToFileAsync(output, MediaTrimmingPreference.Precise, profile).AsTask(cancellation.Token);
                if (result != Windows.Media.Transcoding.TranscodeFailureReason.None) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText167") + result);
                return output;
            }
            finally
            {
                DisposeRenderCancellation(cancellation);
            }
        }
    }
}
