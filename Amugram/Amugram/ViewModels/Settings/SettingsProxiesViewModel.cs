using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Navigation;
using Amugram.Services;
using Amugram.Views.Popups;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsProxiesViewModel : TLViewModelBase, IHandle<UpdateConnectionState>, IHandle<UpdateOption>
    {
        public SettingsProxiesViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = new MvxObservableCollection<ConnectionViewModel>();

            AddCommand = new RelayCommand(AddExecute);
            EnableCommand = new RelayCommand<ConnectionViewModel>(EnableExecute);
            EditCommand = new RelayCommand<ConnectionViewModel>(EditExecute);
            RemoveCommand = new RelayCommand<ProxyViewModel>(RemoveExecute);
            ShareCommand = new RelayCommand<ProxyViewModel>(ShareExecute);
            CopyLinkCommand = new RelayCommand<ProxyViewModel>(CopyLinkExecute);

            aggregator.Subscribe(this);
        }

        private int _enabledProxyId;
        private readonly DisposableMutex _proxyOperationLock = new DisposableMutex();

        private Task OnProxyUIAsync(Action action)
        {
            var completion = new TaskCompletionSource<bool>();
            BeginOnUIThread(() =>
            {
                try { action(); completion.TrySetResult(true); }
                catch (Exception ex) { completion.TrySetException(ex); }
            });
            return completion.Task;
        }

        private void ProxyFailure(Exception ex)
        {
            StartupDiagnostics.Failure(ex, "Proxy settings");
            BeginOnUIThread(async () =>
            {
                try { await MessagePopup.ShowAsync(ex.Message, Strings.Resources.ProxySettings, Strings.Resources.OK); }
                catch (Exception popupError) { StartupDiagnostics.Failure(popupError, "Proxy error dialog"); }
            });
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            try
            {
                await TgWsProxyService.EnsureEntryAsync(ProtoService);
                var response = await ProtoService.SendAsync(new GetProxies());
                if (response is Error error) throw new InvalidOperationException(error.Message);
                if (!(response is AddedProxies proxies)) return;
                var items = proxies.Proxies.Select(x => new ProxyViewModel(x) as ConnectionViewModel).ToList();
                items.Insert(0, new ConnectionViewModel());
                await OnProxyUIAsync(() =>
                {
                    _enabledProxyId = items.OfType<ProxyViewModel>().FirstOrDefault(x => x.IsEnabled)?.Id ?? 0;
                    Items.ReplaceWith(items);
                    SelectedItem = items.FirstOrDefault(x => x.Id == _enabledProxyId);
                    Handle(CacheService.GetConnectionState(), _enabledProxyId);
                });
                // Observe every ping task; Parallel.ForEach(async ...) creates unhandled async-void work.
                await Task.WhenAll(items.Select(UpdateAsync));
            }
            catch (Exception ex) { ProxyFailure(ex); }
        }

        private async Task UpdateAsync(ConnectionViewModel proxy)
        {
            // Never ping the embedded listener while it is not selected.
            if (proxy is ProxyViewModel embedded && embedded.IsBuiltIn && !embedded.IsEnabled)
            {
                await OnProxyUIAsync(() => proxy.Status = new ConnectionStatusReady(false, 0));
                return;
            }
            BaseObject status;
            try { status = await ProtoService.SendAsync(new PingProxy((proxy as ProxyViewModel)?.Proxy)); }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Proxy ping");
                status = new Error(500, "Proxy check failed");
            }
            await OnProxyUIAsync(() =>
            {
                if (status is Seconds seconds)
                {
                    proxy.Seconds = seconds.SecondsValue;
                    proxy.Error = null;
                    proxy.Status = new ConnectionStatusReady(proxy.IsEnabled, seconds.SecondsValue);
                }
                else if (status is Error error)
                {
                    proxy.Seconds = 0;
                    proxy.Error = error;
                    proxy.Status = new ConnectionStatusError(error);
                }
                // A probe uses a separate connection and may time out while the
                // selected proxy is carrying traffic. Connection state wins.
                if (proxy.Id == _enabledProxyId)
                {
                    var state = CacheService.GetConnectionState();
                    if (state is ConnectionStateReady || state is ConnectionStateUpdating)
                        proxy.Error = null;
                    Handle(state, _enabledProxyId);
                }
            });
        }

        public void Handle(UpdateConnectionState update)
        {
            BeginOnUIThread(() => Handle(update.State, _enabledProxyId));
        }

        public void Handle(UpdateOption update)
        {
            if (string.Equals(update.Name, "enabled_proxy_id", StringComparison.OrdinalIgnoreCase))
            {
                BeginOnUIThread(() => Handle(CacheService.GetConnectionState(), _enabledProxyId));
            }
        }

        private void Handle(ConnectionState state, long enabledProxyId)
        {
            foreach (var item in Items)
            {
                item.IsEnabled = item.Id == enabledProxyId;

                if (!item.IsEnabled)
                {
                    if (item.Error != null)
                    {
                        item.Status = new ConnectionStatusError(item.Error);
                    }
                    else
                    {
                        item.Status = new ConnectionStatusReady(false, item.Seconds);
                    }

                    continue;
                }

                switch (state)
                {
                    case ConnectionStateWaitingForNetwork waitingForNetwork:
                        //ShowStatus(Strings.Resources.WaitingForNetwork);
                        break;
                    case ConnectionStateConnecting connecting:
                    case ConnectionStateConnectingToProxy connectingToProxy:
                        item.Status = new ConnectionStatusConnecting();
                        break;
                    case ConnectionStateUpdating updating:
                    case ConnectionStateReady ready:
                        item.Status = new ConnectionStatusReady(true, item.Seconds);
                        break;
                }
            }
        }

        public MvxObservableCollection<ConnectionViewModel> Items { get; private set; }

        private ConnectionViewModel _selectedItem;
        public ConnectionViewModel SelectedItem
        {
            get
            {
                return _selectedItem;
            }
            set
            {
                Set(ref _selectedItem, value);
            }
        }

        public RelayCommand AddCommand { get; }
        private async void AddExecute()
        {
            try
            {
                using (await _proxyOperationLock.WaitAsync())
                {
                    var dialog = new ProxyPopup();
                    if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary) return;
                    var response = await ProtoService.SendAsync(new AddProxy(new Proxy(dialog.Server, dialog.Port, dialog.Type), true, string.Empty));
                    if (response is Error error) throw new InvalidOperationException(error.Message);
                    if (response is AddedProxy proxy)
                    {
                        var connection = new ProxyViewModel(proxy);
                        await OnProxyUIAsync(() =>
                        {
                            Items.Add(connection);
                            if (proxy.IsEnabled) _enabledProxyId = proxy.Id;
                            SelectedItem = connection;
                            Handle(CacheService.GetConnectionState(), _enabledProxyId);
                        });
                        await UpdateAsync(connection);
                    }
                }
            }
            catch (Exception ex) { ProxyFailure(ex); }
        }

        public RelayCommand<ConnectionViewModel> EnableCommand { get; }
        private async void EnableExecute(ConnectionViewModel connection)
        {
            if (connection == null) return;
            try
            {
                using (await _proxyOperationLock.WaitAsync())
                {
                    var response = connection is ProxyViewModel proxy
                        ? await ProtoService.SendAsync(new EnableProxy(proxy.Id))
                        : await ProtoService.SendAsync(new DisableProxy());
                    if (response is Error error) throw new InvalidOperationException(error.Message);
                    if (!(response is Ok)) return;
                    await OnProxyUIAsync(() =>
                    {
                        _enabledProxyId = connection.Id;
                        SelectedItem = connection;
                        Handle(CacheService.GetConnectionState(), _enabledProxyId);
                    });
                }
                await UpdateAsync(connection);
            }
            catch (Exception ex) { ProxyFailure(ex); }
        }

        public RelayCommand<ConnectionViewModel> EditCommand { get; }
        private async void EditExecute(ConnectionViewModel connection)
        {
            if (!(connection is ProxyViewModel original) || original.IsBuiltIn) return;
            try
            {
                using (await _proxyOperationLock.WaitAsync())
                {
                    var wasEnabled = original.IsEnabled;
                    var dialog = new ProxyPopup(original);
                    if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary) return;
                    var response = await ProtoService.SendAsync(new EditProxy(connection.Id, new Proxy(dialog.Server, dialog.Port, dialog.Type), wasEnabled, string.Empty));
                    if (response is Error error) throw new InvalidOperationException(error.Message);
                    if (response is AddedProxy proxy)
                    {
                        var edited = new ProxyViewModel(proxy);
                        await OnProxyUIAsync(() =>
                        {
                            var index = Items.IndexOf(connection);
                            if (index < 0) return;
                            Items[index] = edited;
                            if (proxy.IsEnabled) _enabledProxyId = proxy.Id;
                            else if (_enabledProxyId == connection.Id) _enabledProxyId = 0;
                            SelectedItem = Items.FirstOrDefault(x => x.Id == _enabledProxyId);
                            Handle(CacheService.GetConnectionState(), _enabledProxyId);
                        });
                        await UpdateAsync(edited);
                    }
                }
            }
            catch (Exception ex) { ProxyFailure(ex); }
        }

        public RelayCommand<ProxyViewModel> RemoveCommand { get; }
        private async void RemoveExecute(ProxyViewModel proxy)
        {
            if (proxy == null || proxy.IsBuiltIn) return;
            try
            {
                using (await _proxyOperationLock.WaitAsync())
                {
                    if (await MessagePopup.ShowAsync(Strings.Resources.DeleteProxy, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel) != ContentDialogResult.Primary) return;
                    var response = await ProtoService.SendAsync(new RemoveProxy(proxy.Id));
                    if (response is Error error) throw new InvalidOperationException(error.Message);
                    if (response is Ok) await OnProxyUIAsync(() =>
                    {
                        Items.Remove(proxy);
                        if (_enabledProxyId == proxy.Id) _enabledProxyId = 0;
                        SelectedItem = Items.FirstOrDefault(x => x.Id == _enabledProxyId);
                        Handle(CacheService.GetConnectionState(), _enabledProxyId);
                    });
                }
            }
            catch (Exception ex) { ProxyFailure(ex); }
        }

        public RelayCommand<ProxyViewModel> ShareCommand { get; }
        private async void ShareExecute(ProxyViewModel proxy)
        {
            var response = await ProtoService.SendAsync(new GetInternalLink(new InternalLinkTypeProxy(proxy.Proxy), false));
            if (response is HttpUrl link && Uri.TryCreate(link.Url, UriKind.Absolute, out Uri uri))
            {
                await SharePopup.GetForCurrentView().ShowAsync(uri, Strings.Resources.Proxy);
            }
        }

        public RelayCommand<ProxyViewModel> CopyLinkCommand { get; }
        private async void CopyLinkExecute(ProxyViewModel proxy)
        {
            var response = await ProtoService.SendAsync(new GetInternalLink(new InternalLinkTypeProxy(proxy.Proxy), false));
            if (response is HttpUrl link && Uri.TryCreate(link.Url, UriKind.Absolute, out Uri uri))
            {
                var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
                dataPackage.SetText(link.Url);
                ClipboardEx.TrySetContent(dataPackage);
                await MessagePopup.ShowAsync(Strings.Resources.LinkCopied, Strings.Resources.UseProxyTelegram, Strings.Resources.OK);
            }
        }

        private void MarkAsEnabled(ConnectionViewModel connection)
        {
            foreach (var item in Items)
            {
                item.IsEnabled = item.Id == connection.Id;
            }
        }
    }

    public class ConnectionViewModel : BindableBase
    {
        private ConnectionStatus _status = new ConnectionStatusChecking();
        public ConnectionStatus Status
        {
            get
            {
                return _status;
            }
            set
            {
                Set(ref _status, value);
            }
        }

        public double Seconds { get; set; }
        public Error Error { get; set; }

        private bool _isEnabled;
        public virtual bool IsEnabled
        {
            get => _isEnabled;
            set => Set(ref _isEnabled, value);
        }
        public virtual int Id { get; private set; }
    }

    public class ProxyViewModel : ConnectionViewModel
    {
        private readonly AddedProxy _proxy;

        public ProxyViewModel(AddedProxy proxy)
        {
            _proxy = proxy;
        }

        public Proxy Proxy => _proxy.Proxy;
        public ProxyType Type => _proxy.Proxy.Type;
        public override bool IsEnabled
        {
            get => _proxy.IsEnabled;
            set
            {
                if (_proxy.IsEnabled == value) return;
                _proxy.IsEnabled = value;
                RaisePropertyChanged();
            }
        }
        public int LastUsedDate => _proxy.LastUsedDate;
        public int Port => _proxy.Proxy.Port;
        public string Server => _proxy.Proxy.Server;
        public bool IsBuiltIn => TgWsProxyService.IsBuiltIn(Proxy);
        public string DisplayName => IsBuiltIn ? "TG WS Proxy" : $"{Server}:{Port}";
        public string TypeLabel
        {
            get
            {
                if (IsBuiltIn) return "WebSocket";
                if (Type is ProxyTypeSocks5)
                {
                    return "SOCKS5";
                }

                if (Type is ProxyTypeHttp)
                {
                    return "HTTP";
                }

                if (Type is ProxyTypeMtproto)
                {
                    return "MTProto";
                }

                return "Proxy";
            }
        }
        public override int Id => _proxy.Id;
    }

    public interface ConnectionStatus
    {
    }

    public class ConnectionStatusChecking : ConnectionStatus
    {
    }

    public class ConnectionStatusConnecting : ConnectionStatus
    {
    }

    public class ConnectionStatusReady : ConnectionStatus
    {
        public ConnectionStatusReady(bool connected, double seconds)
        {
            IsConnected = connected;
            Seconds = seconds;
        }

        public bool IsConnected { get; private set; }
        public double Seconds { get; private set; }
    }

    public class ConnectionStatusError : ConnectionStatus
    {
        public ConnectionStatusError(Error error)
        {
            Error = error;
        }

        public Error Error { get; private set; }
    }
}
