using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels
{
    public class StickerSetViewModel : TLViewModelBase
    {
        public StickerSetViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = new MvxObservableCollection<Sticker>();

            SendCommand = new RelayCommand(SendExecute);
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            IsLoadingStickerSet = true;
            HasError = false;

            try
            {
                if (parameter is long setId)
                {
                    var response = await ProtoService.SendAsync(new GetStickerSet(setId));
                    if (response is StickerSet stickerSet)
                    {
                        ApplyStickerSet(stickerSet);
                    }
                    else
                    {
                        ApplyNotFound();
                    }
                }
                else if (parameter is string name)
                {
                    var response = await ProtoService.SendAsync(new SearchStickerSet(name, false));
                    if (response is StickerSet stickerSet)
                    {
                        ApplyStickerSet(stickerSet);
                    }
                    else
                    {
                        ApplyNotFound();
                    }
                }
                else
                {
                    ApplyNotFound();
                }
            }
            catch (System.Exception ex)
            {
                StartupDiagnostics.TraceImmediate("stickerSet.request.exception type=" + ex.GetType().Name);
                ApplyNotFound();
            }
        }

        private void ApplyStickerSet(StickerSet stickerSet)
        {
            StickerSet = stickerSet;
            Items.ReplaceWith(stickerSet.Stickers);
            HasError = false;
            IsLoadingStickerSet = false;
        }

        private void ApplyNotFound()
        {
            StickerSet = new StickerSet { Title = LocaleService.Current.GetString("ChooseStickerSetNotFound") };
            Items.Clear();
            HasError = true;
            IsLoadingStickerSet = false;
        }

        public void ResetRequestState()
        {
            HasError = false;
            IsLoadingStickerSet = true;
            StickerSet = new StickerSet();
            Items.Clear();
        }

        private bool _isLoadingStickerSet;
        public bool IsLoadingStickerSet
        {
            get => _isLoadingStickerSet;
            private set => Set(ref _isLoadingStickerSet, value);
        }

        private bool _hasError;
        public bool HasError
        {
            get => _hasError;
            private set => Set(ref _hasError, value);
        }

        private StickerSet _stickerSet = new StickerSet();
        public StickerSet StickerSet
        {
            get
            {
                return _stickerSet;
            }
            set
            {
                Set(ref _stickerSet, value);
            }
        }

        public MvxObservableCollection<Sticker> Items { get; private set; }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            var set = _stickerSet;
            if (set == null || set.Id == 0 || IsLoading)
            {
                return;
            }

            IsLoading = true;
            try
            {
                var request = set.IsInstalled
                    ? new ChangeStickerSet(set.Id, set.IsOfficial, set.IsOfficial)
                    : new ChangeStickerSet(set.Id, true, false);
                var result = await ProtoService.SendAsync(request);
                if (result is Error error)
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (System.Exception ex)
            {
                StartupDiagnostics.TraceImmediate("stickerSet.change.exception type=" + ex.GetType().Name);
                await MessagePopup.ShowAsync(Strings.Resources.UnknownError, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally
            {
                IsLoading = false;
            }
        }
    }
}
