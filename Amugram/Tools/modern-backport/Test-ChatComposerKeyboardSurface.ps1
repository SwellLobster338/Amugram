$ErrorActionPreference = 'Stop'
$projectRoot = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $projectRoot 'Views/ChatView.xaml'
$codePath = Join-Path $projectRoot 'Views/ChatView.xaml.cs'
$stylesPath = Join-Path $projectRoot 'Common/CommonStyles.xaml'
$genericPath = Join-Path $projectRoot 'Themes/Generic.xaml'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$styles = [IO.File]::ReadAllText((Resolve-Path $stylesPath))
$generic = [IO.File]::ReadAllText((Resolve-Path $genericPath))
[xml]$xamlText | Out-Null
[xml]$styles | Out-Null
[xml]$generic | Out-Null

foreach ($needle in @('Background="Transparent"', 'BorderBrush="Transparent"', 'BorderThickness="0"')) {
    if (-not $xamlText.Contains($needle)) { throw "Composer control surface missing: $needle" }
}
if ($xamlText -notmatch 'x:Name="TextRoot"[\s\S]{0,180}Background="Transparent"') { throw 'Outer composer layer must not show through at the capsule edge.' }
if ($xamlText.Contains('x:Name="ComposerInputSurface"')) {
    throw 'The opaque rounded composer surface must not overlay the chat wallpaper.'
}
if ($xamlText -notmatch 'x:Name="TextRoot"[\s\S]{0,260}MinHeight="\{StaticResource TelegramToolBarHeight\}"') {
    throw 'The composer minimum height must match the existing 48 px toolbar target.'
}
if ($xamlText -notmatch 'x:Name="ComposerWaveBackdrop"[\s\S]{0,220}Height="\{StaticResource TelegramToolBarHeight\}"') {
    throw 'Composer wave backdrop must follow the reduced composer height.'
}
if ($xamlText -notmatch 'x:Name="TextField"[\s\S]{0,1800}MinHeight="\{StaticResource TelegramToolBarHeight\}"') {
    throw 'Message field minimum height must match the existing toolbar target.'
}
foreach ($needle in @('KeyboardPlaceholder.Height = new GridLength(args.OccludedRect.Height)', 'new GridLength(pane.OccludedRect.Height)', 'new GridLength(height)', 'KeyboardPlaceholder.Height = new GridLength(1, GridUnitType.Auto)')) {
    if (-not $code.Contains($needle)) { throw "Missing keyboard inset handling: $needle" }
}
if ($code.Contains('GetKeyboardLayoutSpacer') -or $code.Contains('OccludedRect.Height - 48')) { throw 'Keyboard occlusion must not be reduced; keep composer controls outside the keyboard.' }
$inlineStyleStart = $styles.IndexOf('<Style x:Key="ReplyInlineMarkupButtonStyle"')
$keyboardStyleStart = $styles.IndexOf('<Style x:Key="ReplyKeyboardMarkupButtonStyle"')
if ($inlineStyleStart -lt 0 -or $keyboardStyleStart -le $inlineStyleStart) { throw 'Reply markup button styles are missing or out of order.' }
$inlineStyle = $styles.Substring($inlineStyleStart, $keyboardStyleStart - $inlineStyleStart)
$keyboardStyle = $styles.Substring($keyboardStyleStart, $styles.IndexOf('</Style>', $keyboardStyleStart) + '</Style>'.Length - $keyboardStyleStart)
$chatBottomStyleStart = $generic.IndexOf('<Style TargetType="chats:ChatBottomButton">')
$chatBottomStyleEnd = $generic.IndexOf('</Style>', $chatBottomStyleStart) + '</Style>'.Length
if ($chatBottomStyleStart -lt 0 -or $chatBottomStyleEnd -le $chatBottomStyleStart) { throw 'Channel footer button template is missing.' }
$chatBottomStyle = $generic.Substring($chatBottomStyleStart, $chatBottomStyleEnd - $chatBottomStyleStart)
if ([regex]::Matches($chatBottomStyle, '<Path Data=').Count -ne 3) { throw 'The channel footer action must keep the three composer wave layers.' }
if ($inlineStyle.Contains('<Path Data=') -or $keyboardStyle.Contains('<Path Data=')) { throw 'Inline and reply keyboard buttons must remain solid without wave layers.' }
foreach ($name in @('TextField', 'ButtonAttach', 'ButtonsPanel', 'btnVoiceMessage', 'btnSendMessage', 'btnEdit')) {
    if ($xamlText -notmatch ('x:Name="' + [regex]::Escape($name) + '"')) { throw "Composer control missing from keyboard-visible layout: $name" }
}
'PASS: composer has no opaque rounded overlay, wave and keyboard inset remain, XAML parses.'
