$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsStoragePage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Settings/SettingsStoragePage.xaml.cs'
$dialogPath = Join-Path $appRoot 'Views/Settings/SettingsStorageOptimizationPage.xaml'
$dialogCodePath = Join-Path $appRoot 'Views/Settings/SettingsStorageOptimizationPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsStorageViewModel.cs'
$chartPath = Join-Path $appRoot 'Controls/StorageChart.cs'
$popupPath = Join-Path $appRoot 'Controls/ContentPopup.cs'
$script:checks = 0

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Text([string]$path) {
    return [IO.File]::ReadAllText((Resolve-Path $path))
}

$page = Read-Text $pagePath
$pageCode = Read-Text $pageCodePath
$dialog = Read-Text $dialogPath
$dialogCode = Read-Text $dialogCodePath
$vm = Read-Text $viewModelPath
$chart = Read-Text $chartPath
$popup = Read-Text $popupPath

Assert-That ($page.Contains('Command="{x:Bind ViewModel.ClearCacheCommand}"') -and $page.Contains('ItemClick="ListView_ItemClick"') -and $page.Contains('IsItemClickEnabled="True"')) 'Storage total and per-chat rows must still reach the existing clear workflow.'
Assert-That ($pageCode.Contains('ViewModel.Clear(e.ClickedItem as StorageStatisticsByChat)') -and $vm.Contains('ClearCacheCommand = new RelayCommand(ClearCacheExecute)') -and $vm.Contains('Clear(statistics);')) 'The total-cache button or per-chat action no longer invokes the storage lifecycle.'

$clearMatch = [regex]::Match($vm, '(?s)public\s+async\s+void\s+Clear\(StorageStatisticsByChat byChat\)(?<body>.*?)\n\s*private StorageStatistics ProcessTotal')
Assert-That ($clearMatch.Success) 'SettingsStorageViewModel.Clear is missing.'
$clear = $clearMatch.Groups['body'].Value
$dialogIndex = $clear.IndexOf('new SettingsStorageOptimizationPage(ProtoService, byChat)', [StringComparison]::Ordinal)
$awaitIndex = $clear.IndexOf('await dialog.ShowQueuedAsync()', [StringComparison]::Ordinal)
$confirmIndex = $clear.IndexOf('if (confirm != ContentDialogResult.Primary)', [StringComparison]::Ordinal)
$typesIndex = $clear.IndexOf('var types = dialog.SelectedItems', [StringComparison]::Ordinal)
$emptyIndex = $clear.IndexOf('if (types == null || types.IsEmpty())', [StringComparison]::Ordinal)
$sendIndex = $clear.IndexOf('ProtoService.SendAsync(new OptimizeStorage(', [StringComparison]::Ordinal)
Assert-That ($dialogIndex -ge 0 -and $awaitIndex -gt $dialogIndex -and $confirmIndex -gt $awaitIndex -and $typesIndex -gt $confirmIndex -and $emptyIndex -gt $typesIndex -and $sendIndex -gt $emptyIndex) 'The dialog, explicit Primary confirmation, non-empty selection guard and OptimizeStorage order changed.'
Assert-That ($clear -match 'if\s*\(byChat\s*==\s*null\s*\|\|\s*byChat\.ByFileType\.IsEmpty\(\)\)\s*\{\s*return;\s*\}') 'Empty statistics must not open the optimization dialog.'
Assert-That ($clear -match 'if\s*\(confirm\s*!=\s*ContentDialogResult\.Primary\)\s*\{\s*return;\s*\}') 'Close, Back, secondary, and light-dismiss results must not clear cache.'
Assert-That ($clear -match 'if\s*\(types\s*==\s*null\s*\|\|\s*types\.IsEmpty\(\)\)\s*\{\s*return;\s*}') 'An empty selected-category set must not clear cache.'

Assert-That ($dialog.Contains('PrimaryButtonClick="ContentDialog_PrimaryButtonClick"') -and $dialog.Contains('SecondaryButtonClick="ContentDialog_SecondaryButtonClick"') -and $dialogCode.Contains('PrimaryButtonText = Strings.Resources.CacheClear;') -and $dialogCode.Contains('SecondaryButtonText = Strings.Resources.Close;')) 'The confirmation popup must retain explicit Clear and Close choices.'
Assert-That ($dialogCode -match '(?s)ContentDialog_PrimaryButtonClick[\s\S]*?SelectedItems\s*=\s*items\.Where\(x\s*=>\s*x\.IsVisible\)\.SelectMany\(x\s*=>\s*x\.Types\)\.ToList\(\)') 'The Primary choice must return only the selected visible file types.'
Assert-That ($dialogCode -match '(?s)ContentDialog_SecondaryButtonClick[\s\S]*?SelectedItems\s*=\s*null') 'The Close/secondary choice must clear the pending selection.'
Assert-That ($popup.Contains('public class ContentPopup : ContentDialog') -and $popup.Contains('public bool IsLightDismissEnabled { get; set; } = true;')) 'Native dialog Back/light-dismiss behavior changed.'

foreach ($mapping in @(
    'case FileTypePhoto _:|photo = new StorageChartItem(fileType);',
    'case FileTypeVideo _:\s*case FileTypeAnimation _:|video = video?.Add(fileType) ?? new StorageChartItem(fileType);',
    'case FileTypeDocument _:|document = new StorageChartItem(fileType);',
    'case FileTypeAudio _:|audio = new StorageChartItem(fileType);',
    'case FileTypeVideoNote _:\s*case FileTypeVoiceNote _:|voice = voice?.Add(fileType) ?? new StorageChartItem(fileType);',
    'case FileTypeSticker _:|stickers = new StorageChartItem(fileType);',
    'case FileTypePhotoStory _:\s*case FileTypeVideoStory _:|stories = stories?.Add(fileType) ?? new StorageChartItem(fileType);',
    'case FileTypeProfilePhoto _:\s*case FileTypeWallpaper _:|break;',
    'default:|local = local?.Add(fileType) ?? new StorageChartItem(fileType);'
)) {
    $parts = $mapping -split '\|', 2
    Assert-That ($dialogCode -match ($parts[0] + '[\s\S]*?' + [regex]::Escape($parts[1]))) "StorageChartItem file category mapping changed: $($parts[0])"
}
Assert-That ($dialogCode.Contains('new[] { photo, video, document, audio, voice, stickers, stories, local }.Where(x => x != null).ToList()') -and $dialogCode.Contains('List.ItemsSource = items;') -and $dialogCode.Contains('Chart.Items = items;')) 'The same filtered category set must populate both the virtualized checklist and chart.'
Assert-That ($dialogCode.Contains('check.IsChecked = item.IsVisible;') -and $dialogCode.Contains('check.Tag = item;') -and $dialogCode.Contains('title.Text = item.Name;') -and $dialogCode.Contains('subtitle.Text = FileSizeConverter.Convert(item.Size, true);')) 'Recycled checklist rows must still be restored from their StorageChartItem.'
Assert-That ($dialogCode.Contains('if (item.IsVisible && Chart.Items.Except(new[] { item }).Any(x => x.IsVisible))') -and $dialogCode.Contains('VisualUtilities.ShakeView(check);') -and $dialogCode.Contains('Chart.Update(index, item.IsVisible);')) 'The final visible category safeguard or live chart update changed.'
Assert-That ($dialogCode.Contains('var size = Chart.Items.Where(x => x.IsVisible).Sum(x => x.Size);') -and $dialogCode.Contains('SizeLabel.Text = readable[0];') -and $dialogCode.Contains('UnitLabel.Text = readable[1];')) 'The live selected-size total must continue to follow category toggles.'

Assert-That ($clear.Contains('var chatIds = new long[0];') -and $clear.Contains('var excludedChatIds = new long[0];') -and $clear.Contains('chatIds = new[] { byChat.ChatId };') -and $clear.Contains('excludedChatIds = _statistics.ByChat.Select(x => x.ChatId).Where(x => x != 0).ToArray();')) 'The dialog must preserve total, per-chat and “other chats” OptimizeStorage scope.'
Assert-That ($clear.Contains('new OptimizeStorage(long.MaxValue, 0, int.MaxValue, 0, types, chatIds, excludedChatIds, false, 25)')) 'The OptimizeStorage request limits, selected categories and chat scope changed.'
$loadingIndex = $clear.IndexOf('IsLoading = true;', [StringComparison]::Ordinal)
$incompleteIndex = $clear.IndexOf('TaskCompleted = false;', [StringComparison]::Ordinal)
$awaitResponseIndex = $clear.IndexOf('var response = await ProtoService.SendAsync', [StringComparison]::Ordinal)
$successIndex = $clear.IndexOf('if (response is StorageStatistics statistics)', [StringComparison]::Ordinal)
Assert-That ($loadingIndex -ge 0 -and $incompleteIndex -gt $loadingIndex -and $awaitResponseIndex -gt $incompleteIndex -and $successIndex -gt $awaitResponseIndex) 'The existing loading, request and success-response order changed.'
Assert-That ($clear.Contains('Statistics = statistics;')) 'Successful cleanup must still refresh storage statistics.'

$tryIndex = $clear.IndexOf('try', [StringComparison]::Ordinal)
$catchIndex = $clear.IndexOf('catch (Exception exception)', [StringComparison]::Ordinal)
$finallyIndex = $clear.IndexOf('finally', [StringComparison]::Ordinal)
$loadingDoneIndex = $clear.IndexOf('IsLoading = false;', $finallyIndex, [StringComparison]::Ordinal)
$completedIndex = $clear.IndexOf('TaskCompleted = true;', $finallyIndex, [StringComparison]::Ordinal)
Assert-That ($tryIndex -ge 0 -and $catchIndex -gt $awaitResponseIndex -and $finallyIndex -gt $catchIndex -and $loadingDoneIndex -gt $finallyIndex -and $completedIndex -gt $loadingDoneIndex) 'Every awaited cleanup outcome, including thrown exceptions, must leave loading/completion state in finally.'
Assert-That ($clear.Contains('else if (response is Error error)') -and $clear.Contains('errorMessage = error.Message;') -and $clear.Contains('failed = true;')) 'TDLib Error and unexpected responses must surface their failure instead of appearing successful.'
Assert-That ($clear.Contains('catch (Exception exception)') -and $clear.Contains('errorMessage = exception.Message;')) 'Thrown SendAsync failures must be caught and exposed.'
$failurePopupIndex = $clear.IndexOf('await ShowClearCacheErrorAsync(errorMessage);', $completedIndex, [StringComparison]::Ordinal)
Assert-That ($failurePopupIndex -gt $completedIndex) 'The error is shown only after the finally block clears the busy state.'
Assert-That ($vm.Contains('public string ClearCacheErrorMessage') -and $vm.Contains('ClearCacheErrorMessage = null;') -and $vm.Contains('ClearCacheErrorMessage = string.IsNullOrWhiteSpace(message) ? Strings.Resources.ErrorOccurred : message;')) 'The last failure must be observable and have a localized fallback.'
Assert-That ($vm.Contains('await MessagePopup.ShowAsync(ClearCacheErrorMessage, Strings.Resources.AppName, Strings.Resources.OK);')) 'TDLib and transport failures must be shown in a user-visible dialog when available.'
Assert-That ($dialog.Contains('ContainerContentChanging="OnContainerContentChanging"') -and $dialog.Contains('ScrollViewer.VerticalScrollMode="Enabled"') -and $dialog.Contains('ScrollViewer.HorizontalScrollMode="Disabled"')) 'Virtualized scrolling or its recycling callback changed.'

'PASS: storage cleanup lifecycle gates, category mapping, cancel/Back, live selection, chat scope, request, visible error paths and finally-based async recovery ({0} assertions). Static source check; no dialog or OptimizeStorage request executed.' -f $script:checks
