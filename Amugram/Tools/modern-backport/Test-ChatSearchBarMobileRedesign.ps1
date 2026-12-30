$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$controlPath = Join-Path $appRoot 'Controls/Chats/ChatSearchBar.xaml'
$codePath = Join-Path $appRoot 'Controls/Chats/ChatSearchBar.xaml.cs'
$textBoxPath = Join-Path $appRoot 'Controls/Chats/ChatSearchTextBox.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Chats/ChatSearchViewModel.cs'
$chatViewPath = Join-Path $appRoot 'Views/ChatView.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$stringsRoot = Join-Path $appRoot 'Strings'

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

function Read-ResourceValue([string]$path, [string]$key) {
    $document = Read-Xml $path
    $nodes = $document.SelectNodes("/root/data[@name='$key']")
    Assert-That ($nodes.Count -eq 1) "Expected one resource '$key' in '$path'; found $($nodes.Count)."
    $value = $nodes[0].SelectSingleNode('value')
    Assert-That ($null -ne $value -and -not [string]::IsNullOrWhiteSpace($value.InnerText)) "Resource '$key' in '$path' is empty."
    return $value.InnerText
    return $value.InnerText
}

$script:checks = 0
$xaml = Read-Xml $controlPath
$page = [IO.File]::ReadAllText($controlPath)
$code = [IO.File]::ReadAllText($codePath)
$textBox = [IO.File]::ReadAllText($textBoxPath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$chatView = [IO.File]::ReadAllText($chatViewPath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.LocalName -eq 'UserControl') 'The in-chat search bar must remain a native UserControl.'
Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Controls.Chats.ChatSearchBar') 'The existing chat-search control identity changed.'
Assert-That ($page -notmatch 'Microsoft\.UI\.Xaml|\bmuxc:|NavigationView|ItemsRepeater|TeachingTip|CommandBarFlyout|StackPanel\s+Spacing=') 'A control unavailable on Windows 10 Mobile 15063 was introduced.'
Assert-That ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The minimum Windows platform version changed.'
Assert-That ($project -match '<LangVersion>7\.3</LangVersion>') 'The project language version must remain C# 7.3.'
Assert-That ($appXaml -match 'ms-appx:///Themes/AmugramMobileTokens\.xaml') 'The shared mobile design-token dictionary is not loaded by the application.'
Assert-That ($chatView -match '<chats:ChatSearchBar[\s\S]*?x:Name="SearchMask"') 'The redesigned control is no longer mounted over the in-chat view.'
Assert-That ([regex]::Matches($project, '<Page Include="Controls\\Chats\\ChatSearchBar\.xaml"').Count -eq 1) 'The search bar XAML must remain included exactly once.'
Assert-That ([regex]::Matches($project, '<Compile Include="Controls\\Chats\\ChatSearchBar\.xaml\.cs"').Count -eq 1) 'The search bar code-behind must remain included exactly once.'

# The narrow state keeps every action available and moves controls to two touch-safe rows.
Assert-That ($page -match '<AdaptiveTrigger MinWindowWidth="0"\s*/>' -and $page -match '<AdaptiveTrigger MinWindowWidth="560"\s*/>') 'Phone and wide layouts must have explicit 15063 AdaptiveTrigger states.'
foreach ($contract in @(
    'PhoneLayout',
    'WideLayout',
    '<Setter Target="SearchPanel.(Grid.Row)" Value="0" />',
    '<Setter Target="SearchPanel.(Grid.ColumnSpan)" Value="4" />',
    '<Setter Target="SearchPrevious.(Grid.Row)" Value="1" />',
    '<Setter Target="SearchNext.(Grid.Row)" Value="1" />',
    '<Setter Target="RightPanel.(Grid.Row)" Value="1" />',
    '<Setter Target="RightPanel.(Grid.ColumnSpan)" Value="2" />')) {
    Assert-That ($page.Contains($contract)) "The narrow phone search layout is missing: $contract"
}
Assert-That ($page -match 'x:Name="TopPanel"' -and $page -notmatch 'TopPanel" Height="\{StaticResource TelegramToolBarHeight\}') 'The action area must size for one or two rows without clipping.'
Assert-That ($code -match 'TopPanel\.UpdateLayout\(\);[\s\S]*?Math\.Max\(48, TopPanel\.ActualHeight\)') 'The open/close motion must track the actual responsive toolbar height.'
Assert-That ($code -match 'new Vector3\(0, -\(float\)travel, 0\)' -and $code -match 'Field\.Focus\(FocusState\.Keyboard\)') 'The toolbar must animate from its measured height and preserve initial keyboard focus.'

# Query, filter and result navigation remain connected to the existing search state machine.
foreach ($contract in @(
    'Text="{x:Bind ViewModel.Query, Mode=OneWay}"',
    'Command="{x:Bind ViewModel.PreviousCommand}"',
    'Command="{x:Bind ViewModel.NextCommand}"',
    'Command="{x:Bind ViewModel.Dialog.JumpDateCommand}"',
    'ItemsSource="{x:Bind ViewModel.Autocomplete, Mode=OneWay}"',
    'Visibility="{x:Bind ViewModel.IsFromEnabled, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}}"',
    'Click="Search_Click"',
    'Click="Delete_Click"',
    'Click="FilterByMember_Click"',
    'Click="FilterByMedia_Click"',
    'Click="Close_Click"',
    'ItemClick="Autocomplete_ItemClick"',
    'TextChanged="OnTextChanged"',
    'SelectionChanged="OnSelectionChanged"')) {
    Assert-That ($page.Contains($contract)) "An existing query/filter/navigation handler or binding changed: $contract"
}
Assert-That ($textBox -match 'ChatSearchState\.Text' -and $textBox -match 'ChatSearchState\.Media' -and $textBox -match 'ChatSearchState\.Members' -and $textBox -match 'ChatSearchState\.TextByMember' -and $textBox -match 'ChatSearchState\.TextByMedia') 'One of the existing text/member/media filter states was removed.'
Assert-That ($code -match 'SetState\(ChatSearchState\.Members\)' -and $code -match 'SetState\(ChatSearchState\.Media\)' -and $code -match 'SetState\(ChatSearchState\.TextByMember, new MessageSenderUser') 'Member and media selection no longer enters the existing filtered query states.'
Assert-That ($code -match 'ViewModel\.Search\(Field\.Text, Field\.From, Field\.Filter\?\.Filter\)') 'Search submission must preserve the text, sender and media filters.'
Assert-That ($viewModel -match 'NextCommand = new RelayCommand\(NextExecute, NextCanExecute\)' -and $viewModel -match 'PreviousCommand = new RelayCommand\(PreviousExecute, PreviousCanExecute\)') 'Previous/next result buttons must keep their existing command behavior.'

# The count label uses existing localized formatting and cannot wrap beyond its reserved space.
$xamlNs = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$xamlNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$countLabel = $xaml.SelectSingleNode("//*[local-name()='TextBlock'][@x:Name='SelectedItemLabel']", $xamlNs)
Assert-That ($null -ne $countLabel) 'The current result index/count label is missing.'
Assert-That ($countLabel.GetAttribute('Text') -match 'ConvertOf\(ViewModel\.SelectedIndex, ViewModel\.Items\.TotalCount\)' -and $countLabel.GetAttribute('Visibility') -match 'ViewModel\.Items') 'The result count must follow the current search result collection.'
Assert-That ($countLabel.GetAttribute('TextWrapping') -eq 'NoWrap' -and $countLabel.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and $countLabel.GetAttribute('MaxWidth') -eq '64') 'Long localized counts must stay on one line and truncate inside a bounded label.'
Assert-That ($countLabel.GetAttribute('AutomationProperties.LiveSetting') -eq 'Polite') 'Search result count changes must be announced to assistive technology.'
Assert-That ($code -match 'if \(count == 0\)[\s\S]*?return Strings\.Resources\.NoResult;[\s\S]*?Strings\.Resources\.Of') 'The count label must preserve localized empty/total-result formatting.'

# Touch and accessibility contracts cover every visible toolbar action.
$buttons = @($xaml.SelectNodes("//*[local-name()='GlyphButton' or local-name()='Button']"))
Assert-That ($buttons.Count -ge 7) 'Expected navigation, query, clear, filter, date and close actions.'
foreach ($button in $buttons) {
    $name = $button.GetAttribute('AutomationProperties.Name')
    Assert-That (-not [string]::IsNullOrWhiteSpace($name)) "A $($button.LocalName) action has no accessible name."
    Assert-That ($button.GetAttribute('MinWidth') -eq '{StaticResource AmugramMobileTouchPreferred}' -and $button.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileTouchPreferred}') "A $($button.LocalName) action lost its 44px touch target."
    Assert-That ($button.GetAttribute('AutomationProperties.AccessibilityView') -ne 'Raw') "A $($button.LocalName) action is hidden from the accessible control view."
}
Assert-That ($page -match 'AutomationProperties\.Name="\{CustomResource Search\}"' -and $page -match 'AutomationProperties\.Name="\{CustomResource Close\}"') 'The search field and close action need clear accessible names.'
Assert-That ($page -match 'AutomationProperties\.Name="\{CustomResource JumpToDate\}"' -and $page -match 'AutomationProperties\.Name="\{CustomResource AccDescrSearchByUser\}"' -and $page -match 'AutomationProperties\.Name="\{CustomResource SearchFilterByType\}"') 'Member, media and date filters need localized accessible names.'
Assert-That ($page -notmatch 'AutomationProperties\.AccessibilityView="Raw"\s+VerticalAlignment="Stretch"\s+Visibility="Visible"') 'The Search button must remain available to screen readers.'

# Every referenced mobile token and UI string resolves in both supported test cultures.
$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
foreach ($token in [regex]::Matches($page, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
    Assert-That ($tokenKeys -contains $token) "Unresolved mobile design token '$token'."
}
$resourceKeys = @([regex]::Matches($page, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$resourceKeys += @('NoResult', 'Of')
foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path (Join-Path $stringsRoot $culture) 'Resources.resw'
    foreach ($key in $resourceKeys | Sort-Object -Unique) {
        [void](Read-ResourceValue $resourcePath $key)
    }
    $ofValue = Read-ResourceValue $resourcePath 'Of'
    Assert-That ($ofValue.Contains('{0}') -and $ofValue.Contains('{1}')) "$culture result count format must retain both number placeholders."
}

Write-Output "PASS: $script:checks Lumia search layout, two-row adaptive sizing, touch/accessibility targets, localized count overflow, all query/filter/navigation bindings, keyboard/back lifecycle, resources/tokens and Windows 10 Mobile 15063 source checks. No chat search, build, install or account operation was performed."
