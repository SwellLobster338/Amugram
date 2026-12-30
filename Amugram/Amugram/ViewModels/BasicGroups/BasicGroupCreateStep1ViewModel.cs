using System;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Entities;
using Amugram.Services;
using Amugram.Views.Popups;
using Newtonsoft.Json;
using Windows.Storage;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.ViewModels.BasicGroups
{
    public class BasicGroupCreateStep1ViewModel : TLViewModelBase
    {
        public BasicGroupCreateStep1ViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = new MvxObservableCollection<Chat>();

            AddCommand = new RelayCommand(AddExecute, CanAdd);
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
                SendCommand.RaiseCanExecuteChanged();
            }
        }

        private BitmapImage _preview;
        public BitmapImage Preview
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

        public MvxObservableCollection<Chat> Items { get; private set; }

        public RelayCommand AddCommand { get; }
        private bool CanAdd()
        {
            return !_isCreating && !_didCreate;
        }

        private async void AddExecute()
        {
            if (!CanAdd())
            {
                return;
            }

            try
            {
                var chats = await SharePopup.PickChatsAsync(
                    Strings.Resources.SelectContacts,
                    GetParticipantChats().Select(x => x.Id).ToArray(),
                    SearchChatsType.GroupParticipants);
                if (chats != null && CanAdd())
                {
                    Items.ReplaceWith(chats.Where(IsValidParticipantChat));
                }
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "BasicGroupCreate.AddMembers");
            }
            finally
            {
                RaiseCommandStates();
            }
        }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            await CreateBasicGroupAsync();
        }

        private bool CanCreate()
        {
            return !string.IsNullOrWhiteSpace(Title)
                && Items != null
                && GetParticipantChats().Any()
                && !_isPreparingPhoto
                && !_isCreating
                && !_didCreate;
        }

        private bool CanEditPhoto(StorageMedia media)
        {
            return media is StoragePhoto && !_isCreating && !_didCreate;
        }

        private void RaiseCommandStates()
        {
            AddCommand?.RaiseCanExecuteChanged();
            SendCommand?.RaiseCanExecuteChanged();
            EditPhotoCommand?.RaiseCanExecuteChanged();
        }

        private async Task CreateBasicGroupAsync()
        {
            if (!CanCreate())
            {
                return;
            }

            var maxSize = CacheService.Options.BasicGroupSizeMax;

            // Revalidate at the final model boundary: the picker can return cached
            // service/deleted/self peers and the collection can outlive a refresh.
            var peers = GetParticipantChats()
                .Select(x => ((ChatTypePrivate)x.Type).UserId)
                .Distinct()
                .ToArray();
            if (peers.Length == 0)
            {
                return;
            }
            if (peers.Length > maxSize)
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
                    response = await ProtoService.SendAsync(new CreateNewBasicGroupChat(peers, _title, 0));
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Failure(ex, "BasicGroupCreate.Create");
                    return;
                }

                if (response is Error error)
                {
                    AlertsService.ShowAddUserAlert(Dispatcher, error.Message, false);
                    return;
                }

                if (!(response is CreatedBasicGroupChat createdChat))
                {
                    StartupDiagnostics.Failure(new InvalidOperationException("CreateNewBasicGroupChat returned no CreatedBasicGroupChat."), "BasicGroupCreate.Create");
                    return;
                }

                _didCreate = true;
                RaiseCommandStates();

                if (_inputPhoto != null && !_photoApplicationStarted)
                {
                    _photoApplicationStarted = true;
                    try
                    {
                        var photoResponse = await ProtoService.SendAsync(new SetChatPhoto(createdChat.ChatId, _inputPhoto));
                        if (photoResponse is Error photoError)
                        {
                            StartupDiagnostics.Failure(new InvalidOperationException("SetChatPhoto failed: " + photoError.Message), "BasicGroupCreate.Photo");
                        }
                        else if (!(photoResponse is Ok))
                        {
                            StartupDiagnostics.Failure(new InvalidOperationException("SetChatPhoto returned no Ok."), "BasicGroupCreate.Photo");
                        }
                    }
                    catch (Exception ex)
                    {
                        StartupDiagnostics.Failure(ex, "BasicGroupCreate.Photo");
                    }
                }

                NavigationService.NavigateToChat(createdChat.ChatId);
                NavigationService.GoBackAt(0, false);
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "BasicGroupCreate.CreateFlow");
            }
            finally
            {
                _isCreating = false;
                RaiseCommandStates();
            }
        }

        private System.Collections.Generic.IEnumerable<Chat> GetParticipantChats()
        {
            return (Items ?? new MvxObservableCollection<Chat>())
                .Where(IsValidParticipantChat);
        }

        private bool IsValidParticipantChat(Chat chat)
        {
            if (!(chat?.Type is ChatTypePrivate privateChat)
                || privateChat.UserId == CacheService.Options.MyId
                || privateChat.UserId == 777000)
            {
                return false;
            }

            var user = CacheService.GetUser(privateChat.UserId);
            return user?.Type is UserTypeRegular && !user.IsSupport;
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
                var preview = new BitmapImage
                {
                    DecodePixelWidth = 128,
                    DecodePixelHeight = 128,
                    DecodePixelType = DecodePixelType.Logical
                };

                using (var stream = await file.OpenReadAsync())
                {
                    await preview.SetSourceAsync(stream);
                }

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
                    StartupDiagnostics.Failure(ex, "BasicGroupCreate.PhotoPreview");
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

        private void ContinueUploadingPhoto()
        {
            //NavigationService.Navigate(typeof(BasicGroupCreateStep2Page), new ChatCreateStep2Tuple(_title, null));
        }
    }
}
