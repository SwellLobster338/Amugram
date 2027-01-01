using System;
using System.Reflection;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.Common;
using Amugram.Views.Popups;
using Amugram.ViewModels;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Foundation.Metadata;
using Windows.UI.Core;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls.Messages.Content
{
    /// <summary>
    /// Lightweight Windows 10 Mobile preview for TDLib MessageStory.
    /// The old client predates forwarded stories, so the story is resolved
    /// through getStory and rendered without introducing modern Composition APIs.
    /// </summary>
    public sealed class StoryContent : Grid, IContent
    {
        private MessageViewModel _message;
        private long _posterChatId;
        private int _storyId;
        private int _loadVersion;

        private readonly Border _card;
        private readonly Image _image;
        private readonly TextBlock _title;
        private readonly TextBlock _caption;
        private readonly TextBlock _state;
        private readonly TextBlock _videoBadge;
        private File _storyVideoFile;
        private File _storyOriginalVideoFile;
        private File _storyPhotoFile;
        private bool _storyCanReply;
        private bool _storyCanBeForwarded;
        private ReactionType _storyChosenReaction;
        private ReactionType _storyDefaultReaction;
        private bool _storyReactionBusy;
        private Popup _storyPopup;
        private bool _storyBackHandlerAttached;
        private MediaElement _storyViewer;
        private MediaPlayerElement _storyDirectViewer;
        private MediaPlayer _storyDirectPlayer;
        private MediaSource _storyDirectSource;
        private bool _storyDirectAttempted;
        private bool _storyDirectReady;
        private readonly System.Diagnostics.Stopwatch _storyFallbackClock = new System.Diagnostics.Stopwatch();
        private double _storyFallbackOffset;
        private AnimationView _storySoftwareViewer;
        private Image _storyPlaceholder;
        private string _storyVideoPath;
        private bool _storySoftwareVisible;
        private bool _storySoftwarePaused;
        private IRandomAccessStream _storyVideoStream;
        private DispatcherTimer _storyPositionTimer;
        private Slider _storySeek;
        private TextBlock _storyTime;
        private Button _storyPlayPause;
        private bool _updatingStorySeek;
        private bool _previewClosed;
        private double _storyDurationSeconds;

        public MessageViewModel Message => _message;

        public StoryContent(MessageViewModel message)
        {
            Width = 230;
            MaxWidth = 230;
            HorizontalAlignment = HorizontalAlignment.Left;

            _image = new Image
            {
                Width = 230,
                Height = 390,
                Stretch = Stretch.UniformToFill
            };

            _title = new TextBlock
            {
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 14,
                FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(10, 8, 10, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            _caption = new TextBlock
            {
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 14,
                Margin = new Thickness(10, 0, 10, 10),
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 4,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            _state = new TextBlock
            {
                Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText498"),
                Foreground = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)),
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            _videoBadge = new TextBlock
            {
                Text = "▶",
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 28,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };

            var overlay = new Grid
            {
                Background = new LinearGradientBrush
                {
                    StartPoint = new Windows.Foundation.Point(0.5, 0),
                    EndPoint = new Windows.Foundation.Point(0.5, 1),
                    GradientStops =
                    {
                        new GradientStop { Color = Color.FromArgb(0x88, 0, 0, 0), Offset = 0 },
                        new GradientStop { Color = Color.FromArgb(0x00, 0, 0, 0), Offset = 0.45 },
                        new GradientStop { Color = Color.FromArgb(0xB0, 0, 0, 0), Offset = 1 }
                    }
                }
            };
            overlay.Children.Add(_title);
            overlay.Children.Add(_caption);
            overlay.Children.Add(_state);
            overlay.Children.Add(_videoBadge);

            var root = new Grid();
            root.Children.Add(_image);
            root.Children.Add(overlay);

            _card = new Border
            {
                Width = 230,
                Height = 390,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x19, 0x2A, 0x3A)),
                Child = root
            };

            _card.Tapped += Card_Tapped;

            Children.Add(_card);
            UpdateMessage(message);
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            return content != null && content.GetType().Name == "MessageStory";
        }

        public async void UpdateMessage(MessageViewModel message)
        {
            _previewClosed = false;
            var incomingPosterChatId = message?.Content != null && message.Content.GetType().Name == "MessageStory"
                ? GetInt64(message.Content, "StoryPosterChatId")
                : 0;
            var incomingStoryId = message?.Content != null && message.Content.GetType().Name == "MessageStory"
                ? (int)GetInt64(message.Content, "StoryId")
                : 0;

            // SetStoryReaction triggers a TDLib update for the same MessageStory.
            // The old refresh path always called CloseStoryViewer(), which made
            // the viewer disappear immediately after tapping the reaction.
            if (_storyPopup?.IsOpen == true &&
                incomingPosterChatId == _posterChatId &&
                incomingStoryId == _storyId)
            {
                _message = message;
                return;
            }

            _message = message;
            CloseStoryViewer();
            _storyVideoFile = null;
            _storyOriginalVideoFile = null;
            _storyPhotoFile = null;
            _storyCanReply = false;
            _storyCanBeForwarded = false;
            _storyChosenReaction = null;
            _storyDefaultReaction = null;
            _storyReactionBusy = false;
            _storyDurationSeconds = 0;
            _image.Source = null;
            _caption.Text = string.Empty;
            _videoBadge.Visibility = Visibility.Collapsed;
            _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText498");
            _state.Visibility = Visibility.Visible;

            if (message?.Content == null || message.Content.GetType().Name != "MessageStory")
            {
                return;
            }

            _posterChatId = GetInt64(message.Content, "StoryPosterChatId");
            _storyId = (int)GetInt64(message.Content, "StoryId");
            var version = ++_loadVersion;

            var chat = message.ProtoService.GetChat(_posterChatId);
            _title.Text = chat != null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText499") + message.ProtoService.GetTitle(chat) : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText500");

            if (_posterChatId == 0 || _storyId == 0)
            {
                _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText501");
                return;
            }

            try
            {
                var story = await message.ProtoService.SendAsync(new GetStory(_posterChatId, _storyId, false));
                if (version != _loadVersion || story == null)
                {
                    return;
                }

                var caption = GetProperty(story, "Caption") as FormattedText;
                _caption.Text = caption?.Text ?? string.Empty;

                _storyCanReply = GetBoolean(story, "CanBeReplied");
                _storyCanBeForwarded = GetBoolean(story, "CanBeForwarded");
                _storyChosenReaction = GetProperty(story, "ChosenReactionType") as ReactionType;
                LoadDefaultStoryReaction();

                var content = GetProperty(story, "Content");
                if (content == null)
                {
                    _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText501");
                    return;
                }

                File preview = null;
                var typeName = content.GetType().Name;

                if (typeName == "StoryContentPhoto")
                {
                    var photo = GetProperty(content, "Photo") as Photo;
                    _storyPhotoFile = photo?.GetBig()?.Photo ?? photo?.GetSmall()?.Photo;
                    preview = _storyPhotoFile;
                }
                else if (typeName == "StoryContentVideo")
                {
                    _videoBadge.Visibility = Visibility.Visible;

                    // TDLib may provide an H.264 alternative for the HEVC
                    // story. Prefer it on Mobile so the platform player can
                    // decode it without the expensive software fallback.
                    var videoContent = content as StoryContentVideo;
                    var originalVideo = videoContent?.Video ?? GetProperty(content, "Video");
                    _storyOriginalVideoFile = GetProperty(originalVideo, "Video") as File;
                    var video = videoContent?.AlternativeVideo?.Video != null
                        ? (object)videoContent.AlternativeVideo : originalVideo;
                    var thumbnail = GetProperty(video, "Thumbnail") as Thumbnail;
                    _storyVideoFile = GetProperty(video, "Video") as File;
                    if (_storyVideoFile == null) _storyVideoFile = _storyOriginalVideoFile;

                    var durationValue = GetProperty(video, "Duration");
                    if (durationValue != null)
                    {
                        try
                        {
                            _storyDurationSeconds = Math.Max(0, Convert.ToDouble(durationValue));
                        }
                        catch
                        {
                            _storyDurationSeconds = 0;
                        }
                    }

                    preview = thumbnail?.File ?? _storyVideoFile;
                }

                if (preview == null)
                {
                    _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText429");
                    return;
                }

                if (!preview.Local.IsDownloadingCompleted && preview.Local.CanBeDownloaded)
                {
                    var downloaded = await message.ProtoService.SendAsync(
                        new DownloadFile(preview.Id, 24, 0, 0, true)) as File;
                    if (downloaded != null)
                    {
                        preview = downloaded;
                    }
                }

                if (version != _loadVersion)
                {
                    return;
                }

                if (preview.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(preview.Local.Path))
                {
                    _image.Source = new BitmapImage(new Uri("file:///" + preview.Local.Path));
                    _state.Visibility = Visibility.Collapsed;
                }
                else
                {
                    _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText501");
                }
            }
            catch
            {
                if (version == _loadVersion)
                {
                    _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText501");
                }
            }
        }

        private async void Card_Tapped(object sender, Windows.UI.Xaml.Input.TappedRoutedEventArgs e)
        {
            if (_previewClosed || (_storyVideoFile == null && _storyPhotoFile == null) || _message == null)
            {
                return;
            }

            try
            {
                if (_storyPhotoFile != null && _storyVideoFile == null)
                {
                    await OpenPhotoStoryAsync();
                    return;
                }

                var file = _storyVideoFile;

                if (!file.Local.IsDownloadingCompleted && file.Local.CanBeDownloaded)
                {
                    _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText502");
                    _state.Visibility = Visibility.Visible;

                    File downloaded = null;
                    try
                    {
                        downloaded = await _message.ProtoService.SendAsync(
                            new DownloadFile(file.Id, 32, 0, 0, true)) as File;
                    }
                    catch { }

                    if (downloaded != null)
                    {
                        file = downloaded;
                        _storyVideoFile = downloaded;
                    }
                }

                if (_previewClosed) return;
                if ((!file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path)) &&
                    _storyOriginalVideoFile != null && _storyOriginalVideoFile.Id != file.Id)
                {
                    file = _storyOriginalVideoFile;
                    if (!file.Local.IsDownloadingCompleted && file.Local.CanBeDownloaded)
                        file = await _message.ProtoService.SendAsync(new DownloadFile(file.Id, 32, 0, 0, true)) as File ?? file;
                }
                if (_previewClosed) return;
                if (!file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path))
                {
                    _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText503");
                    _state.Visibility = Visibility.Visible;
                    return;
                }

                await OpenStoryVideoAsync(file.Local.Path);
            }
            catch
            {
                _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText504");
                _state.Visibility = Visibility.Visible;
            }
        }

        private async System.Threading.Tasks.Task OpenStoryVideoAsync(string path)
        {
                CloseStoryViewer();

                var storage = await StorageFile.GetFileFromPathAsync(path);
                if (_previewClosed) return;
                bool useDirectPlayer = false;
#if MOBILE
                useDirectPlayer = ApiInformation.IsTypePresent("Windows.UI.Xaml.Controls.MediaPlayerElement");
#endif
                if (!useDirectPlayer)
                {
                    _storyVideoStream = await storage.OpenAsync(FileAccessMode.Read);
                    if (_previewClosed) { _storyVideoStream.Dispose(); _storyVideoStream = null; return; }
                }

                var windowBounds = Window.Current.Bounds;
                var visibleBounds = ApplicationView.GetForCurrentView().VisibleBounds;

                var visibleWidth = visibleBounds.Width > 0
                    ? visibleBounds.Width
                    : windowBounds.Width;
                var visibleHeight = visibleBounds.Height > 0
                    ? visibleBounds.Height
                    : windowBounds.Height;

                var topInset = Math.Max(0, visibleBounds.Y - windowBounds.Y);
                var bottomInset = Math.Max(
                    0,
                    windowBounds.Height - topInset - visibleHeight);

                // Some Windows 10 Mobile builds don't expose the software
                // navigation bar in VisibleBounds. Keep a conservative fallback,
                // but only for the player SURFACE. The black popup root still
                // covers the whole window so no Telegram UI can peek through.
                if (windowBounds.Width <= 720 && bottomInset < 48)
                {
                    bottomInset = 48;
                }

                var surfaceHeight = Math.Max(
                    200,
                    windowBounds.Height - topInset - bottomInset);
                const double controlsHeight = 64;

                // On Mobile prefer the direct MediaPlayerElement path when it
                // exists. Do not initialize a second decoder on the hidden
                // legacy element while the direct player opens.
                _storyViewer = new MediaElement
                {
                    Width = visibleWidth,
                    Height = Math.Max(100, surfaceHeight - controlsHeight),
                    AutoPlay = !useDirectPlayer,
                    AreTransportControlsEnabled = false,
                    Stretch = Stretch.Uniform
                };
                _storyVideoPath = path;
                if (!useDirectPlayer)
                    _storyViewer.SetSource(_storyVideoStream, string.IsNullOrEmpty(storage.ContentType) ? "video/mp4" : storage.ContentType);
                _storyViewer.MediaOpened += StoryViewer_MediaOpened;
                _storyViewer.MediaEnded += StoryViewer_MediaEnded;
                _storyViewer.MediaFailed += StoryViewer_MediaFailed;

                _storyPlayPause = new Button
                {
                    Content = "❚❚",
                    Width = 44,
                    Height = 40,
                    Padding = new Thickness(0),
                    Margin = new Thickness(8, 0, 4, 0),
                    Background = new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0)),
                    Foreground = new SolidColorBrush(Colors.White),
                    VerticalAlignment = VerticalAlignment.Center
                };
                _storyPlayPause.Click += StoryPlayPause_Click;

                _storySeek = new Slider
                {
                    Minimum = 0,
                    Maximum = 1,
                    Value = 0,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 8, 0),
                    MinWidth = 120,
                    Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0x4C, 0xAF, 0xF7))
                };
                _storySeek.ValueChanged += StorySeek_ValueChanged;

                _storyTime = new TextBlock
                {
                    Text = "0:00 / 0:00",
                    Foreground = new SolidColorBrush(Colors.White),
                    FontSize = 12,
                    Width = 82,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                };

                var controls = new Grid
                {
                    Height = controlsHeight,
                    Background = new SolidColorBrush(Color.FromArgb(0xDD, 0, 0, 0)),
                    Padding = new Thickness(6, 6, 8, 8)
                };
                controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                controls.ColumnDefinitions.Add(new ColumnDefinition());
                controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Grid.SetColumn(_storyPlayPause, 0);
                Grid.SetColumn(_storySeek, 1);
                Grid.SetColumn(_storyTime, 2);
                controls.Children.Add(_storyPlayPause);
                controls.Children.Add(_storySeek);
                controls.Children.Add(_storyTime);

                var close = new Button
                {
                    Content = "✕",
                    Width = 48,
                    Height = 48,
                    FontSize = 22,
                    Padding = new Thickness(0),
                    Margin = new Thickness(12, 8, 12, 12),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Background = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)),
                    Foreground = new SolidColorBrush(Colors.White)
                };
                close.Click += (s, args) => CloseStoryViewer();

                // Full-window black root prevents the underlying chat/composer
                // from being visible in any inset area.
                var root = new Grid
                {
                    Width = windowBounds.Width,
                    Height = windowBounds.Height,
                    Background = new SolidColorBrush(Colors.Black)
                };

                // Interactive viewer surface lives only in the non-occluded area.
                var surface = new Grid
                {
                    Width = visibleWidth,
                    Height = surfaceHeight,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(
                        Math.Max(0, visibleBounds.X - windowBounds.X),
                        topInset,
                        0,
                        0),
                    Background = new SolidColorBrush(Colors.Black)
                };
                surface.RowDefinitions.Add(new RowDefinition());
                surface.RowDefinitions.Add(new RowDefinition { Height = new GridLength(controlsHeight) });

                Grid.SetRow(_storyViewer, 0);
                Grid.SetRow(controls, 1);
                Grid.SetRowSpan(close, 2);

                surface.Children.Add(_storyViewer);
                _storySoftwareViewer = new AnimationView
                {
                    AutoPlay = true,
                    IsLoopingEnabled = true,
                    UseStoryPlaybackCadence = true,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Visibility = Visibility.Collapsed
                };
                _storySoftwareViewer.FirstFrameRendered += StorySoftwareViewer_FirstFrameRendered;
                Grid.SetRow(_storySoftwareViewer, 0);
                surface.Children.Add(_storySoftwareViewer);
                // Keep the already loaded card poster over the software surface until
                // the decoder produces a frame. The visible CanvasControl must still
                // initialize before Source is assigned on Windows 10 Mobile.
                _storyPlaceholder = new Image
                {
                    Source = _image.Source,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    IsHitTestVisible = false,
                    Visibility = _image.Source == null ? Visibility.Collapsed : Visibility.Visible
                };
                Grid.SetRow(_storyPlaceholder, 0);
                surface.Children.Add(_storyPlaceholder);
                surface.Children.Add(controls);
                surface.Children.Add(close);

                var storyHeader = CreateStoryHeader();
                Grid.SetRow(storyHeader, 0);
                surface.Children.Add(storyHeader);

                var storyCaption = CreateStoryCaption();
                if (storyCaption != null)
                {
                    Grid.SetRow(storyCaption, 0);
                    surface.Children.Add(storyCaption);
                }

                var storyActions = CreateStoryActions();
                Grid.SetRow(storyActions, 0);
                surface.Children.Add(storyActions);

                root.Children.Add(surface);

                if (_message != null && _posterChatId != 0 && _storyId != 0)
                    _message.ProtoService.Send(new OpenStory(_posterChatId, _storyId));

                _storyPopup = new Popup
                {
                    IsLightDismissEnabled = false,
                    Child = root,
                    HorizontalOffset = 0,
                    VerticalOffset = 0,
                    IsOpen = true
                };
                AttachStoryBackHandler();

                if (useDirectPlayer)
                    _ = TryStartDirectStoryPlayerAsync(_storyViewer);
                else
                    _ = WatchStoryPlatformOpenAsync(_storyViewer);

                _state.Visibility = Visibility.Collapsed;
        }

#if AMUGRAM_STORY_BENCHMARK
        // Exercise the real popup, player and lifecycle using a packaged local
        // fixture. No message or TDLib request is involved.
        internal async System.Threading.Tasks.Task OpenDiagnosticVideoAsync(string path)
        {
            if (_message != null) throw new InvalidOperationException("Diagnostic viewer requires no message");
            await OpenStoryVideoAsync(path);
            if (_storyViewer != null) await TryStartDirectStoryPlayerAsync(_storyViewer);
            var ready = System.Diagnostics.Stopwatch.StartNew();
            while (_storyViewer != null && !_storyDirectReady && !_storySoftwareVisible && ready.ElapsedMilliseconds < 5000)
                await System.Threading.Tasks.Task.Delay(100);
        }

        internal string DiagnosticPlaybackState
        {
            get
            {
                if (_storySoftwareVisible) return "software position=" + _storyFallbackClock.Elapsed.TotalSeconds;
                if (!_storyDirectReady || _storyDirectPlayer == null) return "direct-not-ready";
                var session = _storyDirectPlayer.PlaybackSession;
                return "direct " + session.NaturalVideoWidth + "x" + session.NaturalVideoHeight +
                    " position=" + session.Position.TotalSeconds + " state=" + session.PlaybackState;
            }
        }
#endif

        private async System.Threading.Tasks.Task OpenPhotoStoryAsync()
        {
            var file = _storyPhotoFile;
            if (_previewClosed || file == null || _message == null)
            {
                return;
            }

            if (!file.Local.IsDownloadingCompleted && file.Local.CanBeDownloaded)
            {
                _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText505");
                _state.Visibility = Visibility.Visible;

                var downloaded = await _message.ProtoService.SendAsync(
                    new DownloadFile(file.Id, 32, 0, 0, true)) as File;

                if (downloaded != null)
                {
                    file = downloaded;
                    _storyPhotoFile = downloaded;
                }
            }

            if (_previewClosed) return;
            if (!file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path))
            {
                _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText506");
                _state.Visibility = Visibility.Visible;
                return;
            }

            CloseStoryViewer();

            var windowBounds = Window.Current.Bounds;
            var visibleBounds = ApplicationView.GetForCurrentView().VisibleBounds;
            var visibleWidth = visibleBounds.Width > 0 ? visibleBounds.Width : windowBounds.Width;
            var visibleHeight = visibleBounds.Height > 0 ? visibleBounds.Height : windowBounds.Height;
            var topInset = Math.Max(0, visibleBounds.Y - windowBounds.Y);
            var bottomInset = Math.Max(0, windowBounds.Height - topInset - visibleHeight);

            if (windowBounds.Width <= 720 && bottomInset < 48)
            {
                bottomInset = 48;
            }

            var surfaceHeight = Math.Max(200, windowBounds.Height - topInset - bottomInset);

            var photo = new Image
            {
                Source = new BitmapImage(new Uri("file:///" + file.Local.Path)),
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };

            var close = new Button
            {
                Content = "✕",
                Width = 48,
                Height = 48,
                FontSize = 22,
                Padding = new Thickness(0),
                Margin = new Thickness(12, 8, 12, 12),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)),
                Foreground = new SolidColorBrush(Colors.White)
            };
            close.Click += (s, args) => CloseStoryViewer();

            var root = new Grid
            {
                Width = windowBounds.Width,
                Height = windowBounds.Height,
                Background = new SolidColorBrush(Colors.Black)
            };

            var surface = new Grid
            {
                Width = visibleWidth,
                Height = surfaceHeight,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(
                    Math.Max(0, visibleBounds.X - windowBounds.X),
                    topInset,
                    0,
                    0),
                Background = new SolidColorBrush(Colors.Black)
            };

            surface.Children.Add(photo);
            surface.Children.Add(CreateStoryHeader());

            var storyCaption = CreateStoryCaption();
            if (storyCaption != null)
            {
                surface.Children.Add(storyCaption);
            }

            surface.Children.Add(CreateStoryActions());
            surface.Children.Add(close);
            root.Children.Add(surface);

            _message.ProtoService.Send(new OpenStory(_posterChatId, _storyId));

            _storyPopup = new Popup
            {
                IsLightDismissEnabled = false,
                Child = root,
                HorizontalOffset = 0,
                VerticalOffset = 0,
                IsOpen = true
            };
            AttachStoryBackHandler();

            _state.Visibility = Visibility.Collapsed;
        }

        private FrameworkElement CreateStoryHeader()
        {
            var panel = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(8, 8, 8, 0)
            };

            var title = new Button
            {
                Content = _title.Text,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 112, 0),
                Padding = new Thickness(10, 4, 10, 4),
                MaxWidth = 280,
                Foreground = new SolidColorBrush(Colors.White),
                Background = new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0)),
                FontWeight = Windows.UI.Text.FontWeights.SemiBold
            };
            title.Click += StoryAuthor_Click;
            panel.Children.Add(title);

            var more = new Button
            {
                Content = "…",
                Width = 48,
                Height = 48,
                FontSize = 24,
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 52, 0),
                Foreground = new SolidColorBrush(Colors.White),
                Background = new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0))
            };

            var flyout = new MenuFlyout();

            var profile = new MenuFlyoutItem
            {
                Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText507")
            };
            profile.Click += StoryAuthor_Click;
            flyout.Items.Add(profile);

            if (_storyCanBeForwarded)
            {
                var forward = new MenuFlyoutItem
                {
                    Text = Amugram.Services.LocaleService.Current.GetString("Additional.StoryForward")
                };
                forward.Click += StoryShare_Click;
                flyout.Items.Add(forward);
            }

            if (_storyCanReply)
            {
                var reply = new MenuFlyoutItem
                {
                    Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText508")
                };
                reply.Click += StoryReply_Click;
                flyout.Items.Add(reply);
            }

            more.Flyout = flyout;
            panel.Children.Add(more);

            return panel;
        }

        private async void StoryShare_Click(object sender, RoutedEventArgs e)
        {
            if (_message == null || !_storyCanBeForwarded || _posterChatId == 0 || _storyId == 0)
            {
                return;
            }

            var service = _message.ProtoService;
            var posterChatId = _posterChatId;
            var storyId = _storyId;

            try
            {
                var targets = await SharePopup.PickChatsAsync(
                    Strings.Resources.ShareSendTo,
                    new long[0],
                    Amugram.Collections.SearchChatsType.All);
                if (targets == null || targets.Count == 0)
                {
                    return;
                }

                var failures = new System.Collections.Generic.List<string>();
                var sent = 0;
                foreach (var target in targets)
                {
                    try
                    {
                        var response = await service.SendAsync(new SendMessage(
                            target.Id,
                            null,
                            null,
                            TdExtensions.CreateLegacyMessageSendOptions(false, false, null),
                            null,
                            new InputMessageStory(posterChatId, storyId)));
                        if (response is Error error)
                        {
                            failures.Add(target.Title + ": " + error.Message);
                        }
                        else if (response is Message)
                        {
                            sent++;
                        }
                        else
                        {
                            failures.Add(target.Title + ": " + (response?.GetType().Name ?? "No response"));
                        }
                    }
                    catch (Exception ex)
                    {
                        failures.Add(target.Title + ": " + ex.Message);
                    }
                }

                if (failures.Count > 0)
                {
                    await MessagePopup.ShowAsync(
                        (sent > 0 ? sent + "/" + targets.Count + ". " : string.Empty)
                            + Amugram.Services.LocaleService.Current.GetString("Additional.StoryForwardFailed") + failures[0],
                        Strings.Resources.Forward,
                        Strings.Resources.OK);
                    return;
                }

                CloseStoryViewer();
                await MessagePopup.ShowAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.StoryForwarded"),
                    Strings.Resources.Forward,
                    Strings.Resources.OK);
            }
            catch (Exception ex)
            {
                await MessagePopup.ShowAsync(ex.Message, Strings.Resources.Forward, Strings.Resources.OK);
            }
        }

        private FrameworkElement CreateStoryCaption()
        {
            var text = _caption?.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var captionBlock = new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(Colors.White),
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 120
            };
            // Keep normal caption prose on the platform's stock XAML font and
            // apply the selected emoji face only to actual emoji sequences.
            EmojiFontFallback.ApplySelectedEmoji(captionBlock, text);

            return new Border
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(12, 0, 12, 68),
                Padding = new Thickness(10, 7, 10, 7),
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)),
                Child = captionBlock
            };
        }

        private FrameworkElement CreateStoryActions()
        {
            var panel = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(12, 0, 12, string.IsNullOrWhiteSpace(_caption?.Text) ? 12 : 132)
            };

            var reaction = new Button
            {
                Content = _storyChosenReaction != null ? "♥" : "♡",
                Width = 52,
                Height = 44,
                FontSize = 24,
                Margin = new Thickness(4),
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = new SolidColorBrush(Color.FromArgb(0x88, 0, 0, 0)),
                Foreground = new SolidColorBrush(_storyChosenReaction != null
                    ? Color.FromArgb(0xFF, 0xFF, 0x5A, 0x5F)
                    : Colors.White)
            };
            reaction.Click += StoryReaction_Click;
            panel.Children.Add(reaction);

            if (_storyCanReply)
            {
                var reply = new Button
                {
                    Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText508"),
                    Height = 44,
                    Margin = new Thickness(4),
                    Padding = new Thickness(14, 0, 14, 0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Background = new SolidColorBrush(Color.FromArgb(0x88, 0, 0, 0)),
                    Foreground = new SolidColorBrush(Colors.White)
                };
                reply.Click += StoryReply_Click;
                panel.Children.Add(reply);
            }

            return panel;
        }


        private async void LoadDefaultStoryReaction()
        {
            if (_message == null || _storyDefaultReaction != null)
            {
                return;
            }

            try
            {
                var response = await _message.ProtoService.SendAsync(new GetStoryAvailableReactions(8));
                var lists = new[] { "TopReactions", "PopularReactions", "RecentReactions" };

                foreach (var listName in lists)
                {
                    var raw = GetProperty(response, listName) as System.Collections.IEnumerable;
                    if (raw == null)
                    {
                        continue;
                    }

                    foreach (var item in raw)
                    {
                        var type = item as ReactionType ?? GetProperty(item, "Type") as ReactionType ?? GetProperty(item, "ReactionType") as ReactionType;
                        if (type != null)
                        {
                            _storyDefaultReaction = type;
                            return;
                        }
                    }
                }
            }
            catch
            {
            }

            // Heart is the safe W10M fallback if TDLib doesn't expose a list.
            _storyDefaultReaction = new ReactionTypeEmoji("❤");
        }

        private async void StoryReaction_Click(object sender, RoutedEventArgs e)
        {
            if (_storyReactionBusy || _message == null || _posterChatId == 0 || _storyId == 0)
            {
                return;
            }

            var button = sender as Button;
            var previous = _storyChosenReaction;
            var next = previous == null
                ? (_storyDefaultReaction ?? new ReactionTypeEmoji("❤"))
                : null;

            _storyReactionBusy = true;

            // Optimistic UI: react on the first tap. If TDLib rejects the
            // request, restore the previous state below.
            _storyChosenReaction = next;
            if (button != null)
            {
                button.IsEnabled = false;
                button.Content = next != null ? "♥" : "♡";
                button.Foreground = new SolidColorBrush(next != null
                    ? Color.FromArgb(0xFF, 0xFF, 0x5A, 0x5F)
                    : Colors.White);
            }

            try
            {
                var response = await _message.ProtoService.SendAsync(
                    new SetStoryReaction(_posterChatId, _storyId, next, true));

                if (!(response is Ok))
                {
                    _storyChosenReaction = previous;
                    if (button != null)
                    {
                        button.Content = previous != null ? "♥" : "♡";
                        button.Foreground = new SolidColorBrush(previous != null
                            ? Color.FromArgb(0xFF, 0xFF, 0x5A, 0x5F)
                            : Colors.White);
                    }
                }
            }
            catch
            {
                _storyChosenReaction = previous;
                if (button != null)
                {
                    button.Content = previous != null ? "♥" : "♡";
                    button.Foreground = new SolidColorBrush(previous != null
                        ? Color.FromArgb(0xFF, 0xFF, 0x5A, 0x5F)
                        : Colors.White);
                }
            }
            finally
            {
                _storyReactionBusy = false;
                if (button != null)
                {
                    button.IsEnabled = true;
                }
            }
        }

        private async void StoryReply_Click(object sender, RoutedEventArgs e)
        {
            if (_message == null || !_storyCanReply || _posterChatId == 0 || _storyId == 0)
            {
                return;
            }

            var service = _message.ProtoService;
            var poster = _posterChatId;
            var storyId = _storyId;
            var input = new TextBox
            {
                PlaceholderText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText509"),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinWidth = 260,
                MaxHeight = 160
            };

            var dialog = new ContentDialog
            {
                Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText510"),
                Content = input,
                PrimaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText362"),
                CloseButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText485")
            };

            var result = await dialog.ShowQueuedAsync();
            var text = (input.Text ?? string.Empty).Trim();

            if (result != ContentDialogResult.Primary || text.Length == 0)
            {
                return;
            }

            try
            {
                var formatted = new FormattedText(text, new TextEntity[0]);
                var response = await service.SendAsync(new SendMessage(
                    poster,
                    null,
                    new InputMessageReplyToStory(poster, storyId),
                    Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null),
                    null,
                    Amugram.Common.TdExtensions.CreateLegacyInputMessageText(formatted, false, false)));
                if (response is Error error) throw new InvalidOperationException(error.Message);

                CloseStoryViewer();
            }
            catch (Exception ex)
            {
                _state.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText511");
                _state.Visibility = Visibility.Visible;
                await Amugram.Controls.MessagePopup.ShowAsync(ex.Message, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText509"), Strings.Resources.OK);
            }
        }

        private void StoryAuthor_Click(object sender, RoutedEventArgs e)
        {
            if (_message?.Delegate is Amugram.ViewModels.DialogViewModel dialog && _posterChatId != 0)
            {
                CloseStoryViewer();
                dialog.OpenChat(_posterChatId, true);
            }
        }

        private void StoryViewer_MediaOpened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(sender, _storyViewer) || _storyDirectAttempted) return;
            if (_storyViewer != null &&
                _storyViewer.NaturalVideoWidth <= 0 &&
                _storyViewer.NaturalVideoHeight <= 0 &&
                _storySoftwareViewer != null &&
                !string.IsNullOrEmpty(_storyVideoPath))
            {
                _ = TryStartDirectStoryPlayerAsync(_storyViewer);
                return;
            }

            if (_storyPlaceholder != null) _storyPlaceholder.Visibility = Visibility.Collapsed;
            StartStoryPositionUpdates();
        }

        private void StartStoryPositionUpdates()
        {

            if (_storySeek != null)
            {
                var durationSeconds = _storyDurationSeconds;

                if (durationSeconds <= 0 && _storyDirectReady)
                {
                    var natural = _storyDirectPlayer.PlaybackSession.NaturalDuration.TotalSeconds;
                    if (natural > 0 && natural < 21600) durationSeconds = natural;
                }

                if (durationSeconds <= 0 &&
                    _storyViewer?.NaturalDuration.HasTimeSpan == true)
                {
                    var natural = _storyViewer.NaturalDuration.TimeSpan.TotalSeconds;

                    // Some old W10M media stacks report file-time/tick-like garbage
                    // for Telegram story clips. Only accept a plausible fallback.
                    if (natural > 0 && natural < 21600)
                    {
                        durationSeconds = natural;
                    }
                }

                if (durationSeconds <= 0)
                {
                    durationSeconds = 1;
                }

                _storySeek.Maximum = durationSeconds;
            }

            UpdateStoryPosition();

            if (_storyPositionTimer == null)
            {
                _storyPositionTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(250)
                };
                _storyPositionTimer.Tick += StoryPositionTimer_Tick;
            }

            _storyPositionTimer.Start();
        }

        private async System.Threading.Tasks.Task WatchStoryPlatformOpenAsync(MediaElement viewer)
        {
            await System.Threading.Tasks.Task.Delay(2500);
            if (!_previewClosed && ReferenceEquals(viewer, _storyViewer) && !_storyDirectAttempted &&
                viewer.NaturalVideoWidth <= 0 && viewer.NaturalVideoHeight <= 0)
            {
                Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.PlatformTimeout);
                await TryStartDirectStoryPlayerAsync(viewer);
            }
        }

        private async System.Threading.Tasks.Task TryStartDirectStoryPlayerAsync(MediaElement viewer)
        {
            if (_previewClosed || !ReferenceEquals(viewer, _storyViewer) || _storyDirectAttempted) return;
            _storyDirectAttempted = true;
            if (!ApiInformation.IsTypePresent("Windows.UI.Xaml.Controls.MediaPlayerElement") ||
                string.IsNullOrEmpty(_storyVideoPath))
            {
                Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.DirectUnavailable);
                StartSoftwareStoryFallback();
                return;
            }

            try
            {
                var file = await StorageFile.GetFileFromPathAsync(_storyVideoPath);
                if (_previewClosed || !ReferenceEquals(viewer, _storyViewer)) return;
                var parent = viewer.Parent as Panel;
                if (parent == null) { StartSoftwareStoryFallback(); return; }
                _storyDirectSource = MediaSource.CreateFromStorageFile(file);
                _storyDirectPlayer = new MediaPlayer { AutoPlay = false };
                _storyDirectPlayer.MediaOpened += DirectStory_MediaOpened;
                _storyDirectPlayer.MediaEnded += DirectStory_MediaEnded;
                _storyDirectPlayer.MediaFailed += DirectStory_MediaFailed;
                _storyDirectViewer = new MediaPlayerElement
                {
                    Width = viewer.Width,
                    Height = viewer.Height,
                    AreTransportControlsEnabled = false,
                    Stretch = Stretch.Uniform
                };
                Grid.SetRow(_storyDirectViewer, Grid.GetRow(viewer));
                _storyDirectViewer.SetMediaPlayer(_storyDirectPlayer);
                parent.Children.Insert(parent.Children.IndexOf(viewer) + 1, _storyDirectViewer);
                viewer.MediaOpened -= StoryViewer_MediaOpened;
                viewer.MediaEnded -= StoryViewer_MediaEnded;
                viewer.MediaFailed -= StoryViewer_MediaFailed;
                try { viewer.Stop(); } catch { }
                viewer.Visibility = Visibility.Collapsed;
                var direct = _storyDirectPlayer;
                direct.Source = _storyDirectSource;
                Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.DirectStart, direct);
                direct.Play();
                // W10M can deliver MediaOpened before the video dimensions are
                // populated. Give the platform decoder time to publish them
                // before replacing it with the much slower software decoder.
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    await System.Threading.Tasks.Task.Delay(500);
                    if (!ReferenceEquals(direct, _storyDirectPlayer) || _storyDirectReady) return;
                    if (TryMarkDirectStoryReady(direct)) return;
                }
                if (ReferenceEquals(direct, _storyDirectPlayer) && !_storyDirectReady)
                {
                    Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.DirectTimeout, direct);
                    StartSoftwareStoryFallback();
                }
            }
            catch (Exception ex)
            {
                Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.DirectException, exception: ex);
                if (ReferenceEquals(viewer, _storyViewer)) StartSoftwareStoryFallback();
            }
        }

        private bool TryMarkDirectStoryReady(MediaPlayer player)
        {
            if (_previewClosed || !ReferenceEquals(player, _storyDirectPlayer) || _storySoftwareViewer?.Source != null)
                return false;
            if (_storyDirectReady) return true;
            var session = player.PlaybackSession;
            if (session.NaturalVideoWidth == 0 || session.NaturalVideoHeight == 0) return false;
            _storyDirectReady = true;
            if (_storyPlaceholder != null) _storyPlaceholder.Visibility = Visibility.Collapsed;
            StartStoryPositionUpdates();
            return true;
        }

        private void DirectStory_MediaOpened(MediaPlayer sender, object args)
        {
            _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (!ReferenceEquals(sender, _storyDirectPlayer) || _storySoftwareViewer?.Source != null) return;
                Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.DirectOpened, sender);
                TryMarkDirectStoryReady(sender);
            });
        }

        private void DirectStory_MediaEnded(MediaPlayer sender, object args)
        {
            _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (ReferenceEquals(sender, _storyDirectPlayer) && _storyDirectReady) CloseStoryViewer();
            });
        }

        private void DirectStory_MediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
        {
            _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (ReferenceEquals(sender, _storyDirectPlayer))
                {
                    Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.DirectFailed, sender, args);
                    StartSoftwareStoryFallback();
                }
            });
        }

        private void StartSoftwareStoryFallback()
        {
            if (_previewClosed || _storySoftwareViewer == null || string.IsNullOrEmpty(_storyVideoPath) ||
                _storySoftwareViewer.Source != null) return;
            Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.SoftwareStart);
            _storyFallbackOffset = _storyDirectReady
                ? Math.Max(0, _storyDirectPlayer.PlaybackSession.Position.TotalSeconds) : 0;
            _storyDirectReady = false;
            if (_storyViewer != null)
            {
                _storyViewer.MediaOpened -= StoryViewer_MediaOpened;
                _storyViewer.MediaEnded -= StoryViewer_MediaEnded;
                _storyViewer.MediaFailed -= StoryViewer_MediaFailed;
                try { _storyViewer.Stop(); } catch { }
                _storyViewer.Visibility = Visibility.Collapsed;
            }
            ReleaseDirectStoryPlayer();
            try
            {
                _storySoftwareViewer.Visibility = Visibility.Visible;
                _storySoftwareViewer.Source = new Uri("file:///" + _storyVideoPath.Replace("\\", "/"));
                Amugram.Common.MediaTrace.Write("stories.viewer.decoder", "state=software-fallback-start");
            }
            catch (Exception ex)
            {
                Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.SoftwareFailed, exception: ex);
                Amugram.Common.MediaTrace.Write("stories.viewer.decoder", "state=software-fallback-start-failed,error=" + ex.GetType().Name);
            }
        }

        private void StorySoftwareViewer_FirstFrameRendered(object sender, EventArgs e)
        {
            if (_previewClosed || !ReferenceEquals(sender, _storySoftwareViewer)) return;

            Amugram.Common.StoryPlaybackTrace.Record(Amugram.Common.StoryPlaybackTrace.Stage.SoftwareFirstFrame);
            _storySoftwareVisible = true;
            _storySoftwarePaused = false;
            if (_storyFallbackOffset > 0)
                _storySoftwareViewer.SeekToMilliseconds((long)(_storyFallbackOffset * 1000));
            _storyFallbackClock.Restart();
            _storySoftwareViewer.Visibility = Visibility.Visible;
            if (_storyPlaceholder != null) _storyPlaceholder.Visibility = Visibility.Collapsed;
            if (_storyPlayPause != null) _storyPlayPause.Content = "❚❚";
            StartStoryPositionUpdates();
            Amugram.Common.MediaTrace.Write("stories.viewer.decoder", "state=software-fallback-first-frame");
        }

        private void StoryPositionTimer_Tick(object sender, object e)
        {
            if (_storySoftwareVisible && _storyDurationSeconds > 0 &&
                _storyFallbackOffset + _storyFallbackClock.Elapsed.TotalSeconds >= _storyDurationSeconds)
            {
                CloseStoryViewer();
                return;
            }
            UpdateStoryPosition();
        }

        private void UpdateStoryPosition()
        {
            if (_storyViewer == null)
            {
                return;
            }

            var position = _storySoftwareVisible
                ? TimeSpan.FromSeconds(_storyFallbackOffset + _storyFallbackClock.Elapsed.TotalSeconds)
                : _storyDirectReady ? _storyDirectPlayer.PlaybackSession.Position : _storyViewer.Position;
            var durationSeconds = _storyDurationSeconds;

            if (durationSeconds <= 0 && _storySeek != null)
            {
                durationSeconds = _storySeek.Maximum;
            }

            if (durationSeconds <= 0)
            {
                durationSeconds = Math.Max(1, position.TotalSeconds);
            }

            var duration = TimeSpan.FromSeconds(durationSeconds);

            if (_storySeek != null)
            {
                _updatingStorySeek = true;
                _storySeek.Maximum = Math.Max(1, durationSeconds);
                _storySeek.Value = Math.Max(0, Math.Min(durationSeconds, position.TotalSeconds));
                _updatingStorySeek = false;
            }

            if (_storyTime != null)
            {
                _storyTime.Text = FormatStoryTime(position) + " / " + FormatStoryTime(duration);
            }
        }

        private void StorySeek_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (_updatingStorySeek || _storyViewer == null ||
                (_storyDirectAttempted && !_storyDirectReady && !_storySoftwareVisible))
            {
                return;
            }

            var duration = _storyDurationSeconds > 0
                ? _storyDurationSeconds
                : (_storySeek?.Maximum ?? 0);

            if (duration <= 0)
            {
                return;
            }

            var seconds = Math.Max(0, Math.Min(duration, e.NewValue));

            try
            {
                if (_storySoftwareVisible)
                {
                    _storyFallbackOffset = seconds;
                    _storyFallbackClock.Reset();
                    if (!_storySoftwarePaused) _storyFallbackClock.Start();
                    _storySoftwareViewer?.SeekToMilliseconds((long)(seconds * 1000));
                }
                else if (_storyDirectReady)
                    _storyDirectPlayer.PlaybackSession.Position = TimeSpan.FromSeconds(seconds);
                else
                    _storyViewer.Position = TimeSpan.FromSeconds(seconds);
                UpdateStoryPosition();
            }
            catch
            {
            }
        }

        private void StoryPlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (_storyViewer == null || (_storyDirectAttempted && !_storyDirectReady && !_storySoftwareVisible))
            {
                return;
            }

            if (_storySoftwareVisible)
            {
                if (!_storySoftwarePaused)
                {
                    _storySoftwareViewer.Pause();
                    _storyFallbackClock.Stop();
                    _storySoftwarePaused = true;
                    UpdateStoryPosition();
                    _storyPositionTimer?.Stop();
                    if (_storyPlayPause != null) _storyPlayPause.Content = "▶";
                }
                else
                {
                    _storySoftwareViewer.Play();
                    _storyFallbackClock.Start();
                    _storySoftwarePaused = false;
                    _storyPositionTimer?.Start();
                    if (_storyPlayPause != null) _storyPlayPause.Content = "❚❚";
                }
            }
            else if (_storyDirectReady)
            {
                if (_storyDirectPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Playing)
                {
                    _storyDirectPlayer.Pause();
                    UpdateStoryPosition();
                    _storyPositionTimer?.Stop();
                    _storyPlayPause.Content = "▶";
                }
                else
                {
                    _storyDirectPlayer.Play();
                    _storyPositionTimer?.Start();
                    _storyPlayPause.Content = "❚❚";
                }
            }
            else if (_storyViewer.CurrentState == MediaElementState.Playing)
            {
                _storyViewer.Pause();
                UpdateStoryPosition();
                _storyPositionTimer?.Stop();
                if (_storyPlayPause != null)
                {
                    _storyPlayPause.Content = "▶";
                }
            }
            else
            {
                _storyViewer.Play();
                _storyPositionTimer?.Start();
                if (_storyPlayPause != null)
                {
                    _storyPlayPause.Content = "❚❚";
                }
            }
        }

        private static string FormatStoryTime(TimeSpan value)
        {
            if (value.TotalHours >= 1)
            {
                return string.Format("{0}:{1:00}:{2:00}", (int)value.TotalHours, value.Minutes, value.Seconds);
            }

            return string.Format("{0}:{1:00}", (int)value.TotalMinutes, value.Seconds);
        }

        private void StoryViewer_MediaEnded(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, _storyViewer) && !_storyDirectAttempted) CloseStoryViewer();
        }

        private void StoryViewer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            if (ReferenceEquals(sender, _storyViewer) && !_storyDirectAttempted)
                _ = TryStartDirectStoryPlayerAsync(_storyViewer);
        }

        public void ClosePreview()
        {
            _previewClosed = true;
            ++_loadVersion;
            CloseStoryViewer();
        }

        private void ReleaseDirectStoryPlayer()
        {
            var player = _storyDirectPlayer;
            var source = _storyDirectSource;
            var viewer = _storyDirectViewer;
            _storyDirectPlayer = null;
            _storyDirectSource = null;
            _storyDirectViewer = null;
            _storyDirectReady = false;

            if (player != null)
            {
                player.MediaOpened -= DirectStory_MediaOpened;
                player.MediaEnded -= DirectStory_MediaEnded;
                player.MediaFailed -= DirectStory_MediaFailed;
                try { player.Pause(); } catch { }
                try { player.Source = null; } catch { }
            }
            if (viewer != null)
            {
                try { viewer.SetMediaPlayer(null); } catch { }
                try { (viewer.Parent as Panel)?.Children.Remove(viewer); } catch { }
            }
            try { player?.Dispose(); } catch { }
            try { source?.Dispose(); } catch { }
        }
        private void AttachStoryBackHandler()
        {
            if (_storyBackHandlerAttached) return;
            Amugram.Navigation.BootStrapper.BackRequested += StoryViewer_BackRequested;
            _storyBackHandlerAttached = true;
        }

        private void StoryViewer_BackRequested(object sender, Amugram.Common.HandledRoutedEventArgs args)
        {
            if (_storyPopup?.IsOpen != true) return;
            args.Handled = true;
            CloseStoryViewer();
        }

        private void CloseStoryViewer()
        {
            if (_storyBackHandlerAttached)
            {
                Amugram.Navigation.BootStrapper.BackRequested -= StoryViewer_BackRequested;
                _storyBackHandlerAttached = false;
            }

            if (_message != null && _posterChatId != 0 && _storyId != 0 && _storyPopup?.IsOpen == true)
            {
                _message.ProtoService.Send(new CloseStory(_posterChatId, _storyId));
            }

            try
            {
                if (_storySoftwareViewer != null)
                {
                    _storySoftwareViewer.FirstFrameRendered -= StorySoftwareViewer_FirstFrameRendered;
                    _storySoftwareViewer.Dispose();
                }
                if (_storyViewer != null)
                {
                    _storyViewer.Stop();
                    _storyViewer.MediaOpened -= StoryViewer_MediaOpened;
                    _storyViewer.MediaEnded -= StoryViewer_MediaEnded;
                    _storyViewer.MediaFailed -= StoryViewer_MediaFailed;
                }
            }
            catch
            {
            }

            ReleaseDirectStoryPlayer();
            _storyDirectAttempted = false;
            _storyDirectReady = false;
            _storyFallbackClock.Reset();
            _storyFallbackOffset = 0;

            if (_storyPopup != null)
            {
                _storyPopup.IsOpen = false;
                _storyPopup.Child = null;
            }

            try
            {
                _storyVideoStream?.Dispose();
            }
            catch
            {
            }

            if (_storyPositionTimer != null)
            {
                _storyPositionTimer.Stop();
            }

            if (_storySeek != null)
            {
                _storySeek.ValueChanged -= StorySeek_ValueChanged;
            }

            if (_storyPlayPause != null)
            {
                _storyPlayPause.Click -= StoryPlayPause_Click;
            }

            _storyVideoStream = null;
            _storyViewer = null;
            _storySoftwareViewer = null;
            _storyPlaceholder = null;
            _storyVideoPath = null;
            _storySoftwareVisible = false;
            _storySoftwarePaused = false;
            _storyPopup = null;
            _storySeek = null;
            _storyTime = null;
            _storyPlayPause = null;
        }

        private static object GetProperty(object value, string name)
        {
            if (value == null)
            {
                return null;
            }

            try
            {
                return value.GetType().GetRuntimeProperty(name)?.GetValue(value);
            }
            catch
            {
                return null;
            }
        }

        private static bool GetBoolean(object value, string name)
        {
            var raw = GetProperty(value, name);
            if (raw == null)
            {
                return false;
            }

            try
            {
                return Convert.ToBoolean(raw);
            }
            catch
            {
                return false;
            }
        }

        private static long GetInt64(object value, string name)
        {
            var raw = GetProperty(value, name);
            if (raw == null)
            {
                return 0;
            }

            try
            {
                return Convert.ToInt64(raw);
            }
            catch
            {
                return 0;
            }
        }
    }
}
