$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$popupPath = Join-Path $appRoot 'Views/Popups/TranslateMessagePopup.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$ruPath = Join-Path $appRoot 'Strings/ru/Resources.resw'
$enPath = Join-Path $appRoot 'Strings/en/Resources.resw'
$ruAdditionalPath = Join-Path $appRoot 'Strings/ru/Additional.resw'
$enAdditionalPath = Join-Path $appRoot 'Strings/en/Additional.resw'

foreach ($path in @($popupPath, $projectPath, $appPath, $tokensPath, $ruPath, $enPath, $ruAdditionalPath, $enAdditionalPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Required translation popup layout file is missing: $path" }
}

$source = [IO.File]::ReadAllText($popupPath)
$project = [IO.File]::ReadAllText($projectPath)
$app = [IO.File]::ReadAllText($appPath)
[xml]$tokens = Get-Content -LiteralPath $tokensPath -Raw

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
    $script:checks++
}

function Read-Resource([string]$path, [string]$key) {
    [xml]$document = Get-Content -LiteralPath $path -Raw
    $entry = $document.SelectSingleNode("/root/data[@name='$key']/value")
    Require ($null -ne $entry -and -not [string]::IsNullOrWhiteSpace($entry.InnerText)) "Resource '$key' is missing or empty in '$path'."
    return $entry.InnerText
}

$script:checks = 0
$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })

# Keep the actual runtime popup and its existing class/project route.
Require ($source.Contains('public sealed class TranslateMessagePopup : ContentPopup')) 'Translation no longer uses the mobile ContentPopup host.'
Require ([regex]::Matches($project, '<Compile Include="Views\\Popups\\TranslateMessagePopup\.cs"').Count -eq 1) 'The translation popup code-behind must remain included exactly once.'
Require ($app.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged into application resources.'
foreach ($token in @('AmugramMobileTypeBody', 'AmugramMobileTextPrimaryBrush', 'AmugramMobileSurfaceCardStyle')) {
    Require ($tokenKeys -contains $token) "The mobile token '$token' is not defined."
}

# Compact phone composition, clear reading hierarchy and safe handling of long output.
Require ($source.Contains('MaxWidth = 520') -and $source.Contains('HorizontalAlignment = HorizontalAlignment.Stretch')) 'The popup content no longer expands to phone width while staying bounded on larger windows.'
Require ($source.Contains('_language.MinHeight = 48') -and $source.Contains('_language.MinWidth = 0')) 'The target-language selector lost its touch height or narrow-width behavior.'
Require ($source.Contains('AutomationProperties.SetName(_language, languageLabel)')) 'The language selector has no explicit accessible name.'
Require ($source.Contains('Style = Application.Current.Resources["AmugramMobileSurfaceCardStyle"] as Style')) 'The result is no longer presented on the shared, theme-aware mobile surface.'
Require ($source.Contains('Padding = new Thickness(16)') -and $source.Contains('MinHeight = 112')) 'The translated result card lost readable phone padding or empty-state height.'
Require ($source.Contains('_result.FontSize = (double)Application.Current.Resources["AmugramMobileTypeBody"]')) 'The translation result no longer uses the shared readable mobile body size.'
Require ($source.Contains('_result.TextWrapping = TextWrapping.Wrap') -and $source.Contains('public TextWrapping TextWrapping { get => _text.TextWrapping; set => _text.TextWrapping = value; }')) 'Long translated lines no longer wrap in the RichTextBlock host.'
Require ($source.Contains('_result.Foreground = Application.Current.Resources["AmugramMobileTextPrimaryBrush"] as Brush')) 'Translation result text no longer follows the theme-aware primary text color.'
Require ($source.Contains('AutomationProperties.SetName(_result, translationTitle)')) 'The translation result has no accessible name.'
Require ($source.Contains('HorizontalScrollMode = ScrollMode.Disabled') -and $source.Contains('HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled')) 'Long text can introduce horizontal popup scrolling.'
Require ($source.Contains('VerticalScrollMode = ScrollMode.Auto') -and $source.Contains('VerticalScrollBarVisibility = ScrollBarVisibility.Auto') -and $source.Contains('IsVerticalRailEnabled = true')) 'Long translation output is not vertically touch-scrollable.'
Require ($source.Contains('MaxHeight = Math.Max(160, Window.Current.Bounds.Height - 244)')) 'The result viewport no longer leaves room for the title and phone actions.'

# Retry and Close actions both have phone-sized touch targets; no keyboard input is present.
Require ($source.Contains('_retry.MinHeight = 48') -and $source.Contains('_retry.MinWidth = 72')) 'Retry no longer meets the mobile touch target.'
Require ($source.Contains('AutomationProperties.SetName(_retry, Strings.Resources.Retry)')) 'Retry has no screen-reader name.'
Require ($source.Contains('closeButtonStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 48d))') -and
    $source.Contains('closeButtonStyle.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 72d))') -and
    $source.Contains('PrimaryButtonStyle = closeButtonStyle')) 'The ContentDialog Close action no longer has a touch-safe button style.'
Require ($source.Contains('PrimaryButtonText = Strings.Resources.Close')) 'The standard ContentDialog Back/Close action changed.'
Require (-not $source.Contains('TextBox') -and -not $source.Contains('RichEditBox') -and -not $source.Contains('InputPane')) 'A text-entry/keyboard lifecycle was introduced without an explicit keyboard-aware path.'

# Preserve result selection/copy policy for protected and unprotected messages.
Require ($source.Contains('IsTextSelectionEnabled = !contentProtected')) 'Protected-message copy restrictions changed.'
Require ($source.Contains('public bool IsTextSelectionEnabled { get => _text.IsTextSelectionEnabled; set => _text.IsTextSelectionEnabled = value; }')) 'Text selection no longer reaches the underlying rich result view.'
Require ($source.Contains('public InlineCollection Inlines => _paragraph.Inlines')) 'Formatted translation result rendering no longer uses the existing inline renderer.'

# Keep translation request, language persistence, retry/error and stale/closed guards intact.
foreach ($contract in @(
    'new TranslateMessageText(_chatId, _messageId, code, string.Empty)',
    '_language.SelectionChanged += async (s, e) => await TranslateAsync()',
    'Opened += async (s, e) => { _closed = false; await TranslateAsync(); }',
    'Closed += (s, e) => { _closed = true; ++_request; }',
    'ApplicationData.Current.LocalSettings.Values[SettingKey] = code',
    'if (_closed || request != _request) return;',
    'ShowError(error?.Code == 429',
    '_retry.Visibility = Visibility.Visible')) {
    Require ($source.Contains($contract)) "Existing translation lifecycle/request contract changed: $contract"
}

# Reuse shipped RU/EN labels; this layout adds no new localized strings.
foreach ($culture in @(
    @{ Name = 'Russian'; Main = $ruPath; Additional = $ruAdditionalPath },
    @{ Name = 'English'; Main = $enPath; Additional = $enAdditionalPath })) {
    foreach ($key in @('Close', 'Retry')) { [void](Read-Resource $culture.Main $key) }
    [void](Read-Resource $culture.Additional 'BackportText378')
    [void](Read-Resource $culture.Additional 'BackportText377')
}

"PASS: $script:checks translation-popup mobile layout contracts, shared theme tokens, 48px actions, long-text wrapping/scroll, accessible labels, protected selection/copy policy, RU/EN resources and preserved request/error/close lifecycle. Source-only; no translation request, account action, build, install or Lumia visual check was performed."
