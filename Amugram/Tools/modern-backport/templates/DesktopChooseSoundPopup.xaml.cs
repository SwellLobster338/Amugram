// ChooseSoundPopup/ViewModel, Unigram 2738a528, GPL-3.0. Mobile media/lifecycle adapter.
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Navigation;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopChooseSoundPopup : ContentPopup, IHandle<UpdateFile>
    {
        public DesktopChooseSoundViewModel ViewModel => DataContext as DesktopChooseSoundViewModel;
        private readonly IProtoService _service;
        private readonly IEventAggregator _updates;
        private readonly long _initialSoundId;
        private bool _closed;
        private int _previewFile, _previewGeneration;
        private MediaPlayer _player;
        private MediaSource _previewSource;
        private Window _window;
        public long SoundId { get; private set; }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public DesktopChooseSoundPopup(IProtoService service, long selected)
        {
            InitializeComponent();
            _service = service; _initialSoundId = selected;
            _updates = TLContainer.Current.Resolve<IEventAggregator>(service.SessionId);
            DataContext = new DesktopChooseSoundViewModel(service, SelectPreview);
            Title = Label("Sound"); PrimaryButtonText = Strings.Resources.OK; SecondaryButtonText = Strings.Resources.Cancel;
            IsPrimaryButtonEnabled = false;
            SoundDefault.IsChecked = selected == -1; NoSound.IsChecked = selected == 0;
            SoundDefault.Checked += (s, e) => StopPreview();
            NoSound.Checked += (s, e) => StopPreview();
            Opened += OnOpened;
            Closed += (s, e) =>
            {
                _closed = true; ViewModel.Close(); StopPreview();
                _updates.Unsubscribe(this);
                if (_window != null) _window.VisibilityChanged -= OnWindowVisibilityChanged;
                _player?.Dispose(); _player = null;
            };
        }
        private async void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            _updates.Subscribe(this);
            _window = Window.Current;
            if (_window != null) _window.VisibilityChanged += OnWindowVisibilityChanged;
            IsPrimaryButtonEnabled = await ViewModel.LoadAsync(_initialSoundId) && !_closed;
        }
        private void OnWindowVisibilityChanged(object sender, Windows.UI.Core.VisibilityChangedEventArgs args)
        {
            if (!args.Visible) StopPreview();
        }
        private void StopPreview()
        {
            ++_previewGeneration; _previewFile = 0;
            if (_player != null) { _player.Pause(); _player.Source = null; }
            _previewSource?.Dispose(); _previewSource = null;
        }
        private void SelectPreview(NotificationSound sound, bool selected)
        {
            if (_closed) return;
            if (!selected) { if (_previewFile == sound.Sound.Id) StopPreview(); return; }
            StopPreview(); _previewFile = sound.Sound.Id;
            if (sound.Sound.Local.IsDownloadingCompleted) _ = PlayPreviewAsync(sound.Sound);
            else if (sound.Sound.Local.CanBeDownloaded) _service.DownloadFile(sound.Sound.Id, 16);
        }
        public void Handle(UpdateFile update)
        {
            if (_closed || update.File.Id != _previewFile || !update.File.Local.IsDownloadingCompleted) return;
            this.BeginOnUIThread(async () => await PlayPreviewAsync(update.File));
        }
        private async Task PlayPreviewAsync(Telegram.Td.Api.File file)
        {
            var generation = _previewGeneration;
            if (_closed || file.Id != _previewFile || string.IsNullOrEmpty(file.Local.Path)) return;
            try
            {
                var storage = await StorageFile.GetFileFromPathAsync(file.Local.Path);
                if (_closed || generation != _previewGeneration || file.Id != _previewFile) return;
                if (_player == null)
                {
                    _player = new MediaPlayer { AudioCategory = MediaPlayerAudioCategory.SoundEffects };
                    _player.CommandManager.IsEnabled = false;
                    _player.MediaFailed += (s, e) => this.BeginOnUIThread(() => { if (!_closed) ViewModel.ErrorText = e.ErrorMessage; });
                }
                _player.Source = null; _previewSource?.Dispose();
                _previewSource = MediaSource.CreateFromStorageFile(storage);
                _player.Source = _previewSource; _player.Play();
            }
            catch (Exception ex) { if (!_closed && generation == _previewGeneration) ViewModel.ErrorText = ex.Message; }
        }
        private async void Upload_Click(object sender, RoutedEventArgs e)
        {
            StopPreview();
            var selected = SoundDefault.IsChecked == true ? -1 : NoSound.IsChecked == true ? 0
                : ViewModel.Items.FirstOrDefault(x => x.IsSelected)?.Sound.Id ?? _initialSoundId;
            IsPrimaryButtonEnabled = false;
            await ViewModel.UploadAsync(selected);
            if (!_closed) IsPrimaryButtonEnabled = ViewModel.IsEditorEnabled;
        }
        private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            if (SoundDefault.IsChecked == true) SoundId = -1;
            else if (NoSound.IsChecked == true) SoundId = 0;
            else
            {
                var selected = ViewModel.Items.FirstOrDefault(x => x.IsSelected);
                if (selected == null) { args.Cancel = true; return; }
                SoundId = selected.Sound.Id;
            }
        }
    }

    public sealed class DesktopNotificationSoundItem : BindableBase
    {
        public NotificationSound Sound { get; }
        public string Title { get; }
        private bool _selected;
        private readonly Action<NotificationSound, bool> _preview;
        public bool IsSelected { get => _selected; set { if (Set(ref _selected, value)) _preview(Sound, value); } }
        public DesktopNotificationSoundItem(NotificationSound sound, bool selected, Action<NotificationSound, bool> preview)
        {
            Sound = sound; _selected = selected; _preview = preview;
            Title = string.IsNullOrEmpty(sound.Title)
                ? string.Format(LocaleService.Current.GetString("Desktop.SoundNameEmpty"), BindConvert.Current.DateTime(sound.Date).ToString("d", CultureInfo.CurrentCulture)) : sound.Title;
        }
    }
    public sealed class DesktopChooseSoundViewModel : BindableBase
    {
        private readonly IProtoService _service;
        private readonly Action<NotificationSound, bool> _preview;
        private bool _loaded, _busy, _closed;
        private string _error;
        public ObservableCollection<DesktopNotificationSoundItem> Items { get; } = new ObservableCollection<DesktopNotificationSoundItem>();
        public string ErrorText { get => _error; set => Set(ref _error, value); }
        public bool IsEditorEnabled => _loaded && !_busy && !_closed;
        public bool CanUploadMore => IsEditorEnabled && Items.Count < _service.Options.GetValue<long>("notification_sound_count_max");
        public DesktopChooseSoundViewModel(IProtoService service, Action<NotificationSound, bool> preview) { _service = service; _preview = preview; }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private void UpdateState() { RaisePropertyChanged(nameof(IsEditorEnabled)); RaisePropertyChanged(nameof(CanUploadMore)); }
        public void Close() { _closed = true; UpdateState(); }
        public async Task<bool> LoadAsync(long selected)
        {
            if (_closed) return false;
            ErrorText = null;
            try
            {
                var result = await _service.SendAsync(new GetSavedNotificationSounds());
                if (_closed) return false;
                if (result is NotificationSounds sounds)
                {
                    var desired = sounds.NotificationSoundsValue;
                    foreach (var row in Items.Where(x => !desired.Any(y => y.Id == x.Sound.Id)).ToArray()) Items.Remove(row);
                    for (var i = 0; i < desired.Count; i++)
                    {
                        var row = Items.FirstOrDefault(x => x.Sound.Id == desired[i].Id)
                            ?? new DesktopNotificationSoundItem(desired[i], desired[i].Id == selected, _preview);
                        var at = Items.IndexOf(row);
                        if (at < 0) Items.Insert(i, row); else if (at != i) Items.Move(at, i);
                    }
                    _loaded = true; return true;
                }
                if (result is Error error) ErrorText = error.Message;
                return false;
            }
            catch (Exception ex) { if (!_closed) ErrorText = ex.Message; return false; }
            finally { UpdateState(); }
        }
        internal static bool IsAllowedSound(ulong bytes, double seconds, long maxBytes, long maxSeconds)
            => maxBytes > 0 && maxSeconds > 0 && bytes <= (ulong)maxBytes && seconds >= 0 && !double.IsNaN(seconds) && seconds <= maxSeconds;
        public async Task UploadAsync(long selected)
        {
            if (!CanUploadMore) return;
            _busy = true; ErrorText = null; UpdateState();
            try
            {
                var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.MusicLibrary, ViewMode = PickerViewMode.Thumbnail };
                picker.FileTypeFilter.Add(".mp3");
                var file = await picker.PickSingleFileAsync();
                if (file == null || _closed) return;
                var properties = await file.GetBasicPropertiesAsync();
                var music = await file.Properties.GetMusicPropertiesAsync();
                if (_closed) return;
                var maxBytes = _service.Options.GetValue<long>("notification_sound_size_max");
                var maxSeconds = _service.Options.GetValue<long>("notification_sound_duration_max");
                if (!IsAllowedSound(properties.Size, music.Duration.TotalSeconds, maxBytes, maxSeconds))
                {
                    ErrorText = Label("LimitReached") + ": " + FileSizeConverter.Convert(maxBytes, true) + ", " + Locale.FormatTtl((int)Math.Max(0, maxSeconds));
                    return;
                }
                var input = await file.ToGeneratedAsync();
                if (_closed) return;
                var result = await _service.SendAsync(new AddSavedNotificationSound(input));
                if (_closed) return;
                if (result is Error error) ErrorText = error.Message;
                else await LoadAsync(selected);
            }
            catch (Exception ex) { if (!_closed) ErrorText = ex.Message; }
            finally { _busy = false; UpdateState(); }
        }
    }
}
