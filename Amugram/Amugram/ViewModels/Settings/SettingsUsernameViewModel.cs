using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Entities;
using Amugram.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsUsernameViewModel : TLViewModelBase
    {
        public SettingsUsernameViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute, CanSendExecute);
            CopyCommand = new RelayCommand(CopyExecute);
        }

        private string _username;
        private string _originalUsername = string.Empty;
        private bool _usernameLoaded;
        private bool _isSaving;
        private int _availabilityRequestId;
        private int _navigationRequestId;

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            var navigationRequestId = ++_navigationRequestId;
            _availabilityRequestId++;
            _usernameLoaded = false;
            IsValid = false;
            IsAvailable = false;
            IsLoading = false;
            ErrorMessage = null;
            SendCommand.RaiseCanExecuteChanged();

            var response = await ProtoService.SendAsync(new GetMe());
            if (navigationRequestId != _navigationRequestId)
            {
                return;
            }

            if (response is User user)
            {
                _username = user.GetActiveUsername();
                _originalUsername = _username ?? string.Empty;
                _usernameLoaded = true;
            }

            RaisePropertyChanged(() => Username);
            SendCommand.RaiseCanExecuteChanged();
        }

        public string Username
        {
            get
            {
                return _username;
            }
            set
            {
                if (!Set(ref _username, value))
                {
                    return;
                }

                UpdateIsValid(value);
            }
        }

        private bool _isValid;
        public bool IsValid
        {
            get
            {
                return _isValid;
            }
            set
            {
                Set(ref _isValid, value);
                SendCommand?.RaiseCanExecuteChanged();
            }
        }

        private bool _isAvailable;
        public bool IsAvailable
        {
            get
            {
                return _isAvailable;
            }
            set
            {
                Set(ref _isAvailable, value);
                SendCommand?.RaiseCanExecuteChanged();
            }
        }

        private string _errorMessage;
        public string ErrorMessage
        {
            get
            {
                return _errorMessage;
            }
            set
            {
                Set(ref _errorMessage, value);
            }
        }

        public async void CheckAvailability(string text)
        {
            if (!string.Equals(text, _username, System.StringComparison.Ordinal))
            {
                return;
            }

            if (!IsValidUsername(text))
            {
                IsLoading = false;
                IsAvailable = false;
                SendCommand.RaiseCanExecuteChanged();
                return;
            }

            var requestId = ++_availabilityRequestId;
            IsLoading = true;
            IsAvailable = false;
            ErrorMessage = null;
            SendCommand.RaiseCanExecuteChanged();
            try
            {
                var response = await ProtoService.SendAsync(new SearchPublicChat(text));
                if (requestId != _availabilityRequestId || !string.Equals(text, _username, System.StringComparison.Ordinal))
                {
                    return;
                }

                if (response is Chat chat)
                {
                    if (chat.Type is ChatTypePrivate privata && privata.UserId == CacheService.Options.MyId)
                    {
                        IsAvailable = false;
                        ErrorMessage = null;
                    }
                    else
                    {
                        IsAvailable = false;
                        ErrorMessage = Strings.Resources.UsernameInUse;
                    }
                }
                else if (response is Error error)
                {
                    if (error.TypeEquals(ErrorType.USERNAME_INVALID))
                    {
                        IsAvailable = false;
                        ErrorMessage = Strings.Resources.UsernameInvalid;
                    }
                    else if (error.TypeEquals(ErrorType.USERNAME_OCCUPIED))
                    {
                        IsAvailable = false;
                        ErrorMessage = Strings.Resources.UsernameInUse;
                    }
                    else if (error.TypeEquals(ErrorType.USERNAME_NOT_OCCUPIED))
                    {
                        IsAvailable = true;
                        ErrorMessage = null;
                    }
                    else
                    {
                        IsAvailable = false;
                        ErrorMessage = Strings.Resources.ErrorOccurred;
                    }
                }
                else
                {
                    IsAvailable = false;
                    ErrorMessage = Strings.Resources.ErrorOccurred;
                }
            }
            catch
            {
                if (requestId == _availabilityRequestId)
                {
                    IsAvailable = false;
                    ErrorMessage = Strings.Resources.ErrorOccurred;
                }
            }
            finally
            {
                if (requestId == _availabilityRequestId)
                {
                    IsLoading = false;
                    SendCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool UpdateIsValid(string username)
        {
            _availabilityRequestId++;
            IsValid = IsValidUsername(username);
            IsLoading = false;
            IsAvailable = false;

            if (!IsValid)
            {
                if (string.IsNullOrEmpty(username))
                {
                    ErrorMessage = null;
                }
                else if (username.Length < 5)
                {
                    ErrorMessage = Strings.Resources.UsernameInvalidShort;
                }
                else if (username.Length > 32)
                {
                    ErrorMessage = Strings.Resources.UsernameInvalidLong;
                }
                else if (username[0] >= '0' && username[0] <= '9')
                {
                    ErrorMessage = Strings.Resources.UsernameInvalidStartNumber;
                }
                else
                {
                    ErrorMessage = Strings.Resources.UsernameInvalid;
                }
            }
            else
            {
                IsLoading = true;
                ErrorMessage = null;
            }

            SendCommand.RaiseCanExecuteChanged();
            return IsValid;
        }

        public bool IsValidUsername(string username)
        {
            if (string.IsNullOrEmpty(username))
            {
                return false;
            }

            if (username.Length < 5)
            {
                return false;
            }

            if (username.Length > 32)
            {
                return false;
            }

            if (username[0] >= '0' && username[0] <= '9')
            {
                return false;
            }

            for (int i = 0; i < username.Length; i++)
            {
                if (!MessageHelper.IsValidUsernameSymbol(username[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public RelayCommand SendCommand { get; }
        private bool CanSendExecute()
        {
            if (!_usernameLoaded || _isSaving)
            {
                return false;
            }

            var username = _username ?? string.Empty;
            if (string.Equals(username, _originalUsername, System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (username.Length == 0)
            {
                return !string.IsNullOrEmpty(_originalUsername);
            }

            return IsValid && IsAvailable && !IsLoading;
        }

        private async void SendExecute()
        {
            if (!CanSendExecute())
            {
                return;
            }

            var username = _username ?? string.Empty;
            if (string.Equals(username, _originalUsername, System.StringComparison.OrdinalIgnoreCase))
            {
                NavigationService.GoBack();
                return;
            }

            _isSaving = true;
            ErrorMessage = null;
            SendCommand.RaiseCanExecuteChanged();
            try
            {
                var response = await ProtoService.SendAsync(new SetUsername(username));
                if (response is Ok)
                {
                    NavigationService.GoBack();
                }
                else if (response is Error error)
                {
                    if (error.TypeEquals(ErrorType.USERNAME_NOT_MODIFIED))
                    {
                        NavigationService.GoBack();
                    }
                    else if (error.CodeEquals(ErrorCode.FLOOD))
                    {
                        ErrorMessage = Strings.Resources.FloodWait;
                    }
                    else if (error.TypeEquals(ErrorType.USERNAME_INVALID))
                    {
                        IsAvailable = false;
                        ErrorMessage = Strings.Resources.UsernameInvalid;
                    }
                    else if (error.TypeEquals(ErrorType.USERNAME_OCCUPIED))
                    {
                        IsAvailable = false;
                        ErrorMessage = Strings.Resources.UsernameInUse;
                    }
                    else
                    {
                        ErrorMessage = Strings.Resources.ErrorOccurred;
                    }
                }
                else
                {
                    ErrorMessage = Strings.Resources.ErrorOccurred;
                }
            }
            catch
            {
                ErrorMessage = Strings.Resources.ErrorOccurred;
            }
            finally
            {
                _isSaving = false;
                SendCommand.RaiseCanExecuteChanged();
            }
        }

        public RelayCommand CopyCommand { get; }
        private async void CopyExecute()
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(MeUrlPrefixConverter.Convert(ProtoService, _username));
            ClipboardEx.TrySetContent(dataPackage);

            await MessagePopup.ShowAsync(Strings.Resources.LinkCopied, Strings.Resources.AppName, Strings.Resources.OK);
        }
    }
}
