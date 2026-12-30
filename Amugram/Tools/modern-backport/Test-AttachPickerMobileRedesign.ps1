$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Controls/AttachPickerFlyout.xaml'
$codePath = Join-Path $appRoot 'Controls/AttachPickerFlyout.xaml.cs'
$chatXamlPath = Join-Path $appRoot 'Views/ChatView.xaml'
$chatCodePath = Join-Path $appRoot 'Views/ChatView.xaml.cs'
$manifestPath = Join-Path $appRoot 'Package.appxmanifest'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$script:checks = 0

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.XmlResolver = $null
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

$xaml = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$chatXaml = [IO.File]::ReadAllText($chatXamlPath)
$chatCode = [IO.File]::ReadAllText($chatCodePath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$xamlDoc = Read-Xml $xamlPath
$manifest = Read-Xml $manifestPath
$tokens = Read-Xml $tokensPath

Assert-That ($xamlDoc.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Controls.AttachPickerFlyout') 'Attach picker XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml') -and $xaml.Contains('AmugramMobileSecondaryTextStyle')) 'The redesigned gallery heading is not using the shared mobile typography.'

$xNs = New-Object System.Xml.XmlNamespaceManager($xamlDoc.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$names = @($xamlDoc.SelectNodes('//@x:Name', $xNs) | ForEach-Object { $_.Value })
$duplicates = @($names | Group-Object | Where-Object { $_.Count -gt 1 })
Assert-That ($duplicates.Count -eq 0) ('Duplicate x:Name values: ' + (($duplicates | ForEach-Object Name) -join ', '))

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($xaml, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile design token: $key"
}

$resourceRefs = @([regex]::Matches($xaml, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('en', 'ru')) {
    $resources = Read-Xml (Join-Path $appRoot "Strings/$culture/Resources.resw")
    $namesInResources = @($resources.SelectNodes('/root/data') | ForEach-Object { $_.GetAttribute('name') })
    foreach ($resource in $resourceRefs) {
        Assert-That ($namesInResources -contains $resource) "Missing $culture Resources.resw key '$resource'."
        $value = $resources.SelectSingleNode("/root/data[@name='$resource']/value")
        Assert-That ($null -ne $value -and -not [string]::IsNullOrWhiteSpace($value.InnerText)) "Empty $culture Resources.resw key '$resource'."
    }
}

Assert-That ($xaml.Contains('Loaded="OnLoaded"') -and $xaml.Contains('ItemClick="Library_ItemClick"')) 'The existing gallery lifecycle or single-item activation handler changed.'
Assert-That ($xaml.Contains('ItemsSource') -eq $false) 'The media library must continue to be supplied by the existing code-behind collection.'
Assert-That ($xaml.Contains('SelectionMode="None"') -and $xaml.Contains('IsItemClickEnabled="True"') -and $xaml.Contains('ItemsStackPanel Orientation="Horizontal"')) 'Horizontal gallery scrolling or click-driven send behavior changed.'
Assert-That ($xaml.Contains('ScrollViewer.HorizontalScrollMode="Auto"') -and $xaml.Contains('ScrollViewer.VerticalScrollMode="Disabled"')) 'The gallery must remain horizontally scrollable and vertically contained.'
Assert-That ($xaml.Contains('x:Key="MenuFlyoutMaxWidth">360</x:Double>') -and $xaml.Contains('MaxWidth="{ThemeResource MenuFlyoutMaxWidth}"')) 'The existing maximum flyout width contract changed.'
Assert-That ($xaml.Contains('Height="112"') -and ([regex]::Matches($xaml, 'Width="80"').Count -ge 4)) 'The phone-sized gallery cells/camera target or their scroll height changed unexpectedly.'
Assert-That ([regex]::Matches($xaml, 'Width="48"').Count -eq 2 -and [regex]::Matches($xaml, 'Height="48"').Count -eq 2) 'Photo/video selection hit targets must remain enlarged and consistent.'

Assert-That ($xaml.Contains('x:DataType="models:StoragePhoto"') -and $xaml.Contains('x:DataType="models:StorageVideo"') -and $xaml.Contains('StorageMediaTemplateSelector.PhotoTemplate') -and $xaml.Contains('StorageMediaTemplateSelector.VideoTemplate')) 'Photo and video cell templates were removed or swapped.'
Assert-That ([regex]::Matches($xaml, 'Checked="CheckBox_Checked"').Count -eq 2 -and [regex]::Matches($xaml, 'Unchecked="CheckBox_Unchecked"').Count -eq 2 -and [regex]::Matches($xaml, 'Loaded="CheckBox_Loaded"').Count -eq 2) 'Recycled checkbox selection lifecycle handlers must remain attached to both media templates.'
Assert-That ($xaml.Contains('AutomationProperties.Name="{CustomResource ChatGallery}"') -and [regex]::Matches($xaml, 'AutomationProperties.Name="\{x:Bind File.DisplayName, Mode=OneWay\}"').Count -eq 4) 'The gallery and each selectable media item need accessible labels.'
Assert-That ($xaml.Contains('AutomationProperties.Name="{CustomResource ChatCamera}"') -and $xaml.Contains('AutomationProperties.HelpText="{x:Bind Duration, Mode=OneWay}"')) 'The camera action or video duration accessibility description is missing.'

Assert-That ($code.Contains('Library.ItemsSource = MediaLibraryCollection.GetForCurrentView()')) 'The gallery no longer uses the current-view media collection.'
Assert-That ($code.Contains('SelectedItems.Clear()') -and $code.Contains('ItemSelectionChanged?.Invoke(this, new MediaSelectedItemsEventArgs(SelectedItems))')) 'Opening the picker must keep clearing and publishing selection through the existing lifecycle event.'
Assert-That ($code.Contains('var availableWidth = Math.Max(0, Window.Current.Bounds.Width - 24)') -and $code.Contains('Library.MinWidth = Library.MaxWidth')) 'The gallery must continue fitting to the current screen width.'
Assert-That ($code.Contains('private void Library_ItemClick') -and $code.Contains('ItemClick?.Invoke(this, new MediaSelectedEventArgs((StorageMedia)e.ClickedItem, true))')) 'Single media selection no longer propagates through the existing event.'
Assert-That ($code.Contains('private async void Camera_Click') -and $code.Contains('new CameraCaptureUI()') -and $code.Contains('CameraCaptureUIMode.PhotoOrVideo')) 'The system camera capture action changed.'
Assert-That ($code.Contains('CameraCaptureUIPhotoFormat.Jpeg') -and $code.Contains('CameraCaptureUIVideoFormat.Mp4') -and $code.Contains('StorageVideo.CreateAsync(file)') -and $code.Contains('StoragePhoto.CreateAsync(file)')) 'Existing photo/video camera formats or media dispatch changed.'
Assert-That ($code.Contains('SaveCameraMediaInGallery') -and $code.Contains('KnownFolders.CameraRoll') -and $code.Contains('ItemClick?.Invoke(this, new MediaSelectedEventArgs')) 'Camera-roll opt-in and outbound media events changed.'
Assert-That ($manifest.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Capabilities"]/*[local-name()="DeviceCapability" and @Name="webcam"]') -ne $null) 'The existing webcam capability is missing from the package manifest.'

foreach ($menuItem in @('AttachMedia', 'AttachCamera', 'AttachDocument', 'AttachLocation', 'AttachPoll', 'AttachContact')) {
    Assert-That ($chatXaml.Contains(('x:Name="' + $menuItem + '"'))) "Existing chat attachment option '$menuItem' disappeared."
}
Assert-That ($chatXaml.Contains('x:Name="AttachPicker"') -and $chatXaml.Contains('ItemSelectionChanged="AttachPickerFlyout_ItemSelectionChanged"') -and $chatXaml.Contains('ItemClick="AttachPickerFlyout_ItemClick"')) 'The gallery picker event lifecycle is no longer wired by ChatView.'
Assert-That ($chatCode.Contains('ViewModel.SendStorageMediaCommand.Execute(new List<Entities.StorageMedia> { e.Item })') -and $chatCode.Contains('ViewModel.SendStorageMediaCommand') -and $chatCode.Contains('ViewModel.SendStorageFileCommand')) 'The existing single/multi-photo and file send paths changed.'
Assert-That ($chatCode.Contains('AttachLocation.IsEnabled = false') -and $chatCode.Contains('AttachPoll.IsEnabled = false') -and $chatCode.Contains('AttachContact.IsEnabled = false')) 'Non-media attachment actions must remain disabled while media items are selected.'

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected the Windows 10 Mobile 15063 minimum, found '$platformMin'."
Assert-That (-not $xaml.Contains('NavigationView') -and -not $xaml.Contains('StackPanel Spacing=') -and -not $xaml.Contains('TextLineBounds=')) 'A UI API outside the Windows 10 Mobile 15063 baseline was introduced.'

'PASS: attach picker XML, localized labels, mobile hit targets, accessibility, event lifecycle, camera capability, send routes and API 15063 preflight ({0} assertions). Source/XML only; no camera or file picker was opened.' -f $script:checks
