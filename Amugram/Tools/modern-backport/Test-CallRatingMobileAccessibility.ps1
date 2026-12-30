$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CallRatingPopup.xaml'
$popupCodePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CallRatingPopup.xaml.cs'
$ratingCodePath = Join-Path $PSScriptRoot '../../Amugram/Controls/RatingBar.cs'
$englishPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Additional.resw'
$russianPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Additional.resw'
$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $xamlPath))
$popupCode = [IO.File]::ReadAllText((Resolve-Path $popupCodePath))
$ratingCode = [IO.File]::ReadAllText((Resolve-Path $ratingCodePath))
$english = [xml][IO.File]::ReadAllText((Resolve-Path $englishPath))
$russian = [xml][IO.File]::ReadAllText((Resolve-Path $russianPath))

function Assert-Contains([string]$text, [string]$expected, [string]$message) {
    if (-not $text.Contains($expected)) { throw $message }
}

$rating = $xaml.SelectSingleNode('//*[local-name()="RatingBar"]')
if ($rating.GetAttribute('FontSize') -ne '32' -or $rating.GetAttribute('Padding') -ne '12' -or
    $rating.GetAttribute('IsTabStop') -ne 'True') {
    throw 'Rating stars no longer have 56px pointer cells or keyboard focus.'
}
if ($rating.GetAttribute('AutomationProperties.Name') -ne '{CustomResource VoipRateCallAlert}' -or
    $rating.GetAttribute('AutomationProperties.HelpText') -ne '{CustomResource Additional.CallRatingKeyboardHint}') {
    throw 'Rating control lost its localized accessible name or keyboard instructions.'
}
$valueLabel = $xaml.SelectSingleNode('//*[local-name()="TextBlock" and @*[local-name()="Name" and namespace-uri()="http://schemas.microsoft.com/winfx/2006/xaml"]="RatingValueLabel"]')
if ($valueLabel.GetAttribute('AutomationProperties.LiveSetting') -ne 'Polite') { throw 'Selected rating is no longer announced as a polite live update.' }
$comment = $xaml.SelectSingleNode('//*[local-name()="TextBox" and @*[local-name()="Name" and namespace-uri()="http://schemas.microsoft.com/winfx/2006/xaml"]="CommentField"]')
if ($comment.GetAttribute('AcceptsReturn') -ne 'True' -or $comment.GetAttribute('TextWrapping') -ne 'Wrap' -or $comment.GetAttribute('MaxHeight') -ne '136') {
    throw 'Call feedback comment is not a bounded multiline mobile input.'
}

Assert-Contains $popupCode 'IsPrimaryButtonEnabled = false;' 'Call rating can be submitted without choosing a score.'
Assert-Contains $popupCode 'IsPrimaryButtonEnabled = e.NewValue >= 1;' 'Primary action is not gated by a valid rating.'
Assert-Contains $popupCode 'RatingValueLabel.Text = ratingText;' 'Selected rating is not reflected in the live label.'
Assert-Contains $ratingCode 'return Math.Max(0, Math.Min(4, index));' 'Pointer selection can escape the five-star range.'
foreach ($key in @('VirtualKey.Left','VirtualKey.Right','VirtualKey.Home','VirtualKey.End')) {
    Assert-Contains $ratingCode $key "Rating keyboard support is missing $key."
}
Assert-Contains $ratingCode 'Value = Math.Max(0, Math.Min(5, newValue));' 'Rating values are not clamped to 0–5.'

foreach ($resources in @($english,$russian)) {
    foreach ($key in @('CallRatingValue','CallRatingKeyboardHint')) {
        if ($resources.SelectSingleNode("/root/data[@name='$key']/value") -eq $null) { throw "Localized call-rating resource $key is missing." }
    }
}

Write-Output 'PASS: call rating has bounded 56px touch cells, keyboard selection, 0–5 clamping, a gated submit action, multiline feedback, live accessibility value, and EN/RU instructions.'
