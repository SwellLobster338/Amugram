using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.Views;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Communities
{
    public sealed class CommunityViewModel : TLViewModelBase,
        IHandle<UpdateCommunity>,
        IHandle<UpdateCommunityFullInfo>
    {
        private bool _nameIsDirty;
        private bool _isSaving;
        private bool _isActive;
        private bool _isSubscribed;
        private int _loadGeneration;
        private int _saveGeneration;
        private Community _community;
        private CommunityFullInfo _fullInfo;
        private string _name;
        private string _loadError;
        private bool _isEmpty;

        public CommunityViewModel(IProtoService protoService, ICacheService cacheService,
            ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Chats = new ObservableCollection<CommunityChat>();
            SaveNameCommand = new RelayCommand(SaveNameExecute, CanSaveNameExecute);
            RetryCommand = new RelayCommand(RetryExecute, CanRetryExecute);
        }

        public long CommunityId { get; private set; }

        public ObservableCollection<CommunityChat> Chats { get; }

        public RelayCommand SaveNameCommand { get; }

        public RelayCommand RetryCommand { get; }

        public Community Community
        {
            get { return _community; }
            private set
            {
                if (Set(ref _community, value))
                {
                    if (!_nameIsDirty || !CanRename)
                    {
                        _nameIsDirty = false;
                        _name = value?.Name ?? string.Empty;
                        RaisePropertyChanged(nameof(Name));
                    }

                    RaisePropertyChanged(nameof(CanRename));
                    RaiseSaveCommandChanged();
                }
            }
        }

        public CommunityFullInfo FullInfo
        {
            get { return _fullInfo; }
            private set
            {
                if (Set(ref _fullInfo, value))
                {
                    UpdateChats(value?.Chats);

                    IsEmpty = value != null && Chats.Count == 0;
                    IsLoading = false;
                    if (value != null)
                    {
                        LoadError = null;
                    }
                    RaiseRetryCommandChanged();
                }
            }
        }

        public string Name
        {
            get { return _name; }
            set
            {
                if (Set(ref _name, value))
                {
                    _nameIsDirty = true;
                    RaiseSaveCommandChanged();
                }
            }
        }

        public bool CanRename
        {
            get
            {
                if (_community == null || !_community.HaveAccess)
                {
                    return false;
                }

                if (_community.Status is CommunityMemberStatusCreator)
                {
                    return true;
                }

                var administrator = _community.Status as CommunityMemberStatusAdministrator;
                return administrator?.Rights?.CanChangeInfo == true;
            }
        }

        public bool CanSaveName => CanRename && _nameIsDirty && !_isSaving
            && !string.IsNullOrWhiteSpace(_name) && _name.Trim().Length <= 128;

        public bool IsSaving
        {
            get { return _isSaving; }
            private set
            {
                if (Set(ref _isSaving, value))
                {
                    RaiseSaveCommandChanged();
                }
            }
        }

        public bool IsEmpty
        {
            get { return _isEmpty; }
            private set { Set(ref _isEmpty, value); }
        }

        public string LoadError
        {
            get { return _loadError; }
            private set { Set(ref _loadError, value); }
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            if (!(parameter is long communityId) || communityId <= 0)
            {
                _isActive = false;
                _loadGeneration++;
                _saveGeneration++;
                if (_isSubscribed)
                {
                    Aggregator.Unsubscribe(this);
                    _isSubscribed = false;
                }
                CommunityId = 0;
                _nameIsDirty = false;
                _name = string.Empty;
                RaisePropertyChanged(nameof(Name));
                Community = null;
                FullInfo = null;
                IsLoading = false;
                IsSaving = false;
                LoadError = LocaleService.Current.GetString("CommunityLoadError");
                RaiseRetryCommandChanged();
                return Task.CompletedTask;
            }

            if (CommunityId != communityId)
            {
                _loadGeneration++;
                _saveGeneration++;
                CommunityId = communityId;
                _nameIsDirty = false;
                _name = string.Empty;
                RaisePropertyChanged(nameof(Name));
                IsSaving = false;
                FullInfo = null;
                LoadError = null;
                IsEmpty = false;
                IsLoading = false;
            }

            CommunityId = communityId;
            _isActive = true;
            LoadError = null;
            IsEmpty = false;
            if (!_isSubscribed)
            {
                Aggregator.Subscribe(this);
                _isSubscribed = true;
            }

            Community = ProtoService.GetCommunity(communityId);
            if (Community != null && !Community.HaveAccess)
            {
                ShowNoAccess();
                return Task.CompletedTask;
            }

            var fullInfo = ProtoService.GetCommunityFull(communityId);
            if (fullInfo != null)
            {
                FullInfo = fullInfo;
            }
            else
            {
                // A page can be re-entered for the same ID after its cached full
                // info has been evicted. Do not retain stale rows while reloading:
                // load failure must leave a retryable error state, not a stuck spinner.
                FullInfo = null;
                IsLoading = true;
                RaiseRetryCommandChanged();
                RequestFullInfo();
            }

            return Task.CompletedTask;
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            _isActive = false;
            _loadGeneration++;
            IsLoading = false;
            if (_isSubscribed)
            {
                Aggregator.Unsubscribe(this);
                _isSubscribed = false;
            }
            RaiseRetryCommandChanged();
            return Task.CompletedTask;
        }

        private void RequestFullInfo()
        {
            if (!_isActive)
            {
                return;
            }

            if (Community != null && !Community.HaveAccess)
            {
                ShowNoAccess();
                return;
            }

            IsLoading = true;
            LoadError = null;
            IsEmpty = false;
            RaiseRetryCommandChanged();

            var id = CommunityId;
            var generation = ++_loadGeneration;
            try
            {
                ProtoService.Send(new LoadCommunityFullInfo(id), result =>
                {
                    // LoadCommunityFullInfo returns Ok and publishes the loaded data
                    // through UpdateCommunityFullInfo. If another route populated
                    // the cache before this callback, consume it immediately.
                    if (result is Ok && ProtoService.TryGetCommunityFull(id, out CommunityFullInfo fullInfo)
                        && fullInfo != null)
                    {
                        BeginOnUIThread(() => HandleFullInfoLoaded(id, generation, fullInfo));
                    }
                    else if (result is Error)
                    {
                        BeginOnUIThread(() => HandleFullInfoLoadFailure(id, generation));
                    }
                });
            }
            catch
            {
                BeginOnUIThread(() => HandleFullInfoLoadFailure(id, generation));
            }
        }

        private void HandleFullInfoLoaded(long id, int generation, CommunityFullInfo fullInfo)
        {
            if (!_isActive || id != CommunityId || generation != _loadGeneration)
            {
                return;
            }

            if (Community != null && !Community.HaveAccess)
            {
                ShowNoAccess();
                return;
            }

            if (fullInfo == null)
            {
                HandleFullInfoLoadFailure(id, generation);
                return;
            }

            FullInfo = fullInfo;
        }

        private void HandleFullInfoLoadFailure(long id, int generation)
        {
            if (!_isActive || id != CommunityId || generation != _loadGeneration || FullInfo != null)
            {
                return;
            }

            if (Community != null && !Community.HaveAccess)
            {
                ShowNoAccess();
                return;
            }

            IsLoading = false;
            LoadError = LocaleService.Current.GetString("CommunityLoadError");
            RaiseRetryCommandChanged();
        }

        private void ShowNoAccess()
        {
            _loadGeneration++;
            FullInfo = null;
            IsLoading = false;
            LoadError = LocaleService.Current.GetString("CommunityNoAccess");
            RaiseRetryCommandChanged();
        }

        public void Handle(UpdateCommunity update)
        {
            if (!_isActive || update.Community?.Id != CommunityId)
            {
                return;
            }

            BeginOnUIThread(() =>
            {
                if (!_isActive || update.Community.Id != CommunityId)
                {
                    return;
                }

                Community = update.Community;
                if (!update.Community.HaveAccess)
                {
                    ShowNoAccess();
                }
                else if (FullInfo == null && !IsLoading)
                {
                    RequestFullInfo();
                }
            });
        }

        public void Handle(UpdateCommunityFullInfo update)
        {
            if (!_isActive || update.CommunityId != CommunityId)
            {
                return;
            }

            BeginOnUIThread(() =>
            {
                if (!_isActive || update.CommunityId != CommunityId)
                {
                    return;
                }

                if (Community != null && !Community.HaveAccess)
                {
                    ShowNoAccess();
                }
                else if (update.CommunityFullInfo == null)
                {
                    FullInfo = null;
                    IsLoading = false;
                    LoadError = LocaleService.Current.GetString("CommunityLoadError");
                    RaiseRetryCommandChanged();
                }
                else
                {
                    FullInfo = update.CommunityFullInfo;
                }
            });
        }

        public void OpenChat(long chatId)
        {
            if (chatId > 0)
            {
                NavigationService.Navigate(typeof(ChatPage), chatId);
            }
        }

        private bool CanSaveNameExecute()
        {
            return CanSaveName;
        }

        public bool CanRetry => CommunityId > 0 && Community?.HaveAccess != false
            && FullInfo == null && !IsLoading;

        private bool CanRetryExecute()
        {
            return CanRetry;
        }

        private void RetryExecute()
        {
            if (!CanRetry)
            {
                return;
            }

            RequestFullInfo();
        }

        private async void SaveNameExecute()
        {
            if (!CanSaveName)
            {
                return;
            }

            var communityId = CommunityId;
            var generation = ++_saveGeneration;
            IsSaving = true;
            var newName = _name.Trim();
            try
            {
                var response = await ProtoService.SendAsync(new SetCommunityName(communityId, newName));
                if (!_isActive || communityId != CommunityId || generation != _saveGeneration)
                {
                    return;
                }

                if (response is Error error)
                {
                    await MessagePopup.ShowAsync(error.Message, LocaleService.Current.GetString("AppName"),
                        LocaleService.Current.GetString("OK"));
                    return;
                }

                if (string.Equals(_name, newName, StringComparison.Ordinal))
                {
                    _nameIsDirty = false;
                }
                RaiseSaveCommandChanged();
            }
            catch (System.Exception exception)
            {
                if (_isActive && communityId == CommunityId && generation == _saveGeneration)
                {
                    await MessagePopup.ShowAsync(exception.Message, LocaleService.Current.GetString("AppName"),
                        LocaleService.Current.GetString("OK"));
                }
            }
            finally
            {
                if (communityId == CommunityId && generation == _saveGeneration)
                {
                    IsSaving = false;
                }
            }
        }

        private void RaiseSaveCommandChanged()
        {
            RaisePropertyChanged(nameof(CanSaveName));
            SaveNameCommand?.RaiseCanExecuteChanged();
        }

        private void RaiseRetryCommandChanged()
        {
            RaisePropertyChanged(nameof(CanRetry));
            RetryCommand?.RaiseCanExecuteChanged();
        }

        private void UpdateChats(IEnumerable<CommunityChat> source)
        {
            var updated = new List<CommunityChat>();
            if (source != null)
            {
                foreach (var chat in source)
                {
                    if (chat == null || FindChatIndex(updated, chat.ChatId, 0) >= 0)
                    {
                        continue;
                    }

                    updated.Add(chat);
                }

            }

            for (var index = Chats.Count - 1; index >= 0; index--)
            {
                if (FindChatIndex(updated, Chats[index].ChatId, 0) < 0)
                {
                    Chats.RemoveAt(index);
                }
            }

            for (var index = 0; index < updated.Count; index++)
            {
                var target = updated[index];
                var current = FindChatIndex(Chats, target.ChatId, index);
                if (current < 0)
                {
                    Chats.Insert(index, target);
                    continue;
                }

                if (current != index)
                {
                    Chats.Move(current, index);
                }

                if (!HaveSameState(Chats[index], target))
                {
                    Chats[index] = target;
                }
            }

            while (Chats.Count > updated.Count)
            {
                Chats.RemoveAt(Chats.Count - 1);
            }
        }

        private static int FindChatIndex(IList<CommunityChat> chats, long chatId, int startIndex)
        {
            for (var index = startIndex; index < chats.Count; index++)
            {
                if (chats[index]?.ChatId == chatId)
                {
                    return index;
                }
            }

            return -1;
        }

        private static bool HaveSameState(CommunityChat left, CommunityChat right)
        {
            return left != null && right != null
                && left.ChatId == right.ChatId
                && left.IsHidden == right.IsHidden
                && left.CanViewHistory == right.CanViewHistory;
        }
    }
}
