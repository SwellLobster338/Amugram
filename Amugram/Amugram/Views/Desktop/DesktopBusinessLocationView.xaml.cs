// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// BusinessLocationPage/ViewModel, Unigram 2738a528; Mobile service/lifecycle adapters.
using System;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessLocationView : UserControl, IDesktopFeatureView
    {
        public UIElement HeaderAction => Done;
        private readonly IProtoService _service;
        private readonly Action _saved;
        private Location _location;
        private string _originalAddress;
        private Location _originalLocation;
        private bool _loaded, _loading, _busy, _visible;
        private int _mapVersion;
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);

        public DesktopBusinessLocationView(IProtoService service, Action saved)
        {
            InitializeComponent();
            _service = service; _saved = saved;
            TextBlockHelper.SetMarkdown(Info, Label("BusinessLocationInfo"));
            Loaded += OnLoaded;
            Unloaded += (s, e) => { _visible = false; _mapVersion++; Animation.Pause(); };
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            _visible = true;
            if (_loading) return;
            _loading = true;
            try
            {
                if (_loaded) { await RefreshMapAsync(); return; }
                var result = await _service.SendAsync(new GetUserFullInfo(_service.Options.MyId));
                if (!(result is UserFullInfo full)) { await ShowErrorAsync(result); return; }
                _originalAddress = full.BusinessInfo?.Location?.Address ?? string.Empty;
                _originalLocation = full.BusinessInfo?.Location?.Location;
                _location = _originalLocation;
                Address.Text = _originalAddress;
                _loaded = true;
                UpdateControls();
                var chat = await _service.SendAsync(new CreatePrivateChat(_service.Options.MyId, false)) as Chat;
                if (_visible && chat != null) PinPhoto.SetChat(_service, chat, 32);
                await RefreshMapAsync();
            }
            catch (Exception ex) { if (_visible) await MessagePopup.ShowAsync(ex.Message, Label("BusinessLocation"), Strings.Resources.OK); }
            finally { _loading = false; UpdateControls(); }
        }

        private void Address_TextChanged(object sender, TextChangedEventArgs e) { if (Done != null) UpdateControls(); }
        private void UpdateControls()
        {
            if (ShowMap == null) return;
            Address.IsEnabled = _loaded && !_busy;
            ShowMap.IsEnabled = _loaded && !_busy;
            MapPanel.IsHitTestVisible = _loaded && !_busy;
            ShowMap.IsChecked = _location != null;
            MapPanel.Visibility = _location == null ? Visibility.Collapsed : Visibility.Visible;
            ClearPanel.Visibility = _location == null && string.IsNullOrWhiteSpace(Address.Text) ? Visibility.Collapsed : Visibility.Visible;
            Done.IsEnabled = _loaded && !_busy && HasChanged(Address.Text, _location, _originalAddress, _originalLocation);
        }

        internal static bool HasChanged(string address, Location point, string originalAddress, Location originalPoint)
            => (address ?? string.Empty).Trim() != (originalAddress ?? string.Empty).Trim()
            || (point == null) != (originalPoint == null)
            || (point != null && originalPoint != null && (point.Latitude != originalPoint.Latitude || point.Longitude != originalPoint.Longitude));

        private async void ShowMap_Click(object sender, RoutedEventArgs e)
        {
            if (_location == null) await PickMapAsync();
            else { _location = null; _mapVersion++; Map.ImageSource = null; UpdateControls(); }
        }
        private async void ChangeMap_Click(object sender, RoutedEventArgs e) => await PickMapAsync();
        private async Task PickMapAsync()
        {
            if (_busy || !_loaded) { UpdateControls(); return; }
            _busy = true; UpdateControls();
            try
            {
                var picker = new SendLocationPopup();
                if (await picker.OpenAsync() != ContentDialogResult.Primary || !_visible) return;
                if (picker.Media is InputMessageLocation location) _location = location.Location;
                else if (picker.Media is InputMessageVenue venue) { _location = venue.Venue.Location; Address.Text = venue.Venue.Address; }
                await RefreshMapAsync();
            }
            catch (Exception ex) { if (_visible) await MessagePopup.ShowAsync(ex.Message, Label("BusinessLocation"), Strings.Resources.OK); }
            finally { _busy = false; UpdateControls(); }
        }

        private async Task RefreshMapAsync()
        {
            UpdateControls();
            var version = ++_mapVersion;
            var location = _location;
            if (location == null || !_visible) return;
            var result = await _service.SendAsync(new GetMapThumbnailFile(location, 16, 400, 400, 1, 0));
            if (!(result is File file) || !_visible || version != _mapVersion) return;
            if (!file.Local.IsDownloadingCompleted)
                file = await _service.SendAsync(new DownloadFile(file.Id, 16, 0, 0, true)) as File;
            if (_visible && version == _mapVersion && file?.Local.IsDownloadingCompleted == true && !string.IsNullOrEmpty(file.Local.Path))
                Map.ImageSource = new BitmapImage(new Uri(file.Local.Path)) { DecodePixelWidth = 400 };
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        { _location = null; _mapVersion++; Map.ImageSource = null; Address.Text = string.Empty; UpdateControls(); }
        private async void Done_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !Done.IsEnabled) return;
            if (string.IsNullOrWhiteSpace(Address.Text) && _location != null) { Address.Focus(FocusState.Programmatic); return; }
            _busy = true; UpdateControls();
            try
            {
                var result = await _service.SendAsync(new SetBusinessLocation(string.IsNullOrWhiteSpace(Address.Text) ? null : new BusinessLocation(_location, Address.Text.Trim())));
                if (!(result is Ok)) { await ShowErrorAsync(result); return; }
                _originalAddress = Address.Text.Trim(); _originalLocation = _location;
                if (_visible) _saved();
            }
            catch (Exception ex) { if (_visible) await MessagePopup.ShowAsync(ex.Message, Label("BusinessLocation"), Strings.Resources.OK); }
            finally { _busy = false; UpdateControls(); }
        }
        private Task ShowErrorAsync(BaseObject result) => !_visible ? Task.CompletedTask
            : MessagePopup.ShowAsync((result as Error)?.Message ?? Label("ErrorOccurred"), Label("BusinessLocation"), Strings.Resources.OK);
    }
}
