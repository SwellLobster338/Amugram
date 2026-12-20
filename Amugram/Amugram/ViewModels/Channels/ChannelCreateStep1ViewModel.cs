using System;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Entities;
using Amugram.Services;
using Amugram.Views.Channels;
using Newtonsoft.Json;
using Windows.Storage;
using Windows.UI.Xaml.Media;

namespace Amugram.ViewModels.Channels
{
    public class ChannelCreateStep1ViewModel : TLViewModelBase
    {
        public ChannelCreateStep1ViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute, CanCreate);
            EditPhotoCommand = new RelayCommand<StorageMedia>(EditPhotoExecute, CanEditPhoto);
        }

        private InputChatPhoto _inputPhoto;
        private int _photoSelectionVersion;
        private bool _isPreparingPhoto;
        private bool _isCreating;
        private bool _didCreate;
        private bool _photoApplicationStarted;

        private string _title;
        public string Title
        {
            get
            {
                return _title;
            }
            set
            {
                Set(ref _title, value);
                RaiseCommandStates();
            }
        }

        private string _about;
        public string About
        {
            get
            {
                return _about;
            }
            set
            {
                Set(ref _about, value);
            }
        }

        private ImageSource _preview;
        public ImageSource Preview
        {
            get
            {
                return _preview;
            }
            set
            {
                Set(ref _preview, value);
            }
        }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            await CreateChannelAsync();
        }

        private bool CanCreate()
        {
            return !string.IsNullOrWhiteSpace(Title) && !_isCreating && !_didCreate && !_isPreparingPhoto;
        }

        private bool CanEditPhoto(StorageMedia media)
        {
            return media is StoragePhoto && !_isCreating && !_didCreate;
        }

        private void RaiseCommandStates()
        {
            SendCommand?.RaiseCanExecuteChanged();
            EditPhotoCommand?.RaiseCanExecuteChanged();
        }

        private async Task CreateChannelAsync()
        {
            if (!CanCreate())
            {
                return;
            }

            _isCreating = true;
            RaiseCommandStates();
            try
            {
                BaseObject response;
                try
                {
                    response = await ProtoService.SendAsync(new CreateNewSupergroupChat(_title, false, true, _about ?? string.Empty, null, 0, false));
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Failure(ex, "ChannelCreate.Create");
                    return;
                }

                if (response is Error error)
                {
                    AlertsService.ShowAddUserAlert(Dispatcher, error.Message, true);
                    return;
                }

                if (!(response is Chat chat))
                {
                    StartupDiagnostics.Failure(new InvalidOperationException("CreateNewSupergroupChat returned no Chat."), "ChannelCreate.Create");
                    return;
                }

                _didCreate = true;
                RaiseCommandStates();

                if (_inputPhoto != null && !_photoApplicationStarted)
                {
                    _photoApplicationStarted = true;
                    try
                    {
                        var photoResponse = await ProtoService.SendAsync(new SetChatPhoto(chat.Id, _inputPhoto));
                        if (photoResponse is Error photoError)
                        {
                            StartupDiagnostics.Failure(new InvalidOperationException("SetChatPhoto failed: " + photoError.Message), "ChannelCreate.Photo");
                        }
                        else if (!(photoResponse is Ok))
                        {
                            StartupDiagnostics.Failure(new InvalidOperationException("SetChatPhoto returned no Ok."), "ChannelCreate.Photo");
                        }
                    }
                    catch (Exception ex)
                    {
                        StartupDiagnostics.Failure(ex, "ChannelCreate.Photo");
                    }
                }

                NavigationService.Navigate(typeof(ChannelCreateStep2Page), chat.Id);
                NavigationService.RemoveLast();
                NavigationService.RemoveLast();
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "ChannelCreate.CreateFlow");
            }
            finally
            {
                _isCreating = false;
                RaiseCommandStates();
            }
        }

        public RelayCommand<StorageMedia> EditPhotoCommand { get; }
        private async void EditPhotoExecute(StorageMedia media)
        {
            await SelectPhotoAsync(media);
        }

        private async Task SelectPhotoAsync(StorageMedia media)
        {
            if (!CanEditPhoto(media))
            {
                return;
            }

            var selectionVersion = ++_photoSelectionVersion;
            _isPreparingPhoto = true;
            RaiseCommandStates();

            try
            {
                var file = media.File;
                var preview = await ImageHelper.CropAndPreviewAsync(file, media.EditState);

                if (selectionVersion != _photoSelectionVersion || _isCreating || _didCreate)
                {
                    return;
                }

                var inputPhoto = new InputChatPhotoStatic(await file.ToGeneratedAsync(
                    ConversionType.Compress,
                    JsonConvert.SerializeObject(media.EditState)));
                if (selectionVersion != _photoSelectionVersion || _isCreating || _didCreate)
                {
                    return;
                }

                _inputPhoto = inputPhoto;
                Preview = preview;
            }
            catch (Exception ex)
            {
                if (selectionVersion == _photoSelectionVersion)
                {
                    StartupDiagnostics.Failure(ex, "ChannelCreate.PhotoPreview");
                }
            }
            finally
            {
                if (selectionVersion == _photoSelectionVersion)
                {
                    _isPreparingPhoto = false;
                    RaiseCommandStates();
                }
            }
        }
    }
}
