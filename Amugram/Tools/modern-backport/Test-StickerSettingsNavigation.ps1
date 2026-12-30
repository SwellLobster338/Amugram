$ErrorActionPreference = 'Stop'

$repo = Resolve-Path (Join-Path $PSScriptRoot '../..')

function Read-Source([string]$RelativePath) {
    $path = Join-Path $repo $RelativePath
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Required source file is missing: $RelativePath"
    }

    return [IO.File]::ReadAllText((Resolve-Path -LiteralPath $path))
}

function Assert-True([string]$Name, [bool]$Condition) {
    if (-not $Condition) {
        throw "FAIL: $Name"
    }

    Write-Output "PASS: $Name"
}

function Get-MethodBlock([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) {
        throw "Could not find method signature: $Signature"
    }

    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) {
        throw "Could not find method body: $Signature"
    }

    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') {
            $depth++
        }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) {
                return $Source.Substring($start, $i - $start + 1)
            }
        }
    }

    throw "Unclosed method body: $Signature"
}

function Read-Xaml([string]$RelativePath) {
    $source = Read-Source $RelativePath
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.LoadXml($source)
    return $document
}

function Get-TemplateUiChildOrder([System.Xml.XmlNode]$Document, [string]$Key) {
    $templates = $Document.SelectNodes("//*[local-name()='DataTemplate']")
    foreach ($template in $templates) {
        $templateKey = $null
        foreach ($attribute in $template.Attributes) {
            if ($attribute.LocalName -eq 'Key') {
                $templateKey = $attribute.Value
                break
            }
        }

        if ($templateKey -ne $Key) {
            continue
        }

        $grid = $template.SelectSingleNode("./*[local-name()='Grid']")
        if ($null -eq $grid) {
            throw "Template '$Key' must have a Grid root."
        }

        $childOrder = @(
            $grid.ChildNodes |
                Where-Object {
                    $_ -is [System.Xml.XmlElement] -and
                    $_.LocalName -notin @('Grid.ColumnDefinitions', 'Grid.RowDefinitions')
                } |
                ForEach-Object { $_.LocalName }
        )
        return ,$childOrder
    }

    throw "DataTemplate with x:Key '$Key' was not found."
}

function Get-LocalItemTemplateUiChildOrder([System.Xml.XmlNode]$Document) {
    $template = $Document.SelectSingleNode("//*[local-name()='ListView.ItemTemplate']/*[local-name()='DataTemplate']")
    if ($null -eq $template) {
        throw 'Local ListView.ItemTemplate was not found.'
    }

    $grid = $template.SelectSingleNode("./*[local-name()='Grid']")
    if ($null -eq $grid) {
        throw 'Local item template must have a Grid root.'
    }

    $childOrder = @(
        $grid.ChildNodes |
            Where-Object {
                $_ -is [System.Xml.XmlElement] -and
                $_.LocalName -notin @('Grid.ColumnDefinitions', 'Grid.RowDefinitions')
            } |
            ForEach-Object { $_.LocalName }
    )
    return ,$childOrder
}

function Assert-RecyclerContract([string]$Label, [string]$XamlPath, [string]$CodeBehindPath, [string[]]$ChildOrder) {
    $xaml = Read-Xaml $XamlPath
    $code = Read-Source $CodeBehindPath
    $markup = $xaml.OuterXml
    $containerMethod = Get-MethodBlock $code 'private void OnContainerContentChanging('

    Assert-True "$Label uses a ListView-backed TableListView and binds Items" (
        $markup -match '<controls:TableListView' -and
        $markup -match 'ItemsSource="\{x:Bind ViewModel.Items\}"' -and
        $markup -match 'ContainerContentChanging="OnContainerContentChanging"'
    )
    Assert-True "$Label keeps Image/title/subtitle template indices" (
        $ChildOrder.Count -eq 3 -and
        $ChildOrder[0] -eq 'Image' -and
        $ChildOrder[1] -eq 'TextBlock' -and
        $ChildOrder[2] -eq 'TextBlock' -and
        $containerMethod -match 'content\.Children\[0\]' -and
        $containerMethod -match 'content\.Children\[1\]' -and
        $containerMethod -match 'content\.Children\[2\]'
    )
    Assert-True "$Label phases, recycle guard, and update callback remain wired" (
        $containerMethod -match 'args\.InRecycleQueue' -and
        $containerMethod -match 'args\.Phase\s*==\s*0' -and
        $containerMethod -match 'args\.Phase\s*==\s*1' -and
        $containerMethod -match 'args\.Phase\s*==\s*2' -and
        $containerMethod -match 'args\.RegisterUpdateCallback\(OnContainerContentChanging\)' -and
        $containerMethod -match 'args\.Handled\s*=\s*true'
    )
}

$stickersVm = Read-Source 'Amugram/ViewModels/Settings/SettingsStickersViewModel.cs'
$masksVm = Read-Source 'Amugram/ViewModels/Settings/SettingsMasksViewModel.cs'
$baseVm = Read-Source 'Amugram/ViewModels/Settings/SettingsStickersViewModelBase.cs'
$archiveBaseVm = Read-Source 'Amugram/ViewModels/Settings/SettingsStickersArchivedViewModelBase.cs'
$stickersArchiveVm = Read-Source 'Amugram/ViewModels/Settings/SettingsStickersArchivedViewModel.cs'
$masksArchiveVm = Read-Source 'Amugram/ViewModels/Settings/SettingsMasksArchivedViewModel.cs'
$stickerPageXamlPath = 'Amugram/Views/Settings/SettingsStickersPage.xaml'
$stickerPageCodePath = 'Amugram/Views/Settings/SettingsStickersPage.xaml.cs'
$masksPageXamlPath = 'Amugram/Views/Settings/SettingsMasksPage.xaml'
$masksPageCodePath = 'Amugram/Views/Settings/SettingsMasksPage.xaml.cs'
$stickerArchiveXamlPath = 'Amugram/Views/Settings/SettingsStickersArchivedPage.xaml'
$stickerArchiveCodePath = 'Amugram/Views/Settings/SettingsStickersArchivedPage.xaml.cs'
$masksArchiveXamlPath = 'Amugram/Views/Settings/SettingsMasksArchivedPage.xaml'
$masksArchiveCodePath = 'Amugram/Views/Settings/SettingsMasksArchivedPage.xaml.cs'

# Only inspect source text and XML; never invoke TDLib or a sticker-set command.
Assert-True 'Real sticker and mask view models select their intended set types' (
    $stickersVm -match 'class\s+SettingsStickersViewModel\s*:\s*SettingsStickersViewModelBase' -and
    $stickersVm -match 'aggregator,\s*false\)' -and
    $masksVm -match 'class\s+SettingsMasksViewModel\s*:\s*SettingsStickersViewModelBase' -and
    $masksVm -match 'aggregator,\s*true\)'
)
Assert-True 'Sticker settings exposes its actual settings and suggestion command bindings' (
    $stickersVm -match 'SuggestCommand\s*=\s*new RelayCommand\(SuggestExecute\)' -and
    $stickersVm -match 'public bool PlayStickers' -and
    $stickersVm -match 'public bool IsLoopingEnabled' -and
    (Read-Xaml $stickerPageXamlPath).OuterXml -match 'Command="\{x:Bind ViewModel\.SuggestCommand\}"' -and
    (Read-Xaml $stickerPageXamlPath).OuterXml -match 'IsOn="\{x:Bind ViewModel\.PlayStickers, Mode=TwoWay\}"' -and
    (Read-Xaml $stickerPageXamlPath).OuterXml -match 'IsOn="\{x:Bind ViewModel\.IsLoopingEnabled, Mode=TwoWay\}"'
)

$stickerPageXaml = Read-Xaml $stickerPageXamlPath
$stickerPageCode = Read-Source $stickerPageCodePath
$masksPageXaml = Read-Xaml $masksPageXamlPath
$masksPageCode = Read-Source $masksPageCodePath
$stickerPageMarkup = $stickerPageXaml.OuterXml
$masksPageMarkup = $masksPageXaml.OuterXml

Assert-True 'Sticker page archive and masks controls bind to real click handlers' (
    $stickerPageMarkup -match 'Click="ArchivedStickers_Click"' -and
    $stickerPageMarkup -match 'Click="Masks_Click"' -and
    $stickerPageMarkup -match 'Badge="\{x:Bind ViewModel\.ArchivedStickersCount'
)
$stickerArchiveRoute = Get-MethodBlock $stickerPageCode 'private void ArchivedStickers_Click('
$masksRoute = Get-MethodBlock $stickerPageCode 'private void Masks_Click('
$masksArchiveRoute = Get-MethodBlock $masksPageCode 'private void ArchivedStickers_Click('
Assert-True 'Sticker archive and mask navigation handlers reach their matching pages' (
    $stickerArchiveRoute -match 'Frame\.Navigate\(typeof\(SettingsStickersArchivedPage\)\)' -and
    $masksRoute -match 'Frame\.Navigate\(typeof\(SettingsMasksPage\)\)' -and
    $masksArchiveRoute -match 'Frame\.Navigate\(typeof\(SettingsMasksArchivedPage\)\)'
)

$stickerClick = Get-MethodBlock $stickerPageCode 'private void ListView_ItemClick('
$masksClick = Get-MethodBlock $masksPageCode 'private void ListView_ItemClick('
Assert-True 'Installed sticker and mask rows invoke the shared open command' (
    $stickerPageMarkup -match 'ItemClick="ListView_ItemClick"' -and
    $masksPageMarkup -match 'ItemClick="ListView_ItemClick"' -and
    $stickerClick -match 'ViewModel\.StickerSetOpenCommand\.Execute\(e\.ClickedItem\)' -and
    $masksClick -match 'ViewModel\.StickerSetOpenCommand\.Execute\(e\.ClickedItem\)'
)

$stickerContext = Get-MethodBlock $stickerPageCode 'private void StickerSet_ContextRequested('
$masksContext = Get-MethodBlock $masksPageCode 'private void StickerSet_ContextRequested('
$openCommand = Get-MethodBlock $baseVm 'private async void StickerSetOpenExecute('
$hideCommand = Get-MethodBlock $baseVm 'private async void StickerSetHideExecute('
$removeCommand = Get-MethodBlock $baseVm 'private void StickerSetRemoveExecute('
$reorderCommand = Get-MethodBlock $baseVm 'private void ReorderExecute('
Assert-True 'Existing context menu, open, hide, remove, and reorder actions remain connected' (
    $stickerContext -match 'ViewModel\.StickerSetHideCommand' -and
    $stickerContext -match 'ViewModel\.StickerSetRemoveCommand' -and
    $masksContext -match 'ViewModel\.StickerSetHideCommand' -and
    $masksContext -match 'ViewModel\.StickerSetRemoveCommand' -and
    $baseVm -match 'StickerSetOpenCommand\s*=\s*new RelayCommand<StickerSetInfo>\(StickerSetOpenExecute\)' -and
    $baseVm -match 'StickerSetHideCommand\s*=\s*new RelayCommand<StickerSetInfo>\(StickerSetHideExecute\)' -and
    $baseVm -match 'StickerSetRemoveCommand\s*=\s*new RelayCommand<StickerSetInfo>\(StickerSetRemoveExecute\)' -and
    $openCommand -match 'StickerSetPopup\.GetForCurrentView\(\)\.ShowAsync\(stickerSet\.Id\)' -and
    $openCommand -match 'ClearRecentStickers\(_masks\)' -and
    $hideCommand -match 'ChangeStickerSet\(stickerSet\.Id,\s*false,\s*true\)' -and
    $removeCommand -match 'ChangeStickerSet\(stickerSet\.Id,\s*false,\s*false\)' -and
    $reorderCommand -match 'Items\.Where\(x\s*=>\s*x\.Id\s*!=\s*0\)'
)

Assert-True 'Sticker and mask lists keep reorder/drag and manual container preparation' (
    $stickerPageMarkup -match 'CanReorderItems="True"' -and
    $stickerPageMarkup -match 'CanDragItems="True"' -and
    $stickerPageMarkup -match 'AllowDrop="True"' -and
    $masksPageMarkup -match 'CanReorderItems="True"' -and
    $masksPageMarkup -match 'AllowDrop="True"' -and
    $stickerPageMarkup -match 'ChoosingItemContainer="OnChoosingItemContainer"' -and
    $masksPageMarkup -match 'ChoosingItemContainer="OnChoosingItemContainer"' -and
    (Get-MethodBlock $stickerPageCode 'private void OnChoosingItemContainer(') -match 'args\.IsContainerPrepared\s*=\s*true' -and
    (Get-MethodBlock $masksPageCode 'private void OnChoosingItemContainer(') -match 'args\.IsContainerPrepared\s*=\s*true'
)

$stickerArchiveVm = Get-MethodBlock $archiveBaseVm 'public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync('
Assert-True 'Archived view models preserve mask/sticker filters and incremental paging' (
    $stickersArchiveVm -match 'aggregator,\s*false\)' -and
    $masksArchiveVm -match 'aggregator,\s*true\)' -and
    $archiveBaseVm -match 'ISupportIncrementalLoading' -and
    $archiveBaseVm -match 'GetArchivedStickerSets' -and
    $stickerArchiveVm -match 'last\.Id' -and
    $stickerArchiveVm -match ',\s*offset,\s*20\)' -and
    $stickerArchiveVm -match 'foreach\s*\(var set in stickerSets\.Sets\)' -and
    $stickerArchiveVm -match 'Add\(set\)'
)

$stickerArchiveXaml = Read-Xaml $stickerArchiveXamlPath
$masksArchiveXaml = Read-Xaml $masksArchiveXamlPath
$stickerArchiveCode = Read-Source $stickerArchiveCodePath
$masksArchiveCode = Read-Source $masksArchiveCodePath
$stickerArchiveClick = Get-MethodBlock $stickerArchiveCode 'private async void ListView_ItemClick('
$masksArchiveClick = Get-MethodBlock $masksArchiveCode 'private async void ListView_ItemClick('
Assert-True 'Archived rows only open the existing detail popup; page handlers do not mutate sets' (
    $stickerArchiveXaml.OuterXml -match 'ItemClick="ListView_ItemClick"' -and
    $masksArchiveXaml.OuterXml -match 'ItemClick="ListView_ItemClick"' -and
    $stickerArchiveClick -match 'StickerSetPopup\.GetForCurrentView\(\)\.ShowAsync\(stickerSet\.Id\)' -and
    $masksArchiveClick -match 'StickerSetPopup\.GetForCurrentView\(\)\.ShowAsync\(stickerSet\.Id\)' -and
    $stickerArchiveCode -notmatch 'ChangeStickerSet|InstallStickerSet|UninstallStickerSet' -and
    $masksArchiveCode -notmatch 'ChangeStickerSet|InstallStickerSet|UninstallStickerSet'
)

$messages = Read-Xaml 'Amugram/Themes/Messages.xaml'
$messagesTemplateOrder = Get-TemplateUiChildOrder $messages 'StickerSetItemTemplate'
$stickerArchiveTemplateOrder = Get-TemplateUiChildOrder $stickerArchiveXaml 'ArchivedStickerSetItemTemplate'
$masksArchiveTemplateOrder = Get-TemplateUiChildOrder $masksArchiveXaml 'ArchivedMaskSetItemTemplate'
$stickerListTemplateOrder = Get-LocalItemTemplateUiChildOrder $stickerPageXaml
$masksListTemplateOrder = Get-LocalItemTemplateUiChildOrder $masksPageXaml
$expectedOrder = @('Image', 'TextBlock', 'TextBlock')
function Test-RecycleChildPrefix([string[]]$ChildOrder, [string[]]$ExpectedPrefix) {
    if ($ChildOrder.Count -lt $ExpectedPrefix.Count) {
        return $false
    }

    for ($i = 0; $i -lt $ExpectedPrefix.Count; $i++) {
        if ($ChildOrder[$i] -ne $ExpectedPrefix[$i]) {
            return $false
        }
    }

    return $true
}

Assert-True 'Every installed and archived set template satisfies the phased recycle-handler child contract' (
    (Test-RecycleChildPrefix $messagesTemplateOrder $expectedOrder) -and
    (Test-RecycleChildPrefix $stickerListTemplateOrder $expectedOrder) -and
    (Test-RecycleChildPrefix $masksListTemplateOrder $expectedOrder) -and
    (Test-RecycleChildPrefix $stickerArchiveTemplateOrder $expectedOrder) -and
    (Test-RecycleChildPrefix $masksArchiveTemplateOrder $expectedOrder)
)

$generic = Read-Source 'Amugram/Themes/Generic.xaml'
$tableListView = Read-Source 'Amugram/Controls/TableListView.cs'
Assert-True 'Archive paging and TableListView retain platform virtualization' (
    $generic -match '<ItemsStackPanel' -and
    $tableListView -match 'class TableListView\s*:\s*ListView' -and
    $archiveBaseVm -match 'ISupportIncrementalLoading' -and
    $archiveBaseVm -match 'public bool HasMoreItems\s*=>\s*true'
)

Write-Output 'PASS: static sticker/mask route, view-model action, archive paging, and recycling checks completed without TDLib or account operations.'
