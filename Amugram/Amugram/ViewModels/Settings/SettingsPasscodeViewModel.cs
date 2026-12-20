using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Services.Updates;
using Amugram.Views.Popups;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsPasscodeViewModel : TLViewModelBase, IHandle<UpdatePasscodeLock>
    {
        private readonly IPasscodeService _passcodeService;
        private static readonly int[] AutolockTimeoutOptions = { 0, 60, 300, 3600, 18000 };

        public SettingsPasscodeViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, IPasscodeService passcodeService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _passcodeService = passcodeService;

            EditCommand = new RelayCommand(EditExecute, CanEditExecute);
            AutolockCommand = new RelayCommand(AutolockExecute, CanAutolockExecute);
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            Aggregator.Subscribe(this);
            return base.OnNavigatedToAsync(parameter, mode, state);
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            Aggregator.Unsubscribe(this);
            return base.OnNavigatedFromAsync(pageState, suspending);
        }

        public void Handle(UpdatePasscodeLock update)
        {
            BeginOnUIThread(() =>
            {
                RaisePropertyChanged(() => IsEnabled);
                RaisePropertyChanged(() => AutolockTimeout);
                RaisePropertyChanged(() => IsBiometricsEnabled);
                RaiseCommandCanExecuteChanged();
            });
        }

        public bool IsEnabled
        {
            get
            {
                return _passcodeService.IsEnabled;
            }
        }

        public int AutolockTimeout
        {
            get
            {
                return _passcodeService.AutolockTimeout;
            }
            set
            {
                if (!IsSupportedAutolockTimeout(value))
                {
                    return;
                }

                _passcodeService.AutolockTimeout = value;
                RaisePropertyChanged();
            }
        }

        public bool IsBiometricsEnabled
        {
            get
            {
                return _passcodeService.IsBiometricsEnabled;
            }
            set
            {
                _passcodeService.IsBiometricsEnabled = value;
                RaisePropertyChanged();
            }
        }

        public async Task TogglePasscode()
        {
            if (IsLoading)
            {
                return;
            }

            SetLoading(true);
            try
            {
                if (_passcodeService.IsEnabled)
                {
                    _passcodeService.Reset();
                    RaisePasscodeStateChanged();
                    InactivityHelper.Initialize(0);
                    return;
                }

                var timeout = _passcodeService.AutolockTimeout;
                var dialog = new SettingsPasscodeInputPopup();
                dialog.IsSimple = _passcodeService.IsSimple;

                var confirm = await dialog.ShowQueuedAsync();
                if (confirm == ContentDialogResult.Primary)
                {
                    var passcode = dialog.Passcode;
                    if (string.IsNullOrEmpty(passcode))
                    {
                        await ShowErrorAsync(Strings.Resources.EnterNewFirstPasscode);
                        return;
                    }

                    var simple = dialog.IsSimple;
                    _passcodeService.Set(passcode, simple, timeout);
                    RaisePasscodeStateChanged();

                    InactivityHelper.Initialize(timeout);
                }
            }
            catch (System.Exception exception)
            {
                await ShowErrorAsync(exception);
            }
            finally
            {
                SetLoading(false);
            }
        }

        public RelayCommand EditCommand { get; }
        private async void EditExecute()
        {
            if (!CanEditExecute())
            {
                return;
            }

            SetLoading(true);
            try
            {
                var timeout = _passcodeService.AutolockTimeout;
                var dialog = new SettingsPasscodeInputPopup();
                dialog.IsSimple = _passcodeService.IsSimple;

                var confirm = await dialog.ShowQueuedAsync();
                if (confirm == ContentDialogResult.Primary)
                {
                    var passcode = dialog.Passcode;
                    if (string.IsNullOrEmpty(passcode))
                    {
                        await ShowErrorAsync(Strings.Resources.EnterNewFirstPasscode);
                        return;
                    }

                    var simple = dialog.IsSimple;
                    _passcodeService.Set(passcode, simple, timeout);
                    RaisePasscodeStateChanged();

                    InactivityHelper.Initialize(timeout);
                }
            }
            catch (System.Exception exception)
            {
                await ShowErrorAsync(exception);
            }
            finally
            {
                SetLoading(false);
            }
        }

        public RelayCommand AutolockCommand { get; }
        private async void AutolockExecute()
        {
            if (!CanAutolockExecute())
            {
                return;
            }

            SetLoading(true);
            try
            {
                var timeout = AutolockTimeout;
                var items = new SelectRadioItem[AutolockTimeoutOptions.Length];
                for (var index = 0; index < AutolockTimeoutOptions.Length; index++)
                {
                    var option = AutolockTimeoutOptions[index];
                    items[index] = new SelectRadioItem(option, Locale.FormatAutoLock(option), timeout == option);
                }

                var dialog = new SelectRadioPopup(items);
                dialog.Title = Strings.Resources.AutoLock;
                dialog.PrimaryButtonText = Strings.Resources.OK;
                dialog.SecondaryButtonText = Strings.Resources.Cancel;

                var confirm = await dialog.ShowQueuedAsync();
                if (confirm == ContentDialogResult.Primary
                    && dialog.SelectedIndex is int mode
                    && IsSupportedAutolockTimeout(mode))
                {
                    AutolockTimeout = mode;
                    InactivityHelper.Initialize(mode);
                }
            }
            catch (System.Exception exception)
            {
                await ShowErrorAsync(exception);
            }
            finally
            {
                SetLoading(false);
            }
        }

        private bool CanEditExecute()
        {
            return _passcodeService.IsEnabled && !IsLoading;
        }

        private bool CanAutolockExecute()
        {
            return _passcodeService.IsEnabled && !IsLoading;
        }

        private void SetLoading(bool value)
        {
            if (IsLoading == value)
            {
                return;
            }

            IsLoading = value;
            RaiseCommandCanExecuteChanged();
        }

        private void RaiseCommandCanExecuteChanged()
        {
            EditCommand?.RaiseCanExecuteChanged();
            AutolockCommand?.RaiseCanExecuteChanged();
        }

        private void RaisePasscodeStateChanged()
        {
            RaisePropertyChanged(nameof(IsEnabled));
            RaisePropertyChanged(nameof(AutolockTimeout));
            RaisePropertyChanged(nameof(IsBiometricsEnabled));
            RaiseCommandCanExecuteChanged();
        }

        private static bool IsSupportedAutolockTimeout(int timeout)
        {
            foreach (var option in AutolockTimeoutOptions)
            {
                if (option == timeout)
                {
                    return true;
                }
            }

            return false;
        }

        private static async Task ShowErrorAsync(System.Exception exception)
        {
            var message = string.IsNullOrWhiteSpace(exception?.Message)
                ? Strings.Resources.ErrorOccurred
                : exception.Message;
            await ShowErrorAsync(message);
        }

        private static async Task ShowErrorAsync(string message)
        {
            try
            {
                await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch
            {
                // A failed dialog must not leave the settings flow busy or a toggle stale.
            }
        }
    }
}
