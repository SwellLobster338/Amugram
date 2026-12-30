$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$contentPath = Join-Path $appRoot 'ViewModels/Gallery/GalleryContent.cs'
$viewPath = Join-Path $appRoot 'Controls/Gallery/GalleryView.xaml'
$codePath = Join-Path $appRoot 'Controls/Gallery/GalleryView.xaml.cs'
$documentCodePath = Join-Path $appRoot 'Controls/Messages/Content/DocumentContent.xaml.cs'
$windowContextPath = Join-Path $appRoot 'Common/WindowContext.cs'
foreach ($path in @($contentPath, $viewPath, $codePath, $documentCodePath, $windowContextPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing gallery share source: $path" }
}

$content = [IO.File]::ReadAllText((Resolve-Path $contentPath))
$view = [IO.File]::ReadAllText((Resolve-Path $viewPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$documentCode = [IO.File]::ReadAllText((Resolve-Path $documentCodePath))
$windowContext = [IO.File]::ReadAllText((Resolve-Path $windowContextPath))
$xml = New-Object System.Xml.XmlDocument
$xml.XmlResolver = $null
$xml.Load((Resolve-Path $viewPath))

if (-not $content.Contains('public virtual bool CanShare') -or
    -not $content.Contains('file.Local.IsDownloadingCompleted') -or
    -not $content.Contains('!string.IsNullOrWhiteSpace(file.Local.Path)')) {
    throw 'Gallery content sharing must be enabled only for an available local file.'
}
if (-not $view.Contains('ViewModel.SelectedItem.CanShare') -or -not $view.Contains('Click="Share_Click"') -or
    $view.Contains('ViewModel.SelectedItem.Share')) {
    throw 'The gallery share button must route through the host lifecycle handler and preserve the CanShare visibility gate.'
}
if (-not $code.Contains('manager.DataRequested += OnShareDataRequested;') -or
    -not $code.Contains('DataTransferManager.ShowShareUI();') -or
    -not $code.Contains('IEnumerable<IStorageItem> storageItems = new IStorageItem[] { file };') -or
    -not $code.Contains('args.Request.Data.SetStorageItems(storageItems);')) {
    throw 'The host must prepare the selected file and expose it through the system share UI.'
}
if (-not $documentCode.Contains('IEnumerable<IStorageItem> storageItems = new IStorageItem[] { item };') -or
    -not $documentCode.Contains('args.Data.SetStorageItems(storageItems);') -or
    $documentCode.Contains('args.Data.SetStorageItems(new[] { item })')) {
    throw 'Document drag-and-drop must use the explicit IStorageItem collection required by .NET Native interop.'
}
if (-not $windowContext.Contains('var receivedItems = await operation.GetStorageItemsAsync();') -or
    -not $windowContext.Contains('IEnumerable<IStorageItem> storageItems = receivedItems.ToArray();') -or
    -not $windowContext.Contains('package.SetStorageItems(storageItems);') -or
    $windowContext.Contains('package.SetStorageItems(await operation.GetStorageItemsAsync())')) {
    throw 'Inbound share-target handling must copy received items to an explicit IStorageItem collection before marshaling.'
}
if (-not $code.Contains('selectedItemChanged |= item == viewModel.SelectedItem;') -or
    -not $code.Contains('if (selectedItemChanged)') -or
    -not $code.Contains('Bindings.Update();')) {
    throw 'The CanShare button binding must refresh when the selected media finishes downloading.'
}
if (-not $code.Contains('DataTransferManager.GetForCurrentView().DataRequested -= OnShareDataRequested;') -or
    -not $code.Contains('sender.DataRequested -= OnShareDataRequested;')) {
    throw 'Share request handlers must be removed after use and when the gallery unloads.'
}
if (-not $code.Contains('var hasItem = item != null;') -or
    -not $code.Contains('if (!hasItem || !canShare || !supported)') -or
    -not $code.Contains('file?.Local == null') -or
    -not $code.Contains('catch') -or
    -not $code.Contains('ViewModel?.SelectedItem == item')) {
    throw 'The share path must safely ignore unsupported, unavailable, or stale media.'
}
if (-not $code.Contains('private long _shareGeneration;') -or
    -not $code.Contains('var generation = ++_shareGeneration;') -or
    -not $code.Contains('_shareGeneration++;') -or
    -not $code.Contains('StorageFile shareFile;') -or
    -not $code.Contains('shareFile = await StorageFile.GetFileFromPathAsync(file.Local.Path);') -or
    -not $code.Contains('var requestCurrent = generation == _shareGeneration;') -or
    -not $code.Contains('if (!acquired || !selectionCurrent || !requestCurrent)')) {
    throw 'Gallery sharing must reject stale asynchronous file acquisitions after a newer tap or gallery unload.'
}
$shareStart = $code.IndexOf('private async void Share_Click', [StringComparison]::Ordinal)
$shareEnd = $code.IndexOf('private void OnShareDataRequested', $shareStart, [StringComparison]::Ordinal)
$shareHandler = $code.Substring($shareStart, $shareEnd - $shareStart)
$generationCheck = $shareHandler.IndexOf('var requestCurrent = generation == _shareGeneration;', [StringComparison]::Ordinal)
$sharedFileAssignment = $shareHandler.IndexOf('_shareStorageFile = shareFile;', [StringComparison]::Ordinal)
if ($generationCheck -lt 0 -or $sharedFileAssignment -le $generationCheck) {
    throw 'A stale StorageFile must not overwrite the current share request.'
}
if ($code.Contains('DownloadFile(') -or $code.Contains('SendMessage(')) {
    throw 'Preparing the OS share UI must not initiate downloads or send Telegram messages.'
}

$traceLines = @($code -split "`r?`n" | Where-Object { $_ -match 'StartupDiagnostics\.Trace\("gallery\.share\.' })
$requiredStages = @(
    'gallery.share.click',
    'gallery.share.eligibility',
    'gallery.share.localFile',
    'gallery.share.showShareUI',
    'gallery.share.dataRequested'
)
foreach ($stage in $requiredStages) {
    if (-not ($traceLines | Where-Object { $_.Contains($stage) })) {
        throw "Missing privacy-safe gallery share diagnostic stage: $stage"
    }
}
if ($traceLines.Count -gt 12) { throw 'Gallery share diagnostics grew beyond the bounded stage set.' }
if (($traceLines -join "`n") -match 'file\.Local\.Path|file\.Name|Caption|ChatId|UserId|exception\.Message|InviteLink') {
    throw 'Gallery share diagnostics must not include filenames, paths, captions, identifiers, links, or exception messages.'
}
$shareStart = $code.IndexOf('private async void Share_Click', [StringComparison]::Ordinal)
$shareEnd = $code.IndexOf('private void OnShareDataRequested', $shareStart, [StringComparison]::Ordinal)
if ($shareStart -lt 0 -or $shareEnd -le $shareStart) { throw 'Share_Click diagnostic scope could not be located.' }
$shareHandler = $code.Substring($shareStart, $shareEnd - $shareStart)
if ($shareHandler -match 'DispatcherTimer|Task\.Run|foreach\s*\(|while\s*\(') {
    throw 'Gallery share diagnostics must remain tied to user actions without periodic/background logging.'
}

Write-Output 'PASS: Gallery sharing is lifecycle-scoped and its diagnostic stages expose no private media/account data or background loop.'
