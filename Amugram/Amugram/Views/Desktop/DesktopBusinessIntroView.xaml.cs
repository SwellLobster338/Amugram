// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// BusinessIntroPage/ViewModel, Unigram 2738a528; Mobile service/player adapters.
using System;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.ViewModels.Drawers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessIntroView : UserControl, IDesktopFeatureView
    {
        public UIElement HeaderAction => Done;
        private readonly IProtoService _service;
        private readonly Action _saved;
        private Sticker _sticker, _greeting;
        private InputBusinessStartPage _cached;
        private bool _loaded, _loading, _visible, _busy;
        private int _previewVersion;
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public DesktopBusinessIntroView(IProtoService service, Action saved)
        {
            InitializeComponent(); _service = service; _saved = saved;
            TitleText.MaxLength = (int)(service.Options.TryGetValue<long>("business_start_page_title_length_max", out var titleMax) ? titleMax : 32);
            MessageText.MaxLength = (int)(service.Options.TryGetValue<long>("business_start_page_message_length_max", out var messageMax) ? messageMax : 70);
            StickerPanel.DataContext = StickerDrawerViewModel.GetForCurrentView(service.SessionId);
            StickerPanel.ItemClick = async sticker =>
            {
                StickerFlyout.Hide(); _sticker = sticker; UpdateControls();
                await UpdateStickerSafelyAsync();
            };
            StickerFlyout.Opened += (s, e) => StickerPanel.Activate();
            StickerFlyout.Closed += (s, e) => StickerPanel.Deactivate();
            Loaded += OnLoaded;
            Unloaded += (s, e) =>
            {
                _visible = false; _previewVersion++; StickerFlyout.Hide();
                BackgroundControl.Detach();
                StickerPanel.Deactivate(); StickerLottie.Pause(); StickerVideo.Pause();
            };
        }
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            _visible = true;
            if (_loading) return;
            if (_loaded)
            {
                BackgroundControl.Update(_service.SessionId, _service, TLContainer.Current.Resolve<IEventAggregator>(_service.SessionId));
                await UpdateStickerSafelyAsync(); return;
            }
            _loading = true; UpdateControls();
            try
            {
                var full = await _service.SendAsync(new GetUserFullInfo(_service.Options.MyId)) as UserFullInfo;
                if (full == null) return;
                var start = full.BusinessInfo?.StartPage;
                TitleText.Text = start?.Title ?? string.Empty;
                MessageText.Text = start?.Message ?? string.Empty;
                _sticker = start?.Sticker;
                _cached = BuildSettings(TitleText.Text, MessageText.Text, _sticker);
                BackgroundControl.Update(_service.SessionId, _service, TLContainer.Current.Resolve<IEventAggregator>(_service.SessionId));
                _loaded = true; UpdateControls();
                if (_sticker == null)
                {
                    var greeting = await _service.SendAsync(new GetGreetingStickers()) as Stickers;
                    _greeting = greeting?.StickersValue.FirstOrDefault();
                }
                await UpdateStickerSafelyAsync();
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _loading = false; UpdateControls(); }
        }
        internal static InputBusinessStartPage BuildSettings(string title, string message, Sticker sticker)
            => string.IsNullOrEmpty(title) && string.IsNullOrEmpty(message) && sticker == null ? null
            : new InputBusinessStartPage(title ?? string.Empty, message ?? string.Empty, sticker == null ? null : new InputFileId(sticker.StickerValue.Id));
        private void Text_Changed(object sender, TextChangedEventArgs e) { if (ResetPanel != null) UpdateControls(); }
        private void UpdateControls()
        {
            if (ResetPanel == null) return;
            PreviewTitle.Text = string.IsNullOrWhiteSpace(TitleText.Text) ? Label("NoMessages") : TitleText.Text;
            PreviewMessage.Text = string.IsNullOrWhiteSpace(MessageText.Text) ? Label("NoMessagesGreetingsDescription") : MessageText.Text;
            var settings = BuildSettings(TitleText.Text, MessageText.Text, _sticker);
            ResetPanel.Visibility = settings == null ? Visibility.Collapsed : Visibility.Visible;
            TitleText.IsEnabled = MessageText.IsEnabled = StickerButton.IsEnabled = _loaded && !_busy;
            Done.IsEnabled = _loaded && !_busy && !SameSettings(settings, _cached);
            StickerButton.Badge = _sticker == null ? Label("BusinessIntroStickerRandom") : _sticker.Emoji;
        }
        internal static bool SameSettings(InputBusinessStartPage left, InputBusinessStartPage right)
            => left == null || right == null ? left == right
                : left.Title == right.Title && left.Message == right.Message && (left.Sticker as InputFileId)?.Id == (right.Sticker as InputFileId)?.Id;
        private async Task UpdateStickerSafelyAsync()
        {
            try
            {
                var version = ++_previewVersion;
                StickerLottie.Pause(); StickerVideo.Pause();
                StickerLottie.Source = null; StickerVideo.Source = null; StickerImage.Source = null;
                StickerLottie.Visibility = StickerVideo.Visibility = Visibility.Collapsed;
                var sticker = _sticker ?? _greeting;
                if (sticker == null || !_visible) return;
                var file = sticker.StickerValue;
                if (!file.Local.IsDownloadingCompleted) file = await _service.SendAsync(new DownloadFile(file.Id, 16, 0, 0, true)) as File;
                if (!_visible || version != _previewVersion || file?.Local.IsDownloadingCompleted != true) return;
                if (sticker.Format is StickerFormatTgs) { StickerLottie.Visibility = Visibility.Visible; StickerLottie.Source = UriEx.GetLocal(file.Local.Path); }
                else if (sticker.Format is StickerFormatWebm) { StickerVideo.Visibility = Visibility.Visible; StickerVideo.Source = UriEx.GetLocal(file.Local.Path); }
                else StickerImage.Source = PlaceholderHelper.GetWebPFrame(file.Local.Path);
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
        }
        private void Sticker_Click(object sender, RoutedEventArgs e)
        {
            if (!_loaded || _busy) return;
            StickerPanel.ViewModel.SyncStickers(null);
            StickerFlyout.ShowAt(StickerButton);
        }
        private async void Reset_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !_loaded) return;
            TitleText.Text = MessageText.Text = string.Empty; _sticker = null;
            UpdateControls(); await UpdateStickerSafelyAsync();
        }
        private async void Done_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !Done.IsEnabled) return;
            _busy = true; UpdateControls();
            try
            {
                var settings = BuildSettings(TitleText.Text, MessageText.Text, _sticker);
                var result = await _service.SendAsync(new SetBusinessStartPage(settings));
                if (result is Ok) { _cached = settings; if (_visible) _saved(); }
                else await ShowErrorAsync((result as Error)?.Message ?? Label("ErrorOccurred"));
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        private Task ShowErrorAsync(string message) => !_visible ? Task.CompletedTask : MessagePopup.ShowAsync(message, Label("BusinessIntro"), Strings.Resources.OK);
    }
}
