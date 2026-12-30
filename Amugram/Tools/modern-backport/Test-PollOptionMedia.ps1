$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$popupPath = Join-Path $app 'Views/Popups/CreatePollPopup.xaml.cs'
$xamlPath = Join-Path $app 'Views/Popups/CreatePollPopup.xaml'
$tdPath = Join-Path $app 'Common/TdExtensions.cs'
$ruPath = Join-Path $app 'Strings/ru/Additional.resw'
$enPath = Join-Path $app 'Strings/en/Additional.resw'
$ruBasePath = Join-Path $app 'Strings/ru/Resources.resw'
$enBasePath = Join-Path $app 'Strings/en/Resources.resw'

$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$td = [IO.File]::ReadAllText((Resolve-Path $tdPath))

function Assert-Contains([string]$Source, [string]$Value, [string]$Message) {
    if (-not $Source.Contains($Value)) { throw $Message }
}

function Get-CSharpBlock([string]$Source, [string]$Marker) {
    $start = $Source.IndexOf($Marker, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find C# block '$Marker'." }

    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find opening brace for '$Marker'." }

    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($open, $i - $open + 1) }
        }
    }

    throw "Unclosed C# block '$Marker'."
}

Assert-Contains $popup 'new InputPollOption(new FormattedText(x.Text, new List<TextEntity>()), x.Media)' 'Poll answer media is not carried into InputPollOption.'
Assert-Contains $popup 'media?.Delegate?.Invoke(media.InputFile, null) as InputMessagePhoto' 'Selected photos do not use the existing TDLib upload factory.'
Assert-Contains $popup 'new InputPollMediaPhoto(content.Photo)' 'The generated photo is not wrapped as poll option media.'
Assert-Contains $popup 'ApplicationData.Current.TemporaryFolder' 'Picked media is not staged in app-owned storage.'
Assert-Contains $popup 'DecodePixelWidth = 72' 'The poll thumbnail is not bounded for ARM32.'
Assert-Contains $popup 'optionWithoutText != null' 'A photo-only empty answer is not rejected before sending.'
Assert-Contains $popup 'media.SetMedia(null, null)' 'Selected poll media cannot be removed.'
Assert-Contains $td 'inputOptionsOverride ??' 'The legacy poll adapter drops media options.'
Assert-Contains $td 'inputOptions, null, null, isAnonymous' 'The override is not passed into the InputMessagePoll constructor.'
Assert-Contains $xaml 'Click="OptionMedia_Click"' 'The answer row has no photo action.'
Assert-Contains $xaml 'MediaPreview' 'The selected photo preview is not bound in the answer row.'

$videoPicker = Get-CSharpBlock $popup 'private async Task PickPollVideoAsync('
$videoSteps = @(
    'picker.FileTypeFilter.Add(".mp4")',
    'pickerOperation = picker.PickSingleFileAsync()',
    'var selected = await pickerOperation',
    'CopyPollMediaFileAsync(selected)',
    '_messageFactory.CreateVideoAsync(temporaryFile, false, false)',
    'Delegate?.Invoke(media.InputFile, null) as InputMessageVideo',
    'if (content?.Video == null)',
    'ShowUnsupportedPollMediaError(target, refreshOptionsFooter, "Additional.PollOptionUnsupportedVideo")',
    'new InputPollMediaVideo(content.Video)'
)
$lastVideoStep = -1
foreach ($step in $videoSteps) {
    $stepIndex = $videoPicker.IndexOf($step, [StringComparison]::Ordinal)
    if ($stepIndex -lt 0 -or $stepIndex -le $lastVideoStep) {
        throw "The .mp4 poll-option video flow is missing or out of order at '$step'."
    }
    $lastVideoStep = $stepIndex
}
Assert-Contains $videoPicker 'BeginPollMediaSelection(target)' 'Video pickers must get a per-target generation before starting.'
if ([regex]::Matches($videoPicker, 'IsPollMediaSelectionCurrent\(target, generation\)').Count -lt 4) {
    throw 'The video result can become stale while a picker, copy, or upload factory is awaited.'
}
Assert-Contains $videoPicker 'DeleteTemporaryMediaFileAsync(temporaryFile)' 'A null/stale video factory result must remove the temporary copy.'
Assert-Contains $popup 'if (Media is InputPollMediaVideo)' 'Video poll options are not distinguished in the editor UI.'

$quizType = Get-CSharpBlock $popup 'public PollType Type'
Assert-Contains $quizType 'var options = Items.Where(HasOptionText).ToList();' 'Quiz answer indexing does not use the submitted options.'
Assert-Contains $quizType 'var correctOption = options.FindIndex(x => x.IsChecked);' 'The correct answer index is not derived from the submitted option order.'
Assert-Contains $quizType 'correctOption >= 0 ? new[] { correctOption } : new int[0]' 'Quiz creation does not safely handle an unchecked answer.'
Assert-Contains (Get-CSharpBlock $popup 'private void UpdatePrimaryButton()') 'Items.Any(x => x.IsChecked && HasOptionText(x))' 'Quiz creation can enable Save without a checked nonempty answer.'
Assert-Contains (Get-CSharpBlock $popup 'private void ContentDialog_PrimaryButtonClick(') 'args.Cancel = true;' 'A media-only empty poll option is not rejected.'
Assert-Contains (Get-CSharpBlock $popup 'private static bool HasOptionText(') '!string.IsNullOrWhiteSpace(option.Text)' 'Empty option text could change the quiz answer index.'

foreach ($resourcePath in @($ruPath, $enPath)) {
    [xml]$resources = Get-Content -LiteralPath (Resolve-Path $resourcePath)
    foreach ($key in @('PollOptionPhoto', 'PollOptionChangePhoto', 'PollOptionRemovePhoto', 'PollOptionMediaNeedsText', 'PollOptionUnsupportedPhoto', 'PollOptionUnsupportedVideo')) {
        if (-not $resources.root.data.name.Contains($key)) { throw "Missing localized resource $key in $resourcePath" }
    }
}

[xml]$ruAdditional = Get-Content -LiteralPath (Resolve-Path $ruPath)
[xml]$enAdditional = Get-Content -LiteralPath (Resolve-Path $enPath)
$ruVideoError = ($ruAdditional.root.data | Where-Object { $_.name -eq 'PollOptionUnsupportedVideo' }).value
$enVideoError = ($enAdditional.root.data | Where-Object { $_.name -eq 'PollOptionUnsupportedVideo' }).value
if ($ruVideoError -notmatch 'видео.*опроса' -or $enVideoError -notmatch 'video.*poll answer') {
    throw 'The unsupported video result needs localized RU/EN poll-answer error text.'
}

foreach ($resourcePath in @($ruBasePath, $enBasePath)) {
    [xml]$resources = Get-Content -LiteralPath (Resolve-Path $resourcePath)
    $keys = @($resources.root.data | ForEach-Object { $_.name })
    foreach ($key in @('AttachPhoto', 'AttachVideo')) {
        if ($keys -notcontains $key) { throw "Missing localized resource $key in $resourcePath" }
    }
}

[xml]$parsedXaml = Get-Content -LiteralPath (Resolve-Path $xamlPath)
'PASS: poll option photos and .mp4 videos flow through existing upload factories into TDLib poll media; option/quiz validation and correct-answer indexing match submitted options; media can be replaced/removed; RU/EN resources and XAML parse.'
