using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.Views;
using Amugram.Views.Settings;
using Windows.Foundation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using static Amugram.Services.GenerationService;

namespace Amugram.ViewModels
{
    public class SettingsViewModel : TLViewModelBase,
         IDelegable<ISettingsDelegate>,
         IHandle<UpdateUser>,
         IHandle<UpdateUserFullInfo>,
         IHandle<UpdateFile>,
         IHandle<UpdateProfileAccentColors>
    {
        private readonly ISettingsSearchService _searchService;
        private long _selfUserId;
        private User _selfUser;
        private bool _isPremium;
        private bool _hasProfileAccentColors;

        public ISettingsDelegate Delegate { get; set; }

        public SettingsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, ISettingsSearchService searchService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _searchService = searchService;

            AskCommand = new RelayCommand(AskExecute);
            EditPhotoCommand = new RelayCommand<StorageMedia>(EditPhotoExecute);
            NavigateCommand = new RelayCommand<SettingsSearchEntry>(NavigateExecute);

            Results = new MvxObservableCollection<SettingsSearchEntry>();
        }

        private Chat _chat;
        public Chat Chat
        {
            get { return _chat; }
            set { Set(ref _chat, value); }
        }

        public MvxObservableCollection<SettingsSearchEntry> Results { get; private set; }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            await RefreshAccountAsync();
        }

        private Task _accountRefresh;
        private int _accountRefreshGeneration;

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            if (!suspending)
            {
                _accountRefreshGeneration++;
                _accountRefresh = null;
            }
            return base.OnNavigatedFromAsync(pageState, suspending);
        }

        public Task RefreshAccountAsync()
        {
            return _accountRefresh == null || _accountRefresh.IsCompleted ? (_accountRefresh = LoadAccountAsync(_accountRefreshGeneration)) : _accountRefresh;
        }

        public Task<BaseObject> SetEmojiStatusAsync(EmojiStatus emojiStatus)
        {
            return ProtoService.SendAsync(new SetEmojiStatus(emojiStatus));
        }

        public bool CanSetProfileAccentColors => _isPremium && _hasProfileAccentColors;

        public Windows.UI.Xaml.Visibility ProfileAccentColorButtonVisibility =>
            CanSetProfileAccentColors ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;

        public Task<BaseObject> SetProfileAccentColorAsync(int profileAccentColorId)
        {
            if (!CanSetProfileAccentColors || _selfUserId == 0 ||
                !ProtoService.GetAvailableProfileAccentColors().Any(color => color.Id == profileAccentColorId))
            {
                return Task.FromResult<BaseObject>(null);
            }

            var user = _selfUser ?? ProtoService.GetUser(_selfUserId);
            if (user == null)
            {
                return Task.FromResult<BaseObject>(null);
            }

            return ProtoService.SendAsync(new SetProfileAccentColor(profileAccentColorId, user.ProfileBackgroundCustomEmojiId));
        }

        private async Task LoadAccountAsync(int generation)
        {
            // Don't make Settings depend on the timing of the legacy option/user caches.
            // GetMe is authoritative and CreatePrivateChat(force:true) is explicitly
            // allowed to construct the self chat without another network round-trip.
            var me = await ProtoService.SendAsync(new GetMe()) as User;
            if (generation != _accountRefreshGeneration || me == null)
            {
                return;
            }

            Aggregator.Subscribe(this);

            _selfUserId = me.Id;
            _selfUser = me;
            _isPremium = me.IsPremium;
            _hasProfileAccentColors = ProtoService.GetAvailableProfileAccentColors().Count > 0;
            RaisePropertyChanged(nameof(ProfileAccentColorButtonVisibility));

            var response = await ProtoService.SendAsync(new CreatePrivateChat(me.Id, true));
            if (generation != _accountRefreshGeneration) return;
            if (response is Chat chat)
            {
                Chat = chat;
                Delegate?.UpdateChat(chat);
                Delegate?.UpdateUser(chat, me, false);

                var full = ProtoService.GetUserFull(me.Id);
                if (full == null)
                {
                    full = await ProtoService.SendAsync(new GetUserFullInfo(me.Id)) as UserFullInfo;
                }

                if (generation == _accountRefreshGeneration && full != null)
                {
                    Delegate?.UpdateUserFullInfo(chat, me, full, false, false);
                }
            }
        }

        public void Handle(UpdateUser update)
        {
            if (update.User.Id == _selfUserId && _isPremium != update.User.IsPremium)
            {
                BeginOnUIThread(() =>
                {
                    _selfUser = update.User;
                    _isPremium = update.User.IsPremium;
                    RaisePropertyChanged(nameof(ProfileAccentColorButtonVisibility));
                });
            }
            else if (update.User.Id == _selfUserId)
            {
                BeginOnUIThread(() => _selfUser = update.User);
            }

            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata && privata.UserId == update.User.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateUser(chat, update.User, false));
            }
            else if (chat.Type is ChatTypeSecret secret && secret.UserId == update.User.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateUser(chat, update.User, true));
            }
        }

        public void Handle(UpdateUserFullInfo update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata && privata.UserId == update.UserId)
            {
                BeginOnUIThread(() => Delegate?.UpdateUserFullInfo(chat, ProtoService.GetUser(update.UserId), update.UserFullInfo, false, false));
            }
        }

        public void Handle(UpdateFile update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var user = CacheService.GetUser(chat);
            if (user == null)
            {
                return;
            }

            if (user.UpdateFile(update.File))
            {
                BeginOnUIThread(() => Delegate?.UpdateFile(update.File));
            }
        }

        public void Handle(UpdateProfileAccentColors update)
        {
            var hasAvailableColors = ProtoService.GetAvailableProfileAccentColors().Count > 0;
            if (_hasProfileAccentColors != hasAvailableColors)
            {
                BeginOnUIThread(() =>
                {
                    _hasProfileAccentColors = hasAvailableColors;
                    RaisePropertyChanged(nameof(ProfileAccentColorButtonVisibility));
                });
            }
        }



        public RelayCommand<StorageMedia> EditPhotoCommand { get; }
        private async void EditPhotoExecute(StorageMedia media)
        {
            if (media is StorageVideo)
            {
                var props = await media.File.Properties.GetVideoPropertiesAsync();

                var duration = media.EditState.TrimStopTime - media.EditState.TrimStartTime;
                var seconds = duration.TotalSeconds;

                var conversion = new VideoConversion();
                conversion.Mute = true;
                conversion.TrimStartTime = media.EditState.TrimStartTime;
                conversion.TrimStopTime = media.EditState.TrimStartTime + TimeSpan.FromSeconds(Math.Min(seconds, 9.9));
                conversion.Transcode = true;
                conversion.Transform = true;
                //conversion.Rotation = file.EditState.Rotation;
                conversion.OutputSize = new Size(640, 640);
                //conversion.Mirror = transform.Mirror;
                conversion.CropRectangle = new Rect(
                    media.EditState.Rectangle.X * props.Width,
                    media.EditState.Rectangle.Y * props.Height,
                    media.EditState.Rectangle.Width * props.Width,
                    media.EditState.Rectangle.Height * props.Height);

                var rectangle = conversion.CropRectangle;
                rectangle.Width = Math.Min(conversion.CropRectangle.Width, conversion.CropRectangle.Height);
                rectangle.Height = rectangle.Width;

                conversion.CropRectangle = rectangle;

                var generated = await media.File.ToGeneratedAsync(ConversionType.Transcode, JsonConvert.SerializeObject(conversion));
                var response = await ProtoService.SendAsync(new SetProfilePhoto(new InputChatPhotoAnimation(generated, 0), false));
            }
            else
            {
                var generated = await media.File.ToGeneratedAsync(ConversionType.Compress, JsonConvert.SerializeObject(media.EditState));
                var response = await ProtoService.SendAsync(new SetProfilePhoto(new InputChatPhotoStatic(generated), false));
            }
        }

        public RelayCommand AskCommand { get; }
        private async void AskExecute()
        {
            var generation = _accountRefreshGeneration;
            var text = Regex.Replace(Strings.Resources.AskAQuestionInfo, "<!\\[CDATA\\[(.*?)\\]\\]>", "$1");

            var confirm = await MessagePopup.ShowAsync(text, Strings.Resources.AskAQuestion, Strings.Resources.AskButton, Strings.Resources.Cancel);
            if (confirm == ContentDialogResult.Primary && generation == _accountRefreshGeneration)
            {
                var response = await ProtoService.SendAsync(new GetSupportUser());
                if (generation == _accountRefreshGeneration && response is User user)
                {
                    response = await ProtoService.SendAsync(new CreatePrivateChat(user.Id, false));
                    if (generation == _accountRefreshGeneration && response is Chat chat)
                    {
                        NavigationService.NavigateToChat(chat);
                    }
                }
            }
        }

        public void Search(string query)
        {
            Results.ReplaceWith(_searchService.Search(query));
        }

        public RelayCommand<SettingsSearchEntry> NavigateCommand { get; }
        private void NavigateExecute(SettingsSearchEntry entry)
        {
            if (entry is SettingsSearchPage page && page.Page != null)
            {
                if (page.Page == typeof(SettingsPasscodePage))
                {
                    NavigationService.NavigateToPasscode();
                }
                else if (page.Page == typeof(InstantPage))
                {
                    NavigationService.NavigateToInstant(Strings.Resources.TelegramFaqUrl);
                }
                //else if (page.Page == typeof(WalletPage))
                //{
                //    NavigationService.NavigateToWallet();
                //}
                else
                {
                    NavigationService.Navigate(page.Page);
                }
            }
            else if (entry is SettingsSearchFaq faq)
            {
                NavigationService.NavigateToInstant(faq.Url);
            }
            else if (entry is SettingsSearchAction action)
            {
                action.Action();
            }
        }
    }
}
