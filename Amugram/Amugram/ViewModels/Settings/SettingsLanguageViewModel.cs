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
using Amugram.Views.Host;
using Windows.ApplicationModel.Resources.Core;
using Windows.Globalization;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsLanguageViewModel : TLViewModelBase
    {
        private readonly ILocaleService _localeService;

        public SettingsLanguageViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, ILocaleService localeService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _localeService = localeService;

            Items = new MvxObservableCollection<LanguagePackInfo>();

            ChangeCommand = new RelayCommand<LanguagePackInfo>(ChangeExecute);
            DeleteCommand = new RelayCommand<LanguagePackInfo>(DeleteExecute);
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            var response = await ProtoService.SendAsync(new GetLocalizationTargetInfo(false));
            if (response is LocalizationTargetInfo pack)
            {
                _languages.Clear();
                _languages.AddRange(pack.LanguagePacks.OrderByDescending(x => x.IsInstalled).ThenBy(x => x.IsBeta).ThenBy(x => x.Name));
                PromoteLanguage("en");
                PromoteLanguage(ProtoService.Options.GetValue<string>("suggested_language_pack_id"));
                PromoteLanguage(SettingsService.Current.LanguagePackId);
                FilterLanguages();
                SelectedItem = pack.LanguagePacks.FirstOrDefault(x => x.Id == SettingsService.Current.LanguagePackId);
                HasLoadedLanguages = true;
            }
        }

        public MvxObservableCollection<LanguagePackInfo> Items { get; private set; }
        private bool _hasLoadedLanguages;
        public bool HasLoadedLanguages
        {
            get => _hasLoadedLanguages;
            private set => Set(ref _hasLoadedLanguages, value);
        }
        private readonly List<LanguagePackInfo> _languages = new List<LanguagePackInfo>();
        private string _query;
        public string Query { get => _query; set { if (Set(ref _query, value)) FilterLanguages(); } }
        private void PromoteLanguage(string id)
        {
            var item = _languages.FirstOrDefault(x => x.Id == id);
            if (item == null) return;
            _languages.Remove(item); _languages.Insert(0, item);
        }
        internal static bool MatchesLanguage(LanguagePackInfo language, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            var comparison = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
            var value = query.Trim();
            return comparison.IsPrefix(language.Name ?? string.Empty, value, System.Globalization.CompareOptions.IgnoreCase)
                || comparison.IsPrefix(language.NativeName ?? string.Empty, value, System.Globalization.CompareOptions.IgnoreCase);
        }
        private void FilterLanguages() => Items.ReplaceWith(_languages.Where(x => MatchesLanguage(x, Query)));
        public bool IsPremium => ProtoService.GetUser(ProtoService.Options.MyId)?.IsPremium == true;
        public bool TranslateMessages
        {
            get => DesktopTranslationPreferences.Messages(ProtoService);
            set { DesktopTranslationPreferences.SetMessages(ProtoService, value); RaisePropertyChanged(); }
        }
        public bool TranslateChats => IsPremium && DesktopTranslationPreferences.Chats(ProtoService);
        public async void ChangeTranslateChat()
        {
            if (!IsPremium)
            {
                await MessagePopup.ShowAsync(LocaleService.Current.GetString("Desktop.UnlockPremium"), Strings.Resources.AppName, Strings.Resources.OK);
                return;
            }
            DesktopTranslationPreferences.SetChats(ProtoService, !TranslateChats);
            RaisePropertyChanged(nameof(TranslateChats));
        }

        private LanguagePackInfo _selectedItem;
        public LanguagePackInfo SelectedItem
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

        public RelayCommand<LanguagePackInfo> ChangeCommand { get; }
        private async void ChangeExecute(LanguagePackInfo info)
        {
            if (info == null || IsLoading) return;
            IsLoading = true;
            try
            {
            var response = await _localeService.SetLanguageAsync(info, true);
            if (response is Ok)
            {
                //ApplicationLanguages.PrimaryLanguageOverride = info.Id;
                //ResourceContext.GetForCurrentView().Reset();
                //ResourceContext.GetForViewIndependentUse().Reset();

                //TLWindowContext.GetForCurrentView().NavigationServices.Remove(NavigationService);
                //BootStrapper.Current.NavigationService.Reset();

                foreach (var window in WindowContext.ActiveWrappers)
                {
                    window.Dispatcher.Dispatch(() =>
                    {
                        ResourceContext.GetForCurrentView().Reset();
                        ResourceContext.GetForViewIndependentUse().Reset();

                        if (window.Content is RootPage root)
                        {
                            window.Dispatcher.Dispatch(() =>
                            {
                                root.UpdateComponent();
                            });
                        }
                    });
                }
            }

            else if (response is Error error) await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK); }
            finally { IsLoading = false; }
        }

        public RelayCommand<LanguagePackInfo> DeleteCommand { get; }
        private async void DeleteExecute(LanguagePackInfo info)
        {
            var confirm = await MessagePopup.ShowAsync(Strings.Resources.DeleteLocalization, Strings.Resources.AppName, Strings.Resources.Delete, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            var result = await ProtoService.SendAsync(new DeleteLanguagePack(info.Id));
            if (!(result is Ok))
            {
                if (result is Error error) await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
                return;
            }
            _languages.Remove(info);
            Items.Remove(info);

            if (info.Id != SettingsService.Current.LanguagePackId)
            {
                return;
            }

            var fallback = _languages.FirstOrDefault(x => x.Id == ApplicationLanguages.Languages[0]) ?? _languages.FirstOrDefault(x => x.Id == "en");
            if (fallback != null)
            {
                ChangeExecute(fallback);
            }
        }
    }
}
