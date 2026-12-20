using System;
using System.Reflection;
using Telegram.Td.Api;
using Unigram.Common;
using Unigram.ViewModels;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Unigram.Controls.Messages.Content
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
        private Popup _storyPopup;
        private MediaElement _storyViewer;
        private IRandomAccessStream _storyVideoStream;
        private DispatcherTimer _storyPositionTimer;
        private Slider _storySeek;
        private TextBlock _storyTime;
        private Button _storyPlayPause;
        private bool _updatingStorySeek;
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
                Text = "Загрузка истории…",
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
            _message = message;
            CloseStoryViewer();
            _storyVideoFile = null;
            _storyDurationSeconds = 0;
            _image.Source = null;
            _caption.Text = string.Empty;
            _videoBadge.Visibility = Visibility.Collapsed;
            _state.Text = "Загрузка истории…";
            _state.Visibility = Visibility.Visible;

            if (message?.Content == null || message.Content.GetType().Name != "MessageStory")
            {
                return;
            }

            _posterChatId = GetInt64(message.Content, "StoryPosterChatId");
            _storyId = (int)GetInt64(message.Content, "StoryId");
            var version = ++_loadVersion;

            var chat = message.ProtoService.GetChat(_posterChatId);
            _title.Text = chat != null ? "История от " + message.ProtoService.GetTitle(chat) : "Пересланная история";

            if (_posterChatId == 0 || _storyId == 0)
            {
                _state.Text = "История недоступна";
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

                var content = GetProperty(story, "Content");
                if (content == null)
                {
                    _state.Text = "История недоступна";
                    return;
                }

                File preview = null;
                var typeName = content.GetType().Name;

                if (typeName == "StoryContentPhoto")
                {
                    var photo = GetProperty(content, "Photo") as Photo;
                    preview = photo?.GetBig()?.Photo ?? photo?.GetSmall()?.Photo;
                }
                else if (typeName == "StoryContentVideo")
                {
                    _videoBadge.Visibility = Visibility.Visible;

                    var video = GetProperty(content, "Video");
                    var thumbnail = GetProperty(video, "Thumbnail") as Thumbnail;
                    _storyVideoFile = GetProperty(video, "Video") as File;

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
                    _state.Text = "История";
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
                    _state.Text = "История недоступна";
                }
            }
            catch
            {
                if (version == _loadVersion)
                {
                    _state.Text = "История недоступна";
                }
            }
        }

        private async void Card_Tapped(object sender, Windows.UI.Xaml.Input.TappedRoutedEventArgs e)
        {
            if (_storyVideoFile == null || _message == null)
            {
                return;
            }

            try
            {
                var file = _storyVideoFile;

                if (!file.Local.IsDownloadingCompleted && file.Local.CanBeDownloaded)
                {
                    _state.Text = "Загрузка видео…";
                    _state.Visibility = Visibility.Visible;

                    var downloaded = await _message.ProtoService.SendAsync(
                        new DownloadFile(file.Id, 32, 0, 0, true)) as File;

                    if (downloaded != null)
                    {
                        file = downloaded;
                        _storyVideoFile = downloaded;
                    }
                }

                if (!file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path))
                {
                    _state.Text = "Видео недоступно";
                    _state.Visibility = Visibility.Visible;
                    return;
                }

                CloseStoryViewer();

                var storage = await StorageFile.GetFileFromPathAsync(file.Local.Path);
                _storyVideoStream = await storage.OpenAsync(FileAccessMode.Read);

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

                _storyViewer = new MediaElement
                {
                    Width = visibleWidth,
                    Height = Math.Max(100, surfaceHeight - controlsHeight),
                    AutoPlay = true,
                    AreTransportControlsEnabled = false,
                    Stretch = Stretch.Uniform
                };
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
                surface.Children.Add(controls);
                surface.Children.Add(close);
                root.Children.Add(surface);

                _storyPopup = new Popup
                {
                    IsLightDismissEnabled = false,
                    Child = root,
                    HorizontalOffset = 0,
                    VerticalOffset = 0,
                    IsOpen = true
                };

                _state.Visibility = Visibility.Collapsed;
            }
            catch
            {
                _state.Text = "Не удалось открыть историю";
                _state.Visibility = Visibility.Visible;
            }
        }

        private void StoryViewer_MediaOpened(object sender, RoutedEventArgs e)
        {
            if (_storySeek != null)
            {
                var durationSeconds = _storyDurationSeconds;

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

        private void StoryPositionTimer_Tick(object sender, object e)
        {
            UpdateStoryPosition();
        }

        private void UpdateStoryPosition()
        {
            if (_storyViewer == null)
            {
                return;
            }

            var position = _storyViewer.Position;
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
            if (_updatingStorySeek || _storyViewer == null)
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
                _storyViewer.Position = TimeSpan.FromSeconds(seconds);
                UpdateStoryPosition();
            }
            catch
            {
            }
        }

        private void StoryPlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (_storyViewer == null)
            {
                return;
            }

            if (_storyViewer.CurrentState == MediaElementState.Playing)
            {
                _storyViewer.Pause();
                if (_storyPlayPause != null)
                {
                    _storyPlayPause.Content = "▶";
                }
            }
            else
            {
                _storyViewer.Play();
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
            CloseStoryViewer();
        }

        private void StoryViewer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            CloseStoryViewer();
            _state.Text = "Не удалось воспроизвести историю";
            _state.Visibility = Visibility.Visible;
        }

        private void CloseStoryViewer()
        {
            try
            {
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
