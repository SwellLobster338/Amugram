$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $appRoot 'Views/Settings/SettingsLanguagePage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsLanguagePage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsLanguageViewModel.cs'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModelText = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$appText = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$tokensText = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

try { [xml]$xaml = $xamlText }
catch { throw "SettingsLanguagePage.xaml is not valid XML: $_" }

Require ($xaml.DocumentElement.LocalName -eq 'HostedPage') 'HostedPage root and native Back host must remain.'
Require ($xamlText -notmatch 'Microsoft\.UI\.Xaml|muxc:') 'The page must remain compatible with native UWP on Windows 10 Mobile 15063.'

$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$list = $xaml.SelectSingleNode("//*[@x:Name='List']", $ns)
$search = $xaml.SelectSingleNode("//*[@x:Name='SearchField']", $ns)
Require ($null -ne $list) 'The language list was removed.'
Require ($null -ne $search) 'The language search field was removed.'
Require ($xamlText -match 'x:Name="EmptyLanguages"[\s\S]*?Text="\{CustomResource SettingsNoResults\}"') 'An empty language search gives no localized feedback.'
Require ($codeText.Contains('ViewModel.HasLoadedLanguages && ViewModel.Items.Count == 0')) 'Empty language feedback can appear before the first successful list response.'
Require ($viewModelText.Contains('HasLoadedLanguages = true') -and $viewModelText.Contains('if (response is LocalizationTargetInfo pack)')) 'Language results are not marked loaded only after a successful response.'
$successBranch = $viewModelText.IndexOf('if (response is LocalizationTargetInfo pack)')
$loadedAssignment = $viewModelText.IndexOf('HasLoadedLanguages = true')
Require ($viewModelText.Contains('private bool _hasLoadedLanguages;') -and $successBranch -ge 0 -and $loadedAssignment -gt $successBranch) 'Initial language-load state must be false and become true only within the successful-response branch.'
Require ($codeText.Contains('Loaded += SettingsLanguagePage_Loaded') -and $codeText.Contains('Unloaded += SettingsLanguagePage_Unloaded')) 'Language result updates are not scoped to the visible page lifetime.'
Require ($codeText.Contains('CollectionChanged -= Languages_CollectionChanged') -and $codeText.Contains('CollectionChanged += Languages_CollectionChanged')) 'Language result collection subscription is not detached/re-attached idempotently.'
Require ($codeText.Contains('PropertyChanged -= ViewModel_PropertyChanged') -and $codeText.Contains('PropertyChanged += ViewModel_PropertyChanged')) 'Loaded-state notifications are not detached/re-attached idempotently.'
Require ($list.GetAttribute('ItemsSource') -match 'ViewModel\.Items') 'The list is no longer bound to the filtered language collection.'
Require ($list.GetAttribute('ChoosingItemContainer') -eq 'OnChoosingItemContainer' -and
    $list.GetAttribute('ContainerContentChanging') -eq 'OnContainerContentChanging') 'Recycled language-row lifecycle handlers are missing.'
Require ($list.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Desktop.Language}') 'The language list has no accessible name.'
Require ($search.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Desktop.Search}') 'The search input has no accessible name.'
Require ($search.GetAttribute('Text') -match 'ViewModel\.Query' -and
    $search.GetAttribute('InputScope') -eq 'Search') 'Search text binding or keyboard scope changed.'
Require ($search.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileTouchPreferred}') 'Search lost the shared mobile touch target.'
Require ($xamlText -match 'AutomationProperties\.HelpText="\{x:Bind NativeName\}"') 'Language rows no longer expose the native name as secondary accessibility text.'
Require ($xamlText -match 'ItemsStackPanel AreStickyGroupHeadersEnabled="False"') 'The language list is no longer using its lightweight virtualized stack panel.'
Require ($xamlText -match 'AmugramMobileRowMinimum') 'Language choices no longer use the shared minimum row-height token.'
Require ($xamlText -match 'TextAlignment="Center"' -and $xamlText -notmatch 'HorizontalTextAlignment=') 'Centered premium marker must use a property available on Windows 10 Mobile 15063.'

foreach ($handler in @('ChangeTranslateChat_Click', 'OnChoosingItemContainer', 'OnContainerContentChanging', 'Language_ContextRequested', 'RadioButton_Checked')) {
    Require ($codeText.Contains($handler)) "Code-behind no longer preserves '$handler'."
}
Require ($codeText.Contains('content.Checked -= RadioButton_Checked') -and
    $codeText.Contains('content.Checked += RadioButton_Checked')) 'Recycled radio buttons do not detach/reattach selection handlers idempotently.'
Require ($codeText.Contains('content.Tag = language') -and $codeText.Contains('args.Handled = true')) 'A recycled row can keep stale language state.'
Require ($codeText.Contains('!info.IsInstalled')) 'The installed-only delete action guard was removed.'

foreach ($binding in @('ViewModel.Items', 'ViewModel.Query', 'ViewModel.TranslateMessages', 'ViewModel.TranslateChats', 'ViewModel.ChangeCommand', 'ViewModel.DeleteCommand')) {
    Require ($viewModelText.Contains($binding.Split('.')[-1])) "Language ViewModel contract '$binding' is missing."
}
Require ($viewModelText.Contains('FilterLanguages()') -and $viewModelText.Contains('MatchesLanguage')) 'Search no longer filters language packs locally.'
Require ($viewModelText.Contains('SetLanguageAsync(info, true)')) 'Language selection no longer uses the existing local language-pack apply flow.'
Require ($viewModelText.Contains('new DeleteLanguagePack(info.Id)')) 'Installed language-pack deletion route changed.'

$tokenNames = [regex]::Matches($xamlText, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $tokenNames) {
    Require ($tokensText -match "x:Key=`"$token`"") "Shared mobile token '$token' is undefined."
}
Require (($appText | Select-String -Pattern 'Themes/AmugramMobileTokens.xaml' -AllMatches).Matches.Count -eq 1) 'The shared token dictionary must be merged once.'
Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'The app minimum OS target changed.'

foreach ($culture in @('en', 'ru')) {
    $resourcePath = Join-Path $appRoot "Strings/$culture/Additional.resw"
    try { [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath)) }
    catch { throw "$culture Additional.resw is invalid or missing: $_" }
    foreach ($resource in @('DesktopLanguage', 'DesktopSearch', 'DesktopTranslateMessages', 'DesktopTranslateMessagesInfo1', 'DesktopShowTranslateButton', 'DesktopShowTranslateChatButton')) {
        $node = $resources.SelectSingleNode("/root/data[@name='$resource']")
        Require ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.value)) "$culture localization is missing or empty for '$resource'."
    }
    $coreResources = [xml][IO.File]::ReadAllText((Resolve-Path (Join-Path $appRoot "Strings/$culture/Resources.resw")))
    $emptySearch = $coreResources.SelectSingleNode("/root/data[@name='SettingsNoResults']")
    Require ($null -ne $emptySearch -and -not [string]::IsNullOrWhiteSpace($emptySearch.value)) "$culture core resources are missing or empty for 'SettingsNoResults'."
}
$englishResources = [xml][IO.File]::ReadAllText((Resolve-Path (Join-Path $appRoot 'Strings/en/Additional.resw')))
$russianResources = [xml][IO.File]::ReadAllText((Resolve-Path (Join-Path $appRoot 'Strings/ru/Additional.resw')))
Require ($englishResources.SelectSingleNode("/root/data[@name='DesktopTranslateMessagesInfo1']").value -notmatch 'right click') 'Translation guidance still describes a desktop-only pointer gesture.'
Require ($russianResources.SelectSingleNode("/root/data[@name='DesktopTranslateMessagesInfo1']").value -notmatch 'правой кноп') 'Russian translation guidance still describes a desktop-only pointer gesture.'

Write-Output 'PASS: language list/search accessibility, localized empty state and visible-page collection lifecycle, UWP 15063 layout, token closure, virtualization, recycled-row contracts, RU/EN resources, and language apply/delete routes.'
Write-Output 'ARM32 .368 device evidence predates the loaded-state correction; this focused source check does not claim that correction was built or device-tested.'
