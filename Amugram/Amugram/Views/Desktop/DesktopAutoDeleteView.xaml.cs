// SettingsAutoDeletePage / SettingsAutoDeleteViewModel, Unigram 2738a528. GPL-3.0.
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Popups;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopAutoDeleteView : UserControl
    {
        public sealed class Item : INotifyPropertyChanged
        {
            public int Value { get; }
            public string Text => Value == 0 ? LocaleService.Current.GetString("Desktop.ShortMessageLifetimeForever") : Locale.FormatTtl(Value);
            private bool _checked;
            public bool IsChecked { get => _checked; set { _checked = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked))); } }
            public Item(int value) { Value = value; }
            public event PropertyChangedEventHandler PropertyChanged;
        }
        private readonly IProtoService _service;
        private readonly ObservableCollection<Item> _items = new ObservableCollection<Item> { new Item(0), new Item(86400), new Item(604800), new Item(2678400) };
        private int _selected;
        private bool _loaded, _busy, _active;
        public DesktopAutoDeleteView(IProtoService service)
        {
            InitializeComponent(); _service = service; Options.ItemsSource = _items;
            Options.IsEnabled = CustomTime.IsEnabled = false;
            Loaded += async (sender, args) => { _active = true; await LoadAsync(); };
            Unloaded += (sender, args) => _active = false;
        }
        public Task ShowQueuedAsync(Amugram.Navigation.Services.INavigationService navigation)
        {
            var host = new ModernFeaturePopup(_service, Label("AutoDeleteMessages"));
            host.Content = this;
            return host.ShowQueuedAsync(navigation);
        }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private async Task LoadAsync()
        {
            if (_loaded || _busy) return;
            _busy = true;
            try
            {
                var result = await _service.SendAsync(new GetDefaultMessageAutoDeleteTime());
                if (!_active) return;
                if (result is MessageAutoDeleteTime value) { Select(value.Time); _loaded = true; }
                else if (result is Error error) ShowError(error.Message);
            }
            catch (Exception ex) { if (_active) ShowError(ex.Message); }
            finally { _busy = false; Options.IsEnabled = CustomTime.IsEnabled = _loaded; }
        }
        private void Select(int value)
        {
            if (_items.All(item => item.Value != value))
            {
                if (_items.Count > 4) _items.RemoveAt(4);
                _items.Add(new Item(value));
            }
            _selected = value;
            foreach (var item in _items) item.IsChecked = item.Value == value;
        }
        private async void OnChecked(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is Item item) await ApplyAsync(item.Value);
        }
        private async void CustomTime_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !_loaded) return;
            var popup = new DesktopChatTtlPopup { Value = _selected };
            if (await popup.ShowQueuedAsync() == ContentDialogResult.Primary) await ApplyAsync(popup.Value);
        }
        private async Task ApplyAsync(int value)
        {
            if (_busy || !_loaded || value == _selected) return;
            _busy = true; Options.IsEnabled = CustomTime.IsEnabled = false;
            try
            {
                if (_selected == 0 && value != 0)
                {
                    var confirm = await MessagePopup.ShowAsync(string.Format(Label("AutoDeleteConfirmMessage"), Locale.FormatTtl(value)), Label("MessageLifetime"), Label("AutoDeleteConfirm"), Strings.Resources.Cancel);
                    if (confirm != ContentDialogResult.Primary || !_active) return;
                }
                var result = await _service.SendAsync(new SetDefaultMessageAutoDeleteTime(new MessageAutoDeleteTime(value)));
                if (!_active) { _loaded = false; return; }
                if (result is Ok) { Select(value); Error.Visibility = Visibility.Collapsed; }
                else if (result is Error error) ShowError(error.Message);
            }
            catch (Exception ex) { if (_active) ShowError(ex.Message); }
            finally { _busy = false; Options.IsEnabled = CustomTime.IsEnabled = true; }
        }
        private void ShowError(string message) { Error.Text = message; Error.Visibility = Visibility.Visible; }
    }
}
