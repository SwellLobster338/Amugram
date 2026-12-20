using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Converters;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Popups;
using Amugram.Views.Settings;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsStorageViewModel : TLViewModelBase
    {
        public SettingsStorageViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            ChangeTtlCommand = new RelayCommand(ChangeTtlExecute);
            ClearCacheCommand = new RelayCommand(ClearCacheExecute);
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            IsLoading = true;
            TaskCompleted = false;
            StatisticsErrorMessage = null;
            Statistics = null;
            StatisticsFast = null;

            var failureMessage = (string)null;
            try
            {
                var fastTask = SendStorageRequestAsync(new GetStorageStatisticsFast());
                var statisticsTask = SendStorageRequestAsync(new GetStorageStatistics(25));
                var results = await Task.WhenAll(fastTask, statisticsTask);

                var fastResult = results[0];
                if (fastResult.Response is StorageStatisticsFast fastStatistics)
                {
                    StatisticsFast = fastStatistics;
                }
                else
                {
                    failureMessage = ResolveStatisticsFailure(fastResult);
                }

                var statisticsResult = results[1];
                if (statisticsResult.Response is StorageStatistics statistics)
                {
                    Statistics = statistics;
                }
                else
                {
                    StatisticsErrorMessage = ResolveStatisticsFailure(statisticsResult);
                    failureMessage = StatisticsErrorMessage;
                }
            }
            catch
            {
                StatisticsErrorMessage = Strings.Resources.ErrorOccurred;
                failureMessage = StatisticsErrorMessage;
            }
            finally
            {
                IsLoading = false;
                TaskCompleted = true;
            }

            if (!string.IsNullOrWhiteSpace(failureMessage))
            {
                await ShowStatisticsErrorAsync(failureMessage);
            }

            return;
        }

        private async Task<StorageRequestResult> SendStorageRequestAsync(Function function)
        {
            try
            {
                return new StorageRequestResult(await ProtoService.SendAsync(function), null);
            }
            catch
            {
                return new StorageRequestResult(null, Strings.Resources.ErrorOccurred);
            }
        }

        private static string ResolveStatisticsFailure(StorageRequestResult result)
        {
            if (result.Response is Error error && !string.IsNullOrWhiteSpace(error.Message))
            {
                return error.Message;
            }

            return result.ErrorMessage ?? Strings.Resources.ErrorOccurred;
        }

        private async Task ShowStatisticsErrorAsync(string message)
        {
            var fallback = string.IsNullOrWhiteSpace(message) ? Strings.Resources.ErrorOccurred : message;
            try
            {
                await MessagePopup.ShowAsync(fallback, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch
            {
                // The inline statistics status remains visible if a dialog cannot be shown.
            }
        }

        private sealed class StorageRequestResult
        {
            public StorageRequestResult(BaseObject response, string errorMessage)
            {
                Response = response;
                ErrorMessage = errorMessage;
            }

            public BaseObject Response { get; }
            public string ErrorMessage { get; }
        }

        private static string[] ExcludedFileNames = new[] { Constants.WallpaperFileName };

        public int FilesTtl //TODO: KeepMedia
        {
            get
            {
                var enabled = CacheService.Options.UseStorageOptimizer;
                var ttl = (int)CacheService.Options.StorageMaxTimeFromLastAccess;

                return enabled ? ttl / 60 / 60 / 24 : 0;
            }
            set
            {
                CacheService.Options.StorageMaxTimeFromLastAccess = value * 60 * 60 * 24;
                CacheService.Options.UseStorageOptimizer = value > 0;

                RaisePropertyChanged();
            }
        }

        private StorageStatisticsFast _statisticsFast;
        public StorageStatisticsFast StatisticsFast
        {
            get
            {
                return _statisticsFast;
            }
            set
            {
                Set(ref _statisticsFast, value);
            }
        }

        public ObservableCollection<StorageUsageCategory> UsageCategories { get; } = new ObservableCollection<StorageUsageCategory>();

        public override bool IsLoading
        {
            get => base.IsLoading;
            set
            {
                if (base.IsLoading == value)
                {
                    return;
                }

                base.IsLoading = value;
                RaisePropertyChanged(() => ShowStatisticsStatus);
            }
        }

        private string _statisticsErrorMessage;
        public string StatisticsErrorMessage
        {
            get => _statisticsErrorMessage;
            private set
            {
                if (Set(ref _statisticsErrorMessage, value))
                {
                    RaisePropertyChanged(() => StatisticsStatusText);
                    RaisePropertyChanged(() => ShowStatisticsStatus);
                }
            }
        }

        public string StatisticsStatusText => string.IsNullOrWhiteSpace(StatisticsErrorMessage)
            ? Strings.Resources.CacheEmpty
            : StatisticsErrorMessage;

        public bool ShowStatisticsStatus => !IsLoading &&
            (!string.IsNullOrWhiteSpace(StatisticsErrorMessage) || _totalStatistics == null || _totalStatistics.ByFileType.IsEmpty());

        private StorageStatistics _statistics;
        public StorageStatistics Statistics
        {
            get
            {
                return _statistics;
            }
            set
            {
                if (Set(ref _statistics, ProcessTotal(value)))
                {
                    RaisePropertyChanged(() => ShowStatisticsStatus);
                    RaisePropertyChanged(() => StatisticsStatusText);
                }
            }
        }

        private StorageStatisticsByChat _totalStatistics;
        public StorageStatisticsByChat TotalStatistics
        {
            get
            {
                return _totalStatistics;
            }
            set
            {
                Set(ref _totalStatistics, value);
                RaisePropertyChanged(() => ShowStatisticsStatus);
            }
        }

        private bool _taskCompleted;
        public bool TaskCompleted
        {
            get
            {
                return _taskCompleted;
            }
            set
            {
                Set(ref _taskCompleted, value);
            }
        }

        private string _clearCacheErrorMessage;
        public string ClearCacheErrorMessage
        {
            get
            {
                return _clearCacheErrorMessage;
            }
            private set
            {
                Set(ref _clearCacheErrorMessage, value);
            }
        }

        public RelayCommand ClearCacheCommand { get; }
        private void ClearCacheExecute()
        {
            var statistics = _totalStatistics;
            if (statistics == null)
            {
                return;
            }

            Clear(statistics);
        }

        public async void Clear(StorageStatisticsByChat byChat)
        {
            if (byChat == null || byChat.ByFileType.IsEmpty())
            {
                return;
            }

            var dialog = new SettingsStorageOptimizationPage(ProtoService, byChat);

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            var types = dialog.SelectedItems;
            if (types == null || types.IsEmpty())
            {
                return;
            }

            var chatIds = new long[0];
            var excludedChatIds = new long[0];

            if (byChat.ChatId != 0)
            {
                chatIds = new[] { byChat.ChatId };
            }
            else if (byChat != _totalStatistics)
            {
                excludedChatIds = _statistics.ByChat.Select(x => x.ChatId).Where(x => x != 0).ToArray();
            }

            IsLoading = true;
            TaskCompleted = false;
            ClearCacheErrorMessage = null;

            var failed = false;
            string errorMessage = null;

            try
            {
                var response = await ProtoService.SendAsync(new OptimizeStorage(long.MaxValue, 0, int.MaxValue, 0, types, chatIds, excludedChatIds, false, 25));
                if (response is StorageStatistics statistics)
                {
                    Statistics = statistics;
                }
                else if (response is Error error)
                {
                    failed = true;
                    errorMessage = error.Message;
                }
                else
                {
                    failed = true;
                }
            }
            catch (Exception exception)
            {
                failed = true;
                errorMessage = exception.Message;
            }
            finally
            {
                IsLoading = false;
                TaskCompleted = true;
            }

            if (failed)
            {
                await ShowClearCacheErrorAsync(errorMessage);
            }
        }

        private async Task ShowClearCacheErrorAsync(string message)
        {
            ClearCacheErrorMessage = string.IsNullOrWhiteSpace(message) ? Strings.Resources.ErrorOccurred : message;

            try
            {
                await MessagePopup.ShowAsync(ClearCacheErrorMessage, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch
            {
                // Keep the failure available through ClearCacheErrorMessage if a dialog cannot be shown.
            }
        }

        private StorageStatistics ProcessTotal(StorageStatistics value)
        {
            if (value == null)
            {
                TotalStatistics = null;
                UsageCategories.Clear();
                return null;
            }

            var result = new StorageStatisticsByChat();
            result.ByFileType = new List<StorageStatisticsByFileType>();

            for (int i = 0; i < value.ByChat.Count; i++)
            {
                var chat = value.ByChat[i];

                result.Count += chat.Count;
                result.Size += chat.Size;

                for (int j = 0; j < chat.ByFileType.Count; j++)
                {
                    var type = chat.ByFileType[j];

                    if (type.FileType is FileTypeProfilePhoto || type.FileType is FileTypeWallpaper)
                    {
                        result.Count -= type.Count;
                        result.Size -= type.Size;

                        chat.Count -= type.Count;
                        chat.Size -= type.Size;

                        chat.ByFileType.Remove(type);
                        j--;

                        continue;
                    }

                    var already = result.ByFileType.FirstOrDefault(x => x.FileType.TypeEquals(type.FileType));
                    if (already == null)
                    {
                        already = new StorageStatisticsByFileType(type.FileType, 0, 0);
                        result.ByFileType.Add(already);
                    }

                    already.Count += type.Count;
                    already.Size += type.Size;
                }

                if (chat.ByFileType.IsEmpty())
                {
                    value.ByChat.Remove(chat);
                    i--;
                }
            }

            TotalStatistics = result;
            RebuildUsageCategories(result);

            return value;
        }

        private void RebuildUsageCategories(StorageStatisticsByChat total)
        {
            UsageCategories.Clear();
            if (total == null || total.ByFileType.IsEmpty())
            {
                return;
            }

            // Combine story media only for display. Cleanup still uses the original TDLib file types.
            var categories = total.ByFileType.Where(x => x.Size > 0)
                .GroupBy(x => x.FileType is FileTypePhotoStory ? typeof(FileTypeVideoStory) : x.FileType?.GetType())
                .Select(group => group.Count() == 1 ? group.First()
                    : new StorageStatisticsByFileType(group.First().FileType, group.Sum(x => x.Size), group.Sum(x => x.Count)))
                .OrderByDescending(x => x.Size);

            foreach (var category in categories)
            {
                UsageCategories.Add(new StorageUsageCategory(category, total.Size));
            }
        }

        public RelayCommand ChangeTtlCommand { get; }
        private async void ChangeTtlExecute()
        {
            var enabled = CacheService.Options.UseStorageOptimizer;
            var ttl = CacheService.Options.StorageMaxTimeFromLastAccess;

            var items = new[]
            {
                new SelectRadioItem(3, Locale.Declension("Days", 3), enabled && ttl == 3 * 60 * 60 * 24),
                new SelectRadioItem(7, Locale.Declension("Weeks", 1), enabled && ttl == 7 * 60 * 60 * 24),
                new SelectRadioItem(30, Locale.Declension("Months", 1), enabled && ttl == 30 * 60 * 60 * 24),
                new SelectRadioItem(0, Strings.Resources.KeepMediaForever, !enabled)
            };

            var dialog = new SelectRadioPopup(items);
            dialog.Title = Strings.Resources.KeepMedia;
            dialog.PrimaryButtonText = Strings.Resources.OK;
            dialog.SecondaryButtonText = Strings.Resources.Cancel;

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary && dialog.SelectedIndex is int index)
            {
                CacheService.Options.StorageMaxTimeFromLastAccess = index * 60 * 60 * 24;
                CacheService.Options.UseStorageOptimizer = index > 0;

                RaisePropertyChanged(() => FilesTtl);
            }
        }
    }

    public sealed class StorageUsageCategory
    {
        private static readonly FileTypeToStringConverter NameConverter = new FileTypeToStringConverter();

        public StorageUsageCategory(StorageStatisticsByFileType statistics, long totalSize, FileTypeToStringConverter converter = null)
        {
            if (statistics == null)
            {
                throw new ArgumentNullException(nameof(statistics));
            }

            var chartItem = new StorageChartItem(statistics);
            var labelConverter = converter ?? NameConverter;
            var convertedName = labelConverter.Convert(statistics.FileType, typeof(string), null, null) as string;
            Name = ShouldUseChartLabel(statistics.FileType) || string.IsNullOrWhiteSpace(convertedName)
                ? chartItem.Name
                : convertedName;
            SizeText = FileSizeConverter.Convert(statistics.Size, true);
            Percent = totalSize > 0
                ? Math.Max(0, Math.Min(100, statistics.Size * 100d / totalSize))
                : 0;
            BarBrush = new SolidColorBrush(chartItem.Stroke);
        }

        public string Name { get; }
        public string SizeText { get; }
        public double Percent { get; }
        public SolidColorBrush BarBrush { get; }

        private static bool ShouldUseChartLabel(FileType type)
        {
            return type is FileTypeNone
                || type is FileTypeSticker
                || type is FileTypeThumbnail
                || type is FileTypeProfilePhoto
                || type is FileTypeWallpaper
                || type is FileTypeSecret
                || type is FileTypeSecretThumbnail
                || type is FileTypeUnknown;
        }
    }
}
