using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.Media.Playback;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Markup;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Views.Popups
{
    /// <summary>
    /// Mobile presentation of Unigram's full playback popup. The playback service
    /// remains the single owner of the media session; this view only presents its
    /// current track, transport controls and queue.
    /// </summary>
    public sealed class PlaybackPopup : ModernFeaturePopup
    {
        private readonly IPlaybackService _playback;
        private readonly ObservableCollection<PlaybackItem> _items = new ObservableCollection<PlaybackItem>();
        private readonly Grid _player;
        private readonly TextBlock _empty;
        private readonly TextBlock _title;
        private readonly TextBlock _subtitle;
        private readonly TextBlock _position;
        private readonly TextBlock _duration;
        private readonly PlaybackSlider _seek;
        private readonly Slider _volume;
        private readonly GlyphButton _play;
        private readonly GlyphButton _repeat;
        private readonly Button _rate;
        private readonly ListView _queue;
        private readonly DispatcherTimer _timer;
        private bool _scrubbing;
        private double _seekStart;

        public PlaybackPopup(IProtoService service, IPlaybackService playback)
            : base(service, LocaleService.Current.GetString("Additional.PlaybackFullPlayerTitle"))
        {
            _playback = playback ?? throw new ArgumentNullException(nameof(playback));

            var root = _player = new Grid { Margin = new Thickness(12, 0, 12, 8) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(188) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(50) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(72) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            root.RowDefinitions.Add(new RowDefinition());

            // The old layout opened directly on text and controls. This static
            // cover gives the track a visual focal point without image decoding,
            // animation, or additional memory pressure on the ARM32 device.
            var artwork = CreateArtwork();
            Grid.SetRow(artwork, 0);
            root.Children.Add(artwork);

            var metadata = new StackPanel { Margin = new Thickness(20, 2, 20, 0), VerticalAlignment = VerticalAlignment.Center };
            _title = new TextBlock { FontFamily = TextFont, FontSize = 21, FontWeight = Windows.UI.Text.FontWeights.SemiBold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
            _subtitle = new TextBlock { FontFamily = TextFont, FontSize = 15, Opacity = 0.76, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) };
            metadata.Children.Add(_title);
            metadata.Children.Add(_subtitle);
            Grid.SetRow(metadata, 1);
            root.Children.Add(metadata);

            var timeline = new Grid { Margin = new Thickness(14, 0, 14, 0) };
            timeline.RowDefinitions.Add(new RowDefinition { Height = new GridLength(25) });
            timeline.RowDefinitions.Add(new RowDefinition { Height = new GridLength(20) });
            _seek = new PlaybackSlider { Minimum = 0, Maximum = 1, Height = 24, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0) };
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_seek, Strings.Resources.AccDescrPlayerDuration);
            _seek.AddHandler(PointerPressedEvent, new PointerEventHandler(Seek_PointerPressed), true);
            _seek.AddHandler(PointerReleasedEvent, new PointerEventHandler(Seek_PointerReleased), true);
            _seek.AddHandler(PointerCanceledEvent, new PointerEventHandler(Seek_PointerCanceled), true);
            _seek.AddHandler(PointerCaptureLostEvent, new PointerEventHandler(Seek_PointerCaptureLost), true);
            timeline.Children.Add(_seek);

            _position = new TextBlock { FontFamily = TextFont, FontSize = 12, Opacity = 0.72, VerticalAlignment = VerticalAlignment.Center };
            _duration = new TextBlock { FontFamily = TextFont, FontSize = 12, Opacity = 0.72, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
            Grid.SetRow(_position, 1);
            Grid.SetRow(_duration, 1);
            timeline.Children.Add(_position);
            timeline.Children.Add(_duration);
            Grid.SetRow(timeline, 2);
            root.Children.Add(timeline);

            // Keep the three transport actions grouped around the screen's
            // centerline and make the primary action visibly easier to hit.
            var transport = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            transport.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            transport.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
            transport.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });

            var previous = CreateButton("\uE892", Previous_Click, 52, 23);
            _play = CreateButton("\uE768", Toggle_Click, 68, 30);
            _play.Background = Application.Current.Resources["SystemControlBackgroundAccentBrush"] as Windows.UI.Xaml.Media.Brush;
            _play.Foreground = Application.Current.Resources["SystemControlForegroundChromeHighBrush"] as Windows.UI.Xaml.Media.Brush;
            _play.Radius = new Windows.UI.Xaml.CornerRadius(34);
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_play, Strings.Resources.AccActionPlay);
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(previous, Strings.Resources.AccDescrPrevious);
            var next = CreateButton("\uE893", Next_Click, 52, 23);
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(next, Strings.Resources.Next);
            Grid.SetColumn(previous, 0); transport.Children.Add(previous);
            Grid.SetColumn(_play, 1); transport.Children.Add(_play);
            Grid.SetColumn(next, 2); transport.Children.Add(next);
            Grid.SetRow(transport, 3);
            root.Children.Add(transport);

            // Retain volume, repeat, speed and stop, but visually subordinate
            // them to play/skip so the main playback action remains obvious.
            var options = new Grid { Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            options.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            options.ColumnDefinitions.Add(new ColumnDefinition());
            options.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            options.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            _repeat = CreateButton("\uE8EE", Repeat_Click, 48, 18);
            _repeat.Foreground = Application.Current.Resources["SystemControlForegroundAccentBrush"] as Windows.UI.Xaml.Media.Brush;
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_repeat, Strings.Resources.AccDescrRepeatList);
            Grid.SetColumn(_repeat, 0); options.Children.Add(_repeat);

            var volume = new Grid { Margin = new Thickness(4, 0, 4, 0) };
            volume.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            volume.ColumnDefinitions.Add(new ColumnDefinition());
            var volumeIcon = new TextBlock { Text = "\uE767", FontFamily = new Windows.UI.Xaml.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 17, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            volume.Children.Add(volumeIcon);
            _volume = new Slider { Minimum = 0, Maximum = 100, Value = Math.Max(0, Math.Min(100, _playback.Volume * 100)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), Height = 48 };
            _volume.ValueChanged += Volume_ValueChanged;
            Grid.SetColumn(_volume, 1); volume.Children.Add(_volume);
            Grid.SetColumn(volume, 1); options.Children.Add(volume);

            _rate = new Button
            {
                Content = new TextBlock { Text = "1×", FontFamily = TextFont, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                Width = 52, Height = 48, Padding = new Thickness(0),
                Background = new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Colors.Transparent)
            };
            _rate.Style = Application.Current.Resources["EmptyButtonStyle"] as Style;
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_rate, Strings.Resources.AccDescrPlayerSpeed);
            _rate.Click += Rate_Click;
            Grid.SetColumn(_rate, 2); options.Children.Add(_rate);

            var stop = CreateButton("\uE10A", Stop_Click, 48, 17);
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(stop, Strings.Resources.Stop);
            Grid.SetColumn(stop, 3); options.Children.Add(stop);
            Grid.SetRow(options, 4);
            root.Children.Add(options);

            _queue = new ListView
            {
                IsItemClickEnabled = true,
                SelectionMode = ListViewSelectionMode.None,
                ItemsSource = _items,
                ItemTemplate = CreateQueueTemplate(),
                Padding = new Thickness(4, 0, 4, 12),
                Header = null,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_queue, LocaleService.Current.GetString("Additional.PlaybackFullPlayerTitle"));
            _queue.ItemClick += Queue_ItemClick;
            Grid.SetRow(_queue, 5);
            var queueRegion = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                BorderBrush = Application.Current.Resources["TelegramSeparatorMediumBrush"] as Windows.UI.Xaml.Media.Brush,
                Child = _queue
            };
            Grid.SetRow(queueRegion, 5);
            root.Children.Add(queueRegion);

            _empty = new TextBlock
            {
                Text = Strings.Resources.NoAudioFiles,
                FontFamily = TextFont,
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(20, 0, 20, 0)
            };
            var layout = new Grid();
            layout.Children.Add(root);
            layout.Children.Add(_empty);
            Content = layout;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _timer.Tick += (s, e) => UpdatePlayer();
            Opened += OnOpened;
            Closed += OnClosed;
            UpdatePlayer();
            RefreshQueue();
        }

        private static DataTemplate CreateQueueTemplate()
        {
            const string xaml = "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Grid Padding=\"12,7\" MinHeight=\"56\"><Grid.ColumnDefinitions><ColumnDefinition Width=\"Auto\"/><ColumnDefinition Width=\"*\"/></Grid.ColumnDefinitions><FontIcon Glyph=\"&#xE189;\" FontFamily=\"Segoe MDL2 Assets\" FontSize=\"16\" Foreground=\"{ThemeResource SystemControlForegroundAccentBrush}\" VerticalAlignment=\"Center\" Margin=\"0,0,12,0\"/><StackPanel Grid.Column=\"1\" VerticalAlignment=\"Center\"><TextBlock Text=\"{Binding Title}\" FontSize=\"15\" TextTrimming=\"CharacterEllipsis\"/><TextBlock Text=\"{Binding Artist}\" FontSize=\"12\" Opacity=\"0.72\" TextTrimming=\"CharacterEllipsis\"/></StackPanel></Grid></DataTemplate>";
            return (DataTemplate)XamlReader.Load(xaml);
        }

        private static Border CreateArtwork()
        {
            var accent = Application.Current.Resources["SystemControlForegroundAccentBrush"] as Windows.UI.Xaml.Media.Brush;
            var surface = Application.Current.Resources["AppContentBackgroundBrush"] as Windows.UI.Xaml.Media.Brush;
            var separator = Application.Current.Resources["TelegramSeparatorMediumBrush"] as Windows.UI.Xaml.Media.Brush;
            var cover = new Border
            {
                Width = 168,
                Height = 168,
                CornerRadius = new Windows.UI.Xaml.CornerRadius(22),
                Background = surface,
                BorderBrush = separator,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var art = new Grid();
            art.Children.Add(new Ellipse { Width = 132, Height = 132, Stroke = accent, StrokeThickness = 1, Opacity = 0.14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            art.Children.Add(new Ellipse { Width = 98, Height = 98, Stroke = accent, StrokeThickness = 1, Opacity = 0.22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            art.Children.Add(new Ellipse { Width = 66, Height = 66, Fill = accent, Opacity = 0.14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            art.Children.Add(new FontIcon { Glyph = "\uE189", FontFamily = new Windows.UI.Xaml.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 38, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            cover.Child = art;
            return cover;
        }

        private static GlyphButton CreateButton(string glyph, RoutedEventHandler click, double size, double fontSize)
        {
            var button = new GlyphButton
            {
                Glyph = glyph,
                Width = size,
                Height = size,
                FontSize = fontSize,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Colors.Transparent)
            };
            button.Click += click;
            return button;
        }

        private void OnOpened(object sender, EventArgs e)
        {
            _playback.PropertyChanged += Playback_PropertyChanged;
            _playback.PlaybackStateChanged += Playback_StateChanged;
            _playback.PositionChanged += Playback_StateChanged;
            _playback.PlaylistChanged += Playback_PlaylistChanged;
            _timer.Start();
            RefreshQueue();
            UpdatePlayer();
        }

        private void OnClosed(object sender, EventArgs e)
        {
            _timer.Stop();
            _scrubbing = false;
            _playback.PropertyChanged -= Playback_PropertyChanged;
            _playback.PlaybackStateChanged -= Playback_StateChanged;
            _playback.PositionChanged -= Playback_StateChanged;
            _playback.PlaylistChanged -= Playback_PlaylistChanged;
        }

        private void Playback_PropertyChanged(object sender, PropertyChangedEventArgs e) => this.BeginOnUIThread(UpdatePlayer);
        private void Playback_StateChanged(MediaPlaybackSession sender, object e) => this.BeginOnUIThread(UpdatePlayer);
        private void Playback_PlaylistChanged(object sender, EventArgs e) => this.BeginOnUIThread(RefreshQueue);

        private void RefreshQueue()
        {
            if (IsClosed)
            {
                return;
            }

            _items.Clear();
            foreach (var item in _playback.Items)
                _items.Add(item);
        }

        private void UpdatePlayer()
        {
            if (IsClosed)
            {
                return;
            }

            var items = _playback.Items;
            var hasQueue = items.Count > 0;
            _player.Visibility = hasQueue ? Visibility.Visible : Visibility.Collapsed;
            _empty.Visibility = hasQueue ? Visibility.Collapsed : Visibility.Visible;

            var message = _playback.CurrentItem;
            var item = message == null ? null : items.FirstOrDefault(x => x.Message != null && x.Message.AreEqual(message));
            if (item == null)
            {
                _title.Text = string.Empty;
                _subtitle.Text = string.Empty;
                _play.IsEnabled = false;
                _seek.Maximum = 1;
                _seek.Value = 0;
                _position.Text = "00:00";
                _duration.Text = "00:00";
                return;
            }

            _title.Text = item.Title ?? Strings.Resources.AudioUnknownTitle;
            _subtitle.Text = string.IsNullOrEmpty(item.Artist) ? Strings.Resources.AudioUnknownArtist : item.Artist;
            _play.IsEnabled = true;
            _play.Glyph = _playback.PlaybackState == MediaPlaybackState.Playing ? "\uE769" : "\uE768";
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_play, _playback.PlaybackState == MediaPlaybackState.Playing ? Strings.Resources.AccActionPause : Strings.Resources.AccActionPlay);
            _repeat.Glyph = _playback.IsRepeatEnabled == null ? "\uE8ED" : "\uE8EE";
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_repeat, _playback.IsRepeatEnabled == false
                ? Strings.Resources.AccDescrRepeatOff
                : _playback.IsRepeatEnabled == true ? Strings.Resources.AccDescrRepeatList : Strings.Resources.AccDescrRepeatOne);
            _repeat.Foreground = _playback.IsRepeatEnabled == false
                ? (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["SystemControlForegroundChromeDisabledLowBrush"]
                : (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["SystemControlForegroundAccentBrush"];
            if (_rate.Content is TextBlock rateText)
                rateText.Text = _playback.PlaybackRate == 1d ? "1×" : "2×";
            _rate.IsEnabled = _playback.IsSupportedPlaybackRateRange(2d, 2d);

            var duration = _playback.Duration;
            var position = _playback.Position;
            var total = Math.Max(1, duration.TotalSeconds);
            _seek.Maximum = total;
            if (!_scrubbing)
                _seek.Value = Math.Min(total, Math.Max(0, position.TotalSeconds));
            _position.Text = FormatTime(position);
            _duration.Text = FormatTime(duration);
            if (!_scrubbing && Math.Abs(_volume.Value - _playback.Volume * 100) >= 1)
                _volume.Value = Math.Max(0, Math.Min(100, _playback.Volume * 100));
        }

        private void Toggle_Click(object sender, RoutedEventArgs e)
        {
            if (_playback.PlaybackState == MediaPlaybackState.Playing) _playback.Pause();
            else _playback.Play();
            UpdatePlayer();
        }

        private void Previous_Click(object sender, RoutedEventArgs e)
        {
            if (_playback.Position.TotalSeconds > 5) _playback.SetPosition(TimeSpan.Zero);
            else _playback.MovePrevious();
            UpdatePlayer();
        }

        private void Next_Click(object sender, RoutedEventArgs e) { _playback.MoveNext(); UpdatePlayer(); }

        private void Repeat_Click(object sender, RoutedEventArgs e)
        {
            _playback.IsRepeatEnabled = _playback.IsRepeatEnabled == false ? true : _playback.IsRepeatEnabled == true ? (bool?)null : false;
            UpdatePlayer();
        }

        private void Rate_Click(object sender, RoutedEventArgs e)
        {
            if (!_playback.IsSupportedPlaybackRateRange(2d, 2d)) return;
            _playback.PlaybackRate = _playback.PlaybackRate == 1d ? 2d : 1d;
            UpdatePlayer();
        }

        private void Stop_Click(object sender, RoutedEventArgs e)
        {
            if (IsClosed)
            {
                return;
            }

            _playback.Clear();
            Hide();
            UpdatePlayer();
        }

        private void Volume_ValueChanged(object sender, RangeBaseValueChangedEventArgs e) { if (_playback != null) _playback.Volume = e.NewValue / 100d; }
        private void Queue_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (!(e.ClickedItem is PlaybackItem item) || item.Message == null)
                return;

            // Reassigning MediaPlayer.Source to the active source can leave the
            // current item unset on the Windows 10 Mobile media stack. Selecting
            // the active row should simply resume it when paused.
            if (Equals(item.Message, _playback.CurrentItem))
            {
                if (_playback.PlaybackState != MediaPlaybackState.Playing)
                    _playback.Play();
                UpdatePlayer();
                return;
            }

            _playback.Enqueue(item.Message);
        }

        private void Seek_PointerPressed(object sender, PointerRoutedEventArgs e) { _scrubbing = true; _seekStart = _playback.Position.TotalSeconds; }
        private void Seek_PointerReleased(object sender, PointerRoutedEventArgs e) { _playback.SetPosition(TimeSpan.FromSeconds(_seek.Value)); _scrubbing = false; UpdatePlayer(); }
        private void Seek_PointerCanceled(object sender, PointerRoutedEventArgs e) { if (_scrubbing) _seek.Value = _seekStart; _scrubbing = false; UpdatePlayer(); }
        private void Seek_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            // PlaybackSlider releases its pointer capture inside OnPointerReleased.
            // On some UWP builds CaptureLost is routed before PointerReleased, so
            // committing here preserves the thumb value instead of resetting it.
            if (_scrubbing) _playback.SetPosition(TimeSpan.FromSeconds(_seek.Value));
            _scrubbing = false;
            UpdatePlayer();
        }

        private static string FormatTime(TimeSpan span)
        {
            if (span.TotalHours >= 1) return span.ToString("h\\:mm\\:ss");
            if (span.TotalSeconds < 0 || double.IsNaN(span.TotalSeconds)) return "00:00";
            return span.ToString("mm\\:ss");
        }
    }
}
