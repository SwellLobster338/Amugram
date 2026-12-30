$ErrorActionPreference = 'Stop'

$viewPath = Join-Path $PSScriptRoot '../../Amugram/Views/Channels/ChannelCreateStep1Page.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/Channels/ChannelCreateStep1Page.xaml.cs'
$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Channels/ChannelCreateStep1ViewModel.cs'
$tokensPath = Join-Path $PSScriptRoot '../../Amugram/Themes/AmugramMobileTokens.xaml'
$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml'
$ruPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw'
$enPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw'

$viewText = [IO.File]::ReadAllText($viewPath)
$codeText = [IO.File]::ReadAllText($codePath)
$viewModelText = [IO.File]::ReadAllText($viewModelPath)
$tokensText = [IO.File]::ReadAllText($tokensPath)
$appText = [IO.File]::ReadAllText($appPath)

try { [xml]$view = $viewText }
catch { throw "ChannelCreateStep1Page.xaml is not valid XML: $_" }

if ($viewText -match 'Microsoft\.UI\.Xaml|muxc:') { throw 'The redesigned page introduced a WinUI-only control/namespace.' }
if ($view.DocumentElement.LocalName -ne 'HostedPage') { throw 'HostedPage root/navigation and system Back integration changed.' }

$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

foreach ($name in @('PageScrollViewer', 'Photo', 'Title', 'About')) {
    if ($null -eq $view.SelectSingleNode("//*[@x:Name='$name']", $ns)) {
        throw "ChannelCreateStep1Page.xaml lost required x:Name '$name'."
    }
}

foreach ($handler in @('Title_Loaded', 'EditPhoto_Click')) {
    if ($codeText -notmatch "private (?:async )?void $handler\(") {
        throw "ChannelCreateStep1Page.xaml.cs lost handler '$handler'."
    }
    if ($viewText -notmatch "(?:Loaded|Click)=`"$handler`"") {
        throw "ChannelCreateStep1Page.xaml no longer wires handler '$handler'."
    }
}

foreach ($member in @('SendCommand', 'Title', 'Preview', 'About', 'EditPhotoCommand')) {
    if ($viewModelText -notmatch "\b$member\b") {
        throw "ChannelCreateStep1ViewModel no longer exposes '$member'."
    }
}

if ($viewText -notmatch 'Command="\{x:Bind ViewModel\.SendCommand\}"') { throw 'Create header is no longer bound to the existing SendCommand.' }
if ($viewText -notmatch 'Text="\{x:Bind ViewModel\.Title, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged\}"') { throw 'Channel title no longer updates the existing VM as the user types.' }
if ($viewText -notmatch 'Text="\{x:Bind ViewModel\.About, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged\}"') { throw 'Channel description no longer updates the existing VM as the user types.' }
if ($viewText -notmatch 'AcceptsReturn="True"') { throw 'Channel description is no longer multiline.' }
if ($viewText -notmatch 'VerticalScrollMode="Auto"' -or $viewText -notmatch 'HorizontalScrollMode="Disabled"') { throw 'Form no longer supports phone scrolling without horizontal drift.' }
if ($viewText -notmatch 'MinHeight="\{StaticResource AmugramMobileRowMinimum\}"') { throw 'Channel title lost the shared mobile row-height token.' }
if ($viewText -notmatch 'Width="72"[\s\S]*?Height="72"') { throw 'Photo picker target is no longer sized for touch.' }
if ($codeText -notmatch 'Title\.Focus\(FocusState\.Keyboard\)') { throw 'Initial keyboard focus on the channel name was removed.' }
if ($codeText -notmatch 'picker\.PickSingleMediaAsync\(\)' -or $codeText -notmatch 'ImageCropperMask\.Ellipse') { throw 'Existing photo picker/crop flow changed.' }
if ($codeText -notmatch 'ViewModel\.EditPhotoCommand\.Execute\(media\)') { throw 'The current photo picker no longer delegates the selected file to its existing command.' }
if ($codeText -notmatch 'private ImageSource ConvertPhoto\(string title, ImageSource preview\)') { throw 'The preview converter does not accept bounded/cropped ImageSource output.' }
if ($viewModelText -notmatch 'RelayCommand<StorageMedia> EditPhotoCommand' -or $viewModelText -notmatch 'public ImageSource Preview') { throw 'The view model command/preview does not preserve the edited StorageMedia contract.' }
if ($codeText -notmatch 'class ChannelCreateStep1Page : HostedPage') { throw 'Channel creation page no longer uses HostedPage navigation.' }
if ($codeText -notmatch 'private Visibility ConvertPhotoVisibility\(string title, ImageSource preview\)') { throw 'The preview-visibility converter must accept the same ImageSource type as the real view-model preview.' }

$tokenNames = [regex]::Matches($viewText, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $tokenNames) {
    if ($tokensText -notmatch "x:Key=`"$token`"") { throw "Shared mobile token '$token' is not defined." }
}

foreach ($resource in @('ChannelTitleMaxLength', 'ChannelAboutMaxLength')) {
    if ($appText -notmatch "x:Key=`"$resource`"") { throw "Existing resource '$resource' is missing from App.xaml." }
}

foreach ($language in @(@{ Name = 'RU'; Path = $ruPath }, @{ Name = 'EN'; Path = $enPath })) {
    try { [xml]$resx = [IO.File]::ReadAllText($language.Path) }
    catch { throw "$($language.Name) resources are not valid XML: $_" }
    foreach ($resource in [regex]::Matches($viewText, '\{CustomResource ([A-Za-z0-9_.]+)\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
        if ($null -eq $resx.SelectSingleNode("/root/data[@name='$resource']")) {
            throw "$($language.Name) localization is missing '$resource'."
        }
    }
}

'PASS: channel creation step one retains picker/title/about/create/focus/back bindings; XML, native UWP control usage, shared token closure, RU/EN resources, scroll behavior, keyboard focus, and phone touch sizing passed. Source-only; no build/device validation.'
