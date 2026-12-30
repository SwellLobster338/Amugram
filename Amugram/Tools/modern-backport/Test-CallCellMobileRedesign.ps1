$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/CallCell.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/CallCell.xaml.cs'
$mainXamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$mainCodePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
$tokensPath = Join-Path $PSScriptRoot '../../Amugram/Themes/AmugramMobileTokens.xaml'

$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$mainXaml = [IO.File]::ReadAllText((Resolve-Path $mainXamlPath))
$mainCode = [IO.File]::ReadAllText((Resolve-Path $mainCodePath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$xNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'

function Get-XamlElementByName([xml]$document, [string]$name) {
    foreach ($node in $document.SelectNodes('//*')) {
        if ($node.GetAttribute('Name', $xNamespace) -eq $name) { return $node }
    }
    throw "Missing XAML element named $name."
}

function Assert-Contains([string]$text, [string]$expected, [string]$message) {
    if (-not $text.Contains($expected)) { throw $message }
}

$root = $xaml.DocumentElement
if ($root.LocalName -ne 'StackPanel' -or $root.GetAttribute('Class', $xNamespace) -ne 'Amugram.Controls.Cells.CallCell') {
    throw 'CallCell root type/class changed; the existing DataTemplate can no longer instantiate the control.'
}

$layout = Get-XamlElementByName $xaml 'LayoutRoot'
$photo = Get-XamlElementByName $xaml 'Photo'
$display = Get-XamlElementByName $xaml 'DisplayLabel'
$date = Get-XamlElementByName $xaml 'DateLabel'
$type = Get-XamlElementByName $xaml 'TypeLabel'
$indicator = Get-XamlElementByName $xaml 'CallIndicator'

if ($layout.LocalName -ne 'UserControl') { throw 'LayoutRoot must remain the VisualStateManager host.' }
if ($photo.GetAttribute('Width') -ne '48' -or $photo.GetAttribute('Height') -ne '48') { throw 'The mobile call row avatar must remain 48x48.' }
if ($photo.GetAttribute('IsEnabled') -ne 'False' -or $photo.GetAttribute('IsHitTestVisible') -ne 'False') { throw 'The decorative avatar must not intercept the list item click.' }
if ($display.GetAttribute('FontSize') -ne '16' -or $display.GetAttribute('FontWeight') -ne 'SemiBold') { throw 'Caller name must carry the primary mobile hierarchy.' }
if ($date.GetAttribute('MaxWidth') -ne '104' -or $date.GetAttribute('TextTrimming') -ne 'CharacterEllipsis') { throw 'Date must remain bounded beside a long caller name.' }
if ($type.GetAttribute('TextWrapping') -ne 'Wrap' -or $type.GetAttribute('MaxLines') -ne '2') { throw 'Localized call direction/status must have up to two readable lines.' }
if ($indicator.GetAttribute('IsHitTestVisible') -ne 'False' -or $indicator.GetAttribute('AutomationProperties.AccessibilityView') -ne 'Raw') {
    throw 'The call glyph must remain decorative and must not intercept taps or duplicate screen-reader text.'
}

$states = $xaml.SelectNodes('//*[local-name()="VisualState"]') | ForEach-Object { $_.GetAttribute('Name', $xNamespace) }
if ($states -notcontains 'Missed' -or $states -notcontains 'Default') { throw 'Missed/default call appearance states were removed.' }
Assert-Contains $xaml.OuterXml 'Target="DisplayLabel.Foreground"' 'Missed-call state no longer highlights the caller.'
Assert-Contains $xaml.OuterXml 'Target="TypeLabel.Foreground"' 'Missed-call state no longer highlights the call status.'
Assert-Contains $xaml.OuterXml '{StaticResource AmugramMobileRowMinimum}' 'Call row no longer uses the shared mobile row-height token.'
Assert-Contains $xaml.OuterXml '{StaticResource AmugramMobileSecondaryTextStyle}' 'Call status no longer uses the shared mobile text scale.'
Assert-Contains $tokens 'x:Key="AmugramMobileRowMinimum"' 'Shared mobile row token is not defined.'
Assert-Contains $tokens 'x:Key="AmugramMobileSecondaryTextStyle"' 'Shared mobile secondary-text token is not defined.'

foreach ($name in @('DisplayLabel', 'DateLabel', 'TypeLabel')) {
    Assert-Contains $code "$name.Text =" "UpdateCall no longer refreshes $name when a recycled cell receives new content."
}
Assert-Contains $code 'Photo.Source =' 'UpdateCall no longer refreshes the avatar for a recycled cell.'
Assert-Contains $code 'call.IsFailed ? "Missed" : "Default"' 'UpdateCall no longer refreshes the missed/default state for a recycled cell.'
Assert-Contains $xaml.OuterXml 'Opened="ToolTip_Opened"' 'The full-date tooltip handler was removed.'
Assert-Contains $code 'private void ToolTip_Opened(' 'The XAML tooltip handler no longer has a code-behind implementation.'

Assert-Contains $mainXaml '<cells:CallCell ContextRequested="Call_ContextRequested"' 'Existing CallCell context command hook was removed.'
Assert-Contains $mainXaml 'ItemClick="ListView_ItemClick"' 'Calls list click routing was removed.'
Assert-Contains $mainXaml 'ContainerContentChanging="Calls_ContainerContentChanging"' 'Calls list virtualization/recycling hook was removed.'
Assert-Contains $mainCode 'if (args.InRecycleQueue)' 'Calls cell recycle-queue handling was removed.'
Assert-Contains $mainCode 'content.UpdateCall(ViewModel.ProtoService, call);' 'Calls cell update hook was removed.'

if ($project -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') {
    throw 'The project no longer targets the Lumia/W10M 15063 minimum API contract.'
}
foreach ($unsupported in @('ItemsRepeater', 'NavigationView', 'CornerRadius="{StaticResource', 'ColumnSpacing=', 'RowSpacing=')) {
    if ($xaml.OuterXml.Contains($unsupported)) { throw "CallCell uses a construct outside its lightweight 15063 XAML surface: $unsupported" }
}

Write-Output 'PASS: CallCell XAML parses; caller/date/status, missed state, tooltip, context/click hooks, recycled-cell updates, shared mobile tokens, accessibility and 15063-compatible primitives are retained.'
