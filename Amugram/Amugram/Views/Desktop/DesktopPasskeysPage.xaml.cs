// SettingsPasskeysPage/ViewModel, Unigram 2738a528, GPL-3.0. Mobile broker adapter.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopPasskeysPage : HostedPage
    {
        public DesktopPasskeysViewModel ViewModel => DataContext as DesktopPasskeysViewModel;
        public DesktopPasskeysPage()
        {
            InitializeComponent();
            DataContext = new DesktopPasskeysViewModel(TLContainer.Current.Resolve<SettingsViewModel>());
        }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue) return;
            var grid = args.ItemContainer.ContentTemplateRoot as Grid;
            var passkey = args.Item as Passkey;
            if (grid == null || passkey == null) return;
            var title = grid.FindName("TitleLabel") as TextBlock;
            var subtitle = grid.FindName("SubtitleLabel") as TextBlock;
            title.Text = string.IsNullOrEmpty(passkey.Name) ? Label("PasskeyUnknown") : passkey.Name;
            subtitle.Text = string.Format(Label(passkey.LastUsageDate != 0 ? "PasskeyLastUsedOn" : "PasskeyCreatedOn"),
                BindConvert.Current.DateExtended(passkey.LastUsageDate != 0 ? passkey.LastUsageDate : passkey.AdditionDate));
            args.ItemContainer.ContextRequested -= OnContextRequested;
            args.ItemContainer.ContextRequested += OnContextRequested;
        }
        private void OnContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var key = ScrollingHost.ItemFromContainer(sender) as Passkey;
            if (key == null) return;
            ShowActions(sender as FrameworkElement, key);
            args.Handled = true;
        }
        private void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            var key = e.ClickedItem as Passkey;
            if (key != null) ShowActions(ScrollingHost.ContainerFromItem(key) as FrameworkElement, key);
        }
        private void ShowActions(FrameworkElement target, Passkey key)
        {
            if (target == null || ViewModel.IsLoading) return;
            var flyout = new MenuFlyout();
            var delete = new MenuFlyoutItem { Text = Strings.Resources.Delete };
            delete.Click += async (sender, args) =>
            {
                var confirm = await MessagePopup.ShowAsync(Label("PasskeyDeleteText"), Label("PasskeyDeleteTitle"), Strings.Resources.Delete, Strings.Resources.Cancel);
                if (confirm == ContentDialogResult.Primary) await ViewModel.RemoveAsync(key);
            };
            flyout.Items.Add(delete);
            flyout.ShowAt(target);
        }
        private async void Retry_Click(object sender, RoutedEventArgs e) => await ViewModel.LoadAsync();
    }

    public sealed class DesktopPasskeysViewModel : TLViewModelBase
    {
        public ObservableCollection<Passkey> Items { get; } = new ObservableCollection<Passkey>();
        private string _error;
        public string ErrorText { get => _error; private set => Set(ref _error, value); }
        private bool _canRetryLoad;
        public bool CanRetryLoad { get => _canRetryLoad; private set => Set(ref _canRetryLoad, value); }
        private bool _hasNoPasskeys;
        public bool HasNoPasskeys { get => _hasNoPasskeys; private set => Set(ref _hasNoPasskeys, value); }
        private bool _removing;
        public DesktopPasskeysViewModel(SettingsViewModel account)
            : base(account.ProtoService, account.CacheService, account.Settings, account.Aggregator) { }
        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
            => LoadAsync();

        internal async Task LoadAsync()
        {
            if (IsLoading) return;

            IsLoading = true;
            ErrorText = null;
            CanRetryLoad = false;
            HasNoPasskeys = false;
            try
            {
                var result = await ProtoService.SendAsync(new GetLoginPasskeys());
                if (result is Passkeys keys)
                {
                    Items.Clear();
                    if (keys.PasskeysValue != null)
                    {
                        foreach (var key in keys.PasskeysValue) Items.Add(key);
                    }
                    HasNoPasskeys = Items.Count == 0;
                }
                else
                {
                    ErrorText = result is Error error && !string.IsNullOrEmpty(error.Message)
                        ? error.Message : Strings.Resources.ErrorOccurred;
                    CanRetryLoad = true;
                }
            }
            catch (Exception)
            {
                ErrorText = Strings.Resources.ErrorOccurred;
                CanRetryLoad = true;
            }
            finally { IsLoading = false; }
        }
        internal async Task RemoveAsync(Passkey key)
        {
            if (_removing || key == null || !Items.Contains(key)) return;
            _removing = true; IsLoading = true; ErrorText = null;
            try
            {
                var result = await ProtoService.SendAsync(new RemoveLoginPasskey(key.Id));
                if (result is Ok)
                {
                    Items.Remove(key);
                    HasNoPasskeys = Items.Count == 0;
                }
                else if (result is Error error) ErrorText = error.Message;
            }
            catch (Exception ex) { ErrorText = ex.Message; }
            finally { _removing = false; IsLoading = false; }
        }
    }
}
