$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/Settings/SettingsSessionsPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsSessionsPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsSessionsViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$settingsPageCodePath = Join-Path $appRoot 'Views/SettingsPage.xaml.cs'

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

function Get-MethodSource([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "FAIL: missing method $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "FAIL: missing method body $signature" }
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "FAIL: unterminated method body $signature"
}

$script:checks = 0
$xamlText = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$settingsPageCode = [IO.File]::ReadAllText($settingsPageCodePath)
$xaml = Read-Xml $xamlPath
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsSessionsPage') 'XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'Shared mobile token dictionary is not merged by App.xaml.'

$xNs = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$names = @($xaml.SelectNodes('//@x:Name', $xNs) | ForEach-Object { $_.Value })
$duplicates = @($names | Group-Object | Where-Object { $_.Count -gt 1 })
Assert-That ($duplicates.Count -eq 0) ('Duplicate x:Name values: ' + (($duplicates | ForEach-Object Name) -join ', '))

$tokenNs = [System.Xml.XmlNamespaceManager]::new($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile token: $key"
}

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected minimum platform 10.0.15063.0, found '$platformMin'."
$pageInclude = [regex]::Matches($project, '<Page Include="Views\\Settings\\SettingsSessionsPage\.xaml"')
$compileInclude = [regex]::Matches($project, '<Compile Include="Views\\Settings\\SettingsSessionsPage\.xaml\.cs"')
Assert-That ($pageInclude.Count -eq 1) "Expected one Page include, found $($pageInclude.Count)."
Assert-That ($compileInclude.Count -eq 1) "Expected one code-behind Compile include, found $($compileInclude.Count)."
Assert-That ($settingsPageCode.Contains('Navigate(typeof(SettingsSessionsPage))')) 'Settings route no longer navigates to SettingsSessionsPage.'

$resourceRefs = @([regex]::Matches($xamlText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('ru', 'en')) {
    $additional = Read-Xml (Join-Path $appRoot "Strings/$culture/Additional.resw")
    $resources = Read-Xml (Join-Path $appRoot "Strings/$culture/Resources.resw")
    $resourceNames = @($additional.SelectNodes('/root/data') | ForEach-Object { $_.GetAttribute('name') }) +
        @($resources.SelectNodes('/root/data') | ForEach-Object { $_.GetAttribute('name') })
    foreach ($resource in $resourceRefs) {
        $resourceName = $resource.Replace('.', '')
        Assert-That ($resourceNames -contains $resourceName) "Missing $culture Additional.resw resource '$resourceName' used by the page."
    }
}

Assert-That ($xamlText.Contains('IsSourceGrouped="True"')) 'Grouped sessions source contract was removed.'
Assert-That ($xamlText.Contains('ItemsSource="{x:Bind ItemsSource.View}"')) 'Grouped CollectionViewSource is no longer bound to the list.'
Assert-That ($xamlText.Contains('<ItemsStackPanel AreStickyGroupHeadersEnabled="False"')) 'Virtualized ItemsStackPanel contract was removed.'
Assert-That ($xamlText.Contains('ContainerContentChanging="OnContainerContentChanging"')) 'Container recycling callback is no longer wired.'
Assert-That ($xamlText.Contains('IsItemClickEnabled="True"') -and $xamlText.Contains('SelectionMode="None"')) 'Touch list click/selection behavior changed.'
Assert-That ($xamlText.Contains('ItemsPanelCornerRadius="{StaticResource AmugramMobileRadiusCard}"')) 'Session groups no longer use shared mobile card corners.'
Assert-That ($xamlText.Contains('ViewModel.Items.Count, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}')) 'Bulk sign-out/helper visibility is not tied to active other-session groups.'
Assert-That ($xamlText.Contains('ViewModel.TerminateOthersCommand')) 'Bulk sign-out command binding is missing.'
Assert-That ($xamlText.Contains('Click="Current_Click"') -and $xamlText.Contains('ViewModel.Current, Mode=OneWay')) 'Current-session details action/binding changed.'
Assert-That ($xamlText.Contains('SessionTtlOptionsPanel') -and $code.Contains('IsEnabled = ViewModel.IsTtlEnabled') -and $code.Contains('UpdateSessionTtlOptionsEnabled')) 'Inactive-session TTL radio list lost its loading-state gate.'
Assert-That ($xamlText.Contains('AmugramMobileRowMinimum') -and $code.Contains('MinHeight = 48') -and $code.Contains('HorizontalContentAlignment = HorizontalAlignment.Stretch')) 'Session actions/TTL radio choices lost mobile touch sizing.'
Assert-That (-not $xamlText.Contains('<ComboBox') -and $code.Contains('GroupName = "SessionTtl"') -and $code.Contains('UpdateSessionTtlOptionSelection')) 'TTL choices reverted to the cramped, system-accented dropdown.'

Assert-That ($code -match 'private\s+void\s+ListView_ItemClick\s*\(object\s+sender,\s*ItemClickEventArgs\s+e\)') 'ListView_ItemClick handler signature is missing.'
Assert-That ($code -match 'private\s+void\s+Current_Click\s*\(object\s+sender,\s*RoutedEventArgs\s+e\)') 'Current_Click handler signature is missing.'
$itemClick = Get-MethodSource $code 'private void ListView_ItemClick('
$currentClick = Get-MethodSource $code 'private void Current_Click('
$recycle = Get-MethodSource $code 'private void OnContainerContentChanging('
Assert-That ($itemClick.Contains('ViewModel.TerminateCommand.Execute(e.ClickedItem)')) 'Other-session click no longer opens the existing action flow.'
Assert-That ($currentClick.Contains('ViewModel.TerminateCommand.Execute(ViewModel.Current)')) 'Current-session click no longer opens the existing details flow.'
Assert-That ($recycle.Contains('args.InRecycleQueue') -and $recycle.Contains('cell.UpdateSession(args.Item as Session)')) 'Recycling guard/session-cell update contract changed.'

$terminate = Get-MethodSource $viewModel 'private async void TerminateExecute(Session session)'
$terminateOther = Get-MethodSource $viewModel 'private async void TerminateOtherExecute()'
$sessionConfirm = $terminate.IndexOf('MessagePopup.ShowAsync(Strings.Resources.TerminateSessionQuestion', [StringComparison]::Ordinal)
$sessionSend = $terminate.IndexOf('new TerminateSession(session.Id)', [StringComparison]::Ordinal)
$otherConfirm = $terminateOther.IndexOf('MessagePopup.ShowAsync(Strings.Resources.AreYouSureSessions', [StringComparison]::Ordinal)
$otherSend = $terminateOther.IndexOf('new TerminateAllOtherSessions()', [StringComparison]::Ordinal)
Assert-That ($sessionConfirm -ge 0 -and $sessionSend -gt $sessionConfirm) 'Single-session termination request is not guarded by its confirmation dialog.'
Assert-That ($terminate.IndexOf('if (session.IsCurrent) return;', [StringComparison]::Ordinal) -ge 0 -and $terminate.IndexOf('if (session.IsCurrent) return;', [StringComparison]::Ordinal) -lt $sessionSend) 'Current-session termination guard was removed.'
Assert-That ($otherConfirm -ge 0 -and $otherSend -gt $otherConfirm -and $terminateOther.Contains('terminate == ContentDialogResult.Primary')) 'Terminate-all request is not guarded by explicit confirmation.'

Write-Output "PASS: $script:checks mobile sessions UI, localization, route, virtualization, bindings, 15063 floor, and confirmation contracts. Static source checks only; no build, install, device, TTL change, or session action was run."
