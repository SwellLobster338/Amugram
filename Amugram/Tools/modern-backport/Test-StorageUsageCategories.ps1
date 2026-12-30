$ErrorActionPreference = 'Stop'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Source([string]$path) {
    return [IO.File]::ReadAllText((Resolve-Path -LiteralPath $path))
}

function Get-Block([string]$source, [string]$signature, [string]$label) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    Require ($start -ge 0) "Missing $label signature."
    $open = $source.IndexOf('{', $start)
    Require ($open -ge 0) "Missing $label body."
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed $label body."
}

$script:checks = 0
$cursor = (Get-Item -LiteralPath $PSScriptRoot).FullName
$appRoot = $null
for ($depth = 0; $depth -lt 8 -and $null -eq $appRoot; $depth++) {
    if (Test-Path -LiteralPath (Join-Path $cursor 'Amugram.csproj')) { $appRoot = $cursor }
    elseif (Test-Path -LiteralPath (Join-Path $cursor 'Amugram/Amugram.csproj')) { $appRoot = Join-Path $cursor 'Amugram' }
    else {
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
}
Require ($null -ne $appRoot) 'Could not find the Amugram app project from this test directory.'

$xamlPath = Join-Path $appRoot 'Views/Settings/SettingsStoragePage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Settings/SettingsStoragePage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsStorageViewModel.cs'
$chartPath = Join-Path $appRoot 'Controls/StorageChart.cs'
$nameConverterPath = Join-Path $appRoot 'Converters/FileTypeToStringConverter.cs'
$sizeConverterPath = Join-Path $appRoot 'Converters/FileSizeConverter.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$enResourcePath = Join-Path $appRoot 'Strings/en/Resources.resw'
$ruResourcePath = Join-Path $appRoot 'Strings/ru/Resources.resw'
$paths = @($xamlPath, $pageCodePath, $viewModelPath, $chartPath, $nameConverterPath, $sizeConverterPath, $projectPath, $enResourcePath, $ruResourcePath)
foreach ($path in $paths) { Require (Test-Path -LiteralPath $path) "Missing storage usage source: $path" }

$xamlText = Read-Source $xamlPath
$pageCode = Read-Source $pageCodePath
$vmText = Read-Source $viewModelPath
$chartText = Read-Source $chartPath
$nameConverterText = Read-Source $nameConverterPath
$sizeConverterText = Read-Source $sizeConverterPath
$projectText = Read-Source $projectPath
try { [xml]$xaml = $xamlText } catch { throw "SettingsStoragePage XAML is invalid: $_" }
try { [xml]$enResources = Read-Source $enResourcePath } catch { throw "English resources are invalid: $_" }
try { [xml]$ruResources = Read-Source $ruResourcePath } catch { throw "Russian resources are invalid: $_" }

$xNs = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$heading = $xaml.SelectSingleNode("//*[@x:Name='CacheTotalText']", $xNs)
Require ($heading.GetAttribute('Text') -eq '{x:Bind FormatCacheTotal(ViewModel.TotalStatistics), Mode=OneWay}' -and
    -not $heading.HasAttribute('AutomationProperties.Name')) 'The cache heading or its accessible name displays the unformatted template.'
$items = $xaml.SelectSingleNode("//*[@x:Name='CategoryList']", $xNs)
Require ($null -ne $items -and $items.GetAttribute('ItemsSource') -eq '{x:Bind ViewModel.UsageCategories, Mode=OneWay}') 'The visible category control is not bound to the ViewModel collection.'
Require ($xamlText.Contains('xmlns:settings="using:Amugram.ViewModels.Settings"')) 'The typed DataTemplate namespace must resolve to the view-model assembly namespace.'
$template = $items.SelectSingleNode("./*[local-name()='ItemsControl.ItemTemplate']/*[local-name()='DataTemplate']")
Require ($null -ne $template -and $template.GetAttribute('DataType', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'settings:StorageUsageCategory') 'The category DataTemplate references a missing or wrong typed item.'
foreach ($name in @('Name', 'SizeText', 'Percent', 'BarBrush')) {
    Require ($vmText.Contains("public $($(if ($name -eq 'Percent') { 'double' } elseif ($name -eq 'BarBrush') { 'SolidColorBrush' } else { 'string' })) $name")) "StorageUsageCategory does not expose '$name' with the expected binding type."
}
foreach ($binding in @('{x:Bind Name}', '{x:Bind SizeText}', '{x:Bind Percent, Mode=OneWay}', '{x:Bind BarBrush}')) {
    Require ($template.OuterXml.Contains($binding)) "Category row is missing binding $binding."
}
Require ($xamlText.Contains('ItemsSource="{x:Bind ViewModel.UsageCategories, Mode=OneWay}"')) 'The UI still depends on code-behind populating CategoryList manually.'

$categoryClass = Get-Block $vmText 'public sealed class StorageUsageCategory' 'StorageUsageCategory'
Require ($categoryClass.Contains('new StorageChartItem(statistics)') -and $categoryClass.Contains('chartItem.Stroke')) 'Category colors/name fallback no longer reuse the existing StorageChart mapping.'
Require ($categoryClass.Contains('labelConverter.Convert(statistics.FileType') -and $nameConverterText.Contains('class FileTypeToStringConverter')) 'Localized file-type labels no longer reuse FileTypeToStringConverter.'
Require ($categoryClass.Contains('FileSizeConverter.Convert(statistics.Size, true)') -and $sizeConverterText.Contains('static string Convert(long bytesCount')) 'Category sizes no longer use the shared file-size formatter.'
Require ($categoryClass.Contains('statistics.Size * 100d / totalSize') -and $categoryClass.Contains('Math.Min(100') -and $categoryClass.Contains(': 0;')) 'Category percentages must divide by the processed total, clamp to 0–100, and handle a zero total.'
$processTotal = Get-Block $vmText 'private StorageStatistics ProcessTotal(StorageStatistics value)' 'ProcessTotal'
Require ($processTotal.Contains('TotalStatistics = result;') -and $processTotal.Contains('RebuildUsageCategories(result);')) 'Receiving StorageStatistics no longer rebuilds the category collection from the processed total.'
$rebuild = Get-Block $vmText 'private void RebuildUsageCategories(StorageStatisticsByChat total)' 'category rebuild'
$formatTotal = Get-Block $pageCode 'private string FormatCacheTotal(StorageStatisticsByChat cache)' 'cache total formatter'
$chartItem = Get-Block $chartText 'public class StorageChartItem' 'chart file type mapping'
$nameConverter = Get-Block $nameConverterText 'public class FileTypeToStringConverter' 'file type converter'
$formatBytes = Get-Block $sizeConverterText 'public static string Convert(long bytesCount, bool allowGb' 'file size formatter'

$pageLoading = $xaml.SelectSingleNode("//*[@x:Name='StatisticsLoading']", $xNs)
$pageEmpty = $xaml.SelectSingleNode("//*[@x:Name='StatisticsEmpty']", $xNs)
Require ($pageLoading.GetAttribute('IsActive') -eq '{x:Bind ViewModel.IsLoading, Mode=OneWay}') 'The cache-statistics spinner is not bound to the request lifecycle.'
Require ($pageEmpty.GetAttribute('Text') -eq '{x:Bind ViewModel.StatisticsStatusText, Mode=OneWay}' -and $pageEmpty.GetAttribute('Visibility').Contains('ViewModel.ShowStatisticsStatus')) 'The empty/error status is not bound to the ViewModel lifecycle.'
$loadingOverride = Get-Block $vmText 'public override bool IsLoading' 'loading state notification'
Require ($loadingOverride.Contains('base.IsLoading = value;') -and $loadingOverride.Contains('RaisePropertyChanged(() => ShowStatisticsStatus);')) 'Loading completion does not refresh empty/error visibility.'
$statusProperty = Get-Block $vmText 'public string StatisticsErrorMessage' 'statistics error property'
Require ($statusProperty.Contains('StatisticsStatusText') -and $statusProperty.Contains('ShowStatisticsStatus')) 'Statistics error updates do not refresh the visible status text/state.'
Require ($vmText.Contains('public string StatisticsStatusText') -and $vmText.Contains('Strings.Resources.CacheEmpty') -and $vmText.Contains('Strings.Resources.ErrorOccurred')) 'A localized empty state and safe error fallback are missing.'

$loadMethod = Get-Block $vmText 'public override async Task OnNavigatedToAsync(' 'storage statistics load'
Require ($loadMethod.Contains('new GetStorageStatisticsFast()') -and $loadMethod.Contains('new GetStorageStatistics(25)') -and $loadMethod.Contains('Task.WhenAll(fastTask, statisticsTask)')) 'Storage view no longer requests both read-only statistics responses concurrently.'
Require ($loadMethod.Contains('Statistics = statistics;') -and $loadMethod.Contains('StatisticsFast = fastStatistics;')) 'Successful statistics results are not applied to their bound properties.'
Require ($loadMethod.Contains('StatisticsErrorMessage = ResolveStatisticsFailure(statisticsResult);') -and $loadMethod.Contains('finally') -and $loadMethod.Contains('IsLoading = false;')) 'TDLib Error and exception paths must show feedback and always reset the loading indicator.'
Require (-not $loadMethod.Contains('OptimizeStorage') -and -not $loadMethod.Contains('Clear(')) 'The read-only load test scope must not perform cache cleanup.'
$safeRequest = Get-Block $vmText 'private async Task<StorageRequestResult> SendStorageRequestAsync' 'safe request wrapper'
Require ($safeRequest.Contains('await ProtoService.SendAsync(function)') -and $safeRequest.Contains('catch') -and $safeRequest.Contains('Strings.Resources.ErrorOccurred')) 'Thrown storage query failures do not return a safe error result.'
$errorDialog = Get-Block $vmText 'private async Task ShowStatisticsErrorAsync' 'statistics error feedback'
Require ($errorDialog.Contains('MessagePopup.ShowAsync') -and $errorDialog.Contains('Strings.Resources.ErrorOccurred')) 'Ordinary TDLib errors lack visible feedback with a safe localized fallback.'
Require ($projectText.Contains('Views\Settings\SettingsStoragePage.xaml') -and $projectText.Contains('ViewModels\Settings\SettingsStorageViewModel.cs') -and $projectText.Contains('Converters\FileTypeToStringConverter.cs')) 'Storage page, ViewModel or shared converter is missing from the project.'

foreach ($key in @('CacheEmpty', 'ErrorOccurred', 'TelegramCacheSize')) {
    foreach ($resources in @($enResources, $ruResources)) {
        $resource = $resources.SelectSingleNode("//*[local-name()='data' and @name='$key']/*[local-name()='value']")
        Require ($null -ne $resource -and -not [string]::IsNullOrWhiteSpace($resource.InnerText)) "Resource '$key' is missing in an application language."
    }
}
foreach ($culture in @('en', 'ru')) {
    [xml]$strings = Read-Source (Join-Path $appRoot "Strings/$culture/Additional.resw")
    foreach ($key in @('StorageCacheTitle', 'StorageStoryCache')) {
        $resource = $strings.SelectSingleNode("/root/data[@name='$key']/value")
        Require ($null -ne $resource -and -not [string]::IsNullOrWhiteSpace($resource.InnerText)) "$culture Additional resource '$key' is missing."
    }
}

$categoryHarness = @'
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels.Settings;
using Windows.UI;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;

namespace Telegram.Td.Api
{
    public class FileType { }
    public sealed class FileTypePhoto : FileType { }
    public sealed class FileTypeNone : FileType { }
    public sealed class FileTypeSticker : FileType { }
    public sealed class FileTypeThumbnail : FileType { }
    public sealed class FileTypeProfilePhoto : FileType { }
    public sealed class FileTypeWallpaper : FileType { }
    public sealed class FileTypeSecret : FileType { }
    public sealed class FileTypeSecretThumbnail : FileType { }
    public sealed class FileTypeUnknown : FileType { }
    public sealed class FutureFileType : FileType { public override string ToString() { return "fileTypeFuture { }"; } }
    public sealed class FileTypePhotoStory : FileType { }
    public sealed class FileTypeVideoStory : FileType { }
    public sealed class FileTypeAudio : FileType { }
    public sealed class FileTypeVideo : FileType { }
    public sealed class FileTypeVideoNote : FileType { }
    public sealed class FileTypeVoiceNote : FileType { }
    public sealed class FileTypeDocument : FileType { }
    public sealed class FileTypeAnimation : FileType { }
    public sealed class FileTypeNotes : FileType { }
    public sealed class FileTypeOther : FileType { }
    public sealed class FileTypeTotal : FileType { }

    public sealed class StorageStatisticsByFileType
    {
        public StorageStatisticsByFileType(FileType fileType, long size, int count = 1)
        {
            FileType = fileType;
            Size = size;
            Count = count;
        }

        public FileType FileType { get; }
        public long Size { get; }
        public int Count { get; }
    }

    public sealed class StorageStatisticsByChat
    {
        public readonly List<StorageStatisticsByFileType> ByFileType = new List<StorageStatisticsByFileType>();
        public long Size { get; set; }
    }
}

namespace Windows.UI
{
    public struct Color
    {
        public static Color FromArgb(byte a, byte r, byte g, byte b) { return new Color { Value = (a << 24) | (r << 16) | (g << 8) | b }; }
        public int Value { get; private set; }
    }
}

namespace Windows.UI.Xaml.Media
{
    public sealed class SolidColorBrush
    {
        public SolidColorBrush(Color color) { Color = color; }
        public Color Color { get; }
    }
}

namespace Windows.UI.Xaml.Data { public interface IValueConverter {} }

namespace Amugram.Converters
{
    __LABEL_CONVERTER__
    public static class FileSizeConverter { __BYTE_FORMATTER__ }
}

namespace Amugram.Controls { __CHART_ITEM__ }

namespace Amugram.Services
{
    public class LocaleService
    {
        public static LocaleService Current { get; } = new LocaleService();
        public string GetString(string key) { return key == "Additional.StorageStoryCache" ? "Stories" : "Telegram cache"; }
    }
}

namespace Strings
{
    public static class Resources
    {
        public static string TelegramCacheSize { get; set; }
        public const string LocalPhotoCache = "Photos", LocalVideoCache = "Videos", LocalDocumentCache = "Documents";
        public const string LocalMusicCache = "Music", LocalAudioCache = "Voice", AccDescrStickers = "Localized stickers";
        public const string LocalCache = "Other files", LocalGifCache = "GIFs", MessagesDataUsage = "Messages";
        public const string TotalDataUsage = "Total", FilesDataUsage = "Files", VideoMessagesAutodownload = "Video notes", AudioAutodownload = "Voice notes";
    }
}

namespace Amugram.ViewModels.Settings
{
    __CATEGORY_CLASS__
}

namespace Amugram.StorageUsageCategoryHarness
{
    public static class TestEntry
    {
        private static int _checks;
        private static bool IsEmpty<T>(this ICollection<T> values) { return values == null || values.Count == 0; }

        private sealed class StorageProbe
        {
            public ObservableCollection<StorageUsageCategory> UsageCategories { get; } = new ObservableCollection<StorageUsageCategory>();
            __REBUILD__
            __FORMAT_TOTAL__
            public void Rebuild(StorageStatisticsByChat total) { RebuildUsageCategories(total); }
            public string Format(StorageStatisticsByChat total) { return FormatCacheTotal(total); }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            _checks++;
        }

        public static string Run(string englishTemplate, string russianTemplate)
        {
            _checks = 0;

            var photo = new StorageUsageCategory(new StorageStatisticsByFileType(new FileTypePhoto(), 250), 1000);
            Check(photo.Name == "Photos", "Production constructor did not use the localized file-type converter label.");
            Check(photo.SizeText == "250 B", "Production constructor did not format the category size.");
            Check(Math.Abs(photo.Percent - 25d) < 0.0001, "Production constructor did not calculate size / total * 100.");
            Check(photo.BarBrush.Color.Value == new StorageChartItem(new StorageStatisticsByFileType(new FileTypePhoto(), 250)).Stroke.Value, "Production constructor did not reuse the chart color.");

            var emptyTotal = new StorageUsageCategory(new StorageStatisticsByFileType(new FileTypePhoto(), 75), 0);
            Check(emptyTotal.Percent == 0d, "Zero total must produce a safe zero percentage.");

            var oversized = new StorageUsageCategory(new StorageStatisticsByFileType(new FileTypePhoto(), 150), 100);
            Check(oversized.Percent == 100d, "Production constructor did not clamp an over-total category to 100 percent.");

            var sticker = new StorageUsageCategory(new StorageStatisticsByFileType(new FileTypeSticker(), 40), 100);
            Check(sticker.Name == "Localized stickers", "Sticker label should use StorageChartItem's localized fallback, not the converter's hard-coded text.");
            Check(sticker.BarBrush.Color.Value != photo.BarBrush.Color.Value, "Sticker and photo colors are indistinguishable.");

            var fallback = new StorageUsageCategory(new StorageStatisticsByFileType(new FileTypeNone(), 10), 100);
            Check(fallback.Name == "Other files", "Default category name should use StorageChartItem's localized fallback.");
            var futureFile = new FutureFileType();
            var future = new StorageUsageCategory(new StorageStatisticsByFileType(futureFile, 50), 100);
            Check(future.Name == fallback.Name && future.BarBrush.Color.Value == fallback.BarBrush.Color.Value, "Unknown type leaked a raw TDLib object instead of using the localized fallback.");

            var probe = new StorageProbe();
            var stats = new StorageStatisticsByChat { Size = 1000 };
            var photoStory = new FileTypePhotoStory();
            var videoStory = new FileTypeVideoStory();
            var photoStoryStat = new StorageStatisticsByFileType(photoStory, 300);
            var videoStoryStat = new StorageStatisticsByFileType(videoStory, 500);
            stats.ByFileType.Add(photoStoryStat);
            stats.ByFileType.Add(videoStoryStat);
            stats.ByFileType.Add(new StorageStatisticsByFileType(futureFile, 200));
            stats.ByFileType.Add(new StorageStatisticsByFileType(new FileTypePhoto(), 0));
            probe.Rebuild(stats);
            Check(probe.UsageCategories.Count == 2 && probe.UsageCategories[0].Name == "Stories", "Story photo/video must occupy one sorted row, and zero-byte categories stay hidden.");
            Check(probe.UsageCategories[0].SizeText == "800 B" && probe.UsageCategories[0].Percent == 80, "Story cache bytes were not combined correctly.");
            var storySelection = new StorageChartItem(photoStoryStat).Add(videoStoryStat);
            Check(storySelection.Types.Count == 2 && ReferenceEquals(storySelection.Types[0], photoStory) && ReferenceEquals(storySelection.Types[1], videoStory), "Cleanup must retain both original TDLib types.");
            Check(storySelection.Name == "Stories" && storySelection.Stroke.Value == probe.UsageCategories[0].BarBrush.Color.Value && storySelection.Stroke.Value != fallback.BarBrush.Color.Value, "Story row color must match its cleanup category and differ from the generic category.");
            Check(stats.ByFileType.Count == 4 && photoStoryStat.Size == 300 && videoStoryStat.Size == 500, "Read-only category projection changed cleanup statistics.");
            probe.Rebuild(null);
            Check(probe.UsageCategories.Count == 0, "An empty refresh retained stale categories.");

            Strings.Resources.TelegramCacheSize = englishTemplate;
            Check(probe.Format(null) == "Telegram cache", "No bytes should be shown while storage statistics are unavailable.");
            Check(probe.Format(stats) == string.Format(englishTemplate, "1000 B"), "English heading did not substitute actual size.");
            Strings.Resources.TelegramCacheSize = russianTemplate;
            stats.Size = 1073741824;
            Check(probe.Format(stats) == string.Format(russianTemplate, "1.0 GB"), "Russian heading did not substitute size with a GB unit.");

            return string.Format("PASS: production cache heading, category labels, chart items and size formatter ({0} assertions, C# 7.3).", _checks);
        }
    }
}
'@
$categoryHarness = $categoryHarness.Replace('__LABEL_CONVERTER__', $nameConverter).Replace('__BYTE_FORMATTER__', $formatBytes).
    Replace('__CHART_ITEM__', $chartItem).Replace('__CATEGORY_CLASS__', $categoryClass).
    Replace('__REBUILD__', $rebuild).Replace('__FORMAT_TOTAL__', $formatTotal)
Add-Type -TypeDefinition $categoryHarness -CompilerOptions '/langversion:7.3' -ErrorAction Stop
$enTemplate = $enResources.SelectSingleNode("/root/data[@name='TelegramCacheSize']/value").InnerText
$ruTemplate = $ruResources.SelectSingleNode("/root/data[@name='TelegramCacheSize']/value").InnerText
$productionCategoryResult = [Amugram.StorageUsageCategoryHarness.TestEntry]::Run($enTemplate, $ruTemplate)

'PASS: typed storage category bindings, localized labels, shared colors/sizes, total-relative shares, refresh, loading/empty/error UI and read-only request failure guards ({0} assertions). {1} Static/mock source validation only; no TDLib request, OptimizeStorage operation, build, install or repository artifact generated.' -f $script:checks, $productionCategoryResult
