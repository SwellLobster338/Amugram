$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$popupPath = Join-Path $app 'Views/Popups/CreatePollPopup.xaml.cs'
$xamlPath = Join-Path $app 'Views/Popups/CreatePollPopup.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'
$tdRoot = Join-Path $PSScriptRoot '../../../../TDLib-1.8.67'
$schemaPath = Join-Path $tdRoot 'td/generate/scheme/td_api.tl'
$nativeContentPath = Join-Path $tdRoot 'td/telegram/MessageContent.cpp'
$nativeTypesPath = Join-Path $tdRoot 'td/telegram/MessageContentType.cpp'
$factoryPath = Join-Path $app 'Services/Factories/MessageFactory.cs'

$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$schema = [IO.File]::ReadAllText((Resolve-Path $schemaPath))
$nativeContent = [IO.File]::ReadAllText((Resolve-Path $nativeContentPath))
$nativeTypes = [IO.File]::ReadAllText((Resolve-Path $nativeTypesPath))
$factory = [IO.File]::ReadAllText((Resolve-Path $factoryPath))

function Require([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function Get-CSharpMember([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find C# member: $Signature" }
    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for C# member: $Signature" }
    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed C# member: $Signature"
}

$menu = Get-CSharpMember $popup 'private void ShowPollMediaMenu('
$animation = Get-CSharpMember $popup 'private async Task PickPollAnimationAsync('
$mediaIcon = Get-CSharpMember $popup 'public Symbol MediaIcon'
$viewModelConstructor = Get-CSharpMember $popup 'public PollOptionViewModel('
$factoryMethod = Get-CSharpMember $factory 'public async Task<InputMessageFactory> CreateVideoAsync('

Require ($project -match '<LangVersion>7\.3</LangVersion>' -and $project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The app must stay on C# 7.3 and Windows 10 Mobile 15063.'
Require ($schema.Contains('inputPollOption text:formattedText media:InputPollMedia = InputPollOption;')) 'TDLib 1.8.67 InputPollOption no longer carries InputPollMedia.'
Require ($schema.Contains('inputPollMediaAnimation animation:inputAnimation = InputPollMedia;')) 'TDLib 1.8.67 does not expose animation media for poll options.'
Require ($schema.Contains('inputPollMediaVideo video:inputVideo = InputPollMedia;')) 'TDLib 1.8.67 video poll media API is missing.'
Require ($nativeContent.Contains('case td_api::inputPollMediaAnimation::ID:') -and $nativeContent.Contains('make_object<td_api::inputMessageAnimation>(std::move(content->animation_), nullptr')) 'TDLib native implementation does not convert poll-option animation into a captionless animation message.'
Require ($nativeTypes.Contains('bool is_allowed_poll_option_content') -and $nativeTypes -match 'is_allowed_poll_option_content[\s\S]{0,800}case MessageContentType::Animation:[\s\S]{0,260}return true;') 'TDLib native poll-option validation does not permit animations.'
Require ($factoryMethod.Contains('else if (animated && ttl == 0)') -and $factoryMethod.Contains('new InputMessageAnimation(new InputAnimation(')) 'The existing factory cannot produce InputMessageAnimation from an MP4 animation source.'

Require ($menu.Contains('if (refreshOptionsFooter)') -and $menu.Contains('Text = Strings.Resources.AttachGif') -and $menu.Contains('PickPollAnimationAsync(media)')) 'The animation action must be shown only for answer options, not the existing poll body media controls.'
Require ($popup.Contains('new InputPollOption(new FormattedText(x.Text, new List<TextEntity>()), x.Media)')) 'Selected option media is no longer carried into the TDLib InputPollOption.'
Require ($animation.Contains('picker.FileTypeFilter.Add(".mp4")') -and $animation.Contains('PickerLocationId.VideosLibrary')) 'Animation selection must use the supported MP4 video picker.'
$steps = @(
    'BeginPollMediaSelection(target)',
    'TrackPollMediaPickerOperation(target, generation, pickerOperation)',
    'var selected = await pickerOperation',
    'CopyPollMediaFileAsync(selected)',
    '_messageFactory.CreateVideoAsync(temporaryFile, true, false)',
    'Delegate?.Invoke(media.InputFile, null) as InputMessageAnimation',
    'if (content?.Animation == null)',
    'new InputPollMediaAnimation(content.Animation)',
    'TrackPollMediaFile(target, temporaryFile)',
    'DeleteTemporaryMediaFileAsync(temporaryFile)'
)
$last = -1
foreach ($step in $steps) {
    $index = $animation.IndexOf($step, [StringComparison]::Ordinal)
    Require ($index -gt $last) "Poll-option animation flow is missing or out of order at '$step'."
    $last = $index
}
Require ([regex]::Matches($animation, 'IsPollMediaSelectionCurrent\(target, generation\)').Count -ge 5) 'Picker, copy and animation-factory awaits need generation/closed checks.'
Require ($animation.Contains('finally') -and $animation.Contains('if (!retained && temporaryFile != null)')) 'Canceled or stale animation picks must delete the app-owned temporary file.'
Require ($animation -notmatch 'SetBodyMediaError|ClearBodyMediaError') 'The animation change must not alter poll-question/explanation media flows.'
Require ($popup.Contains('Strings.Resources.AttachGif') -and $mediaIcon.Contains('InputPollMediaAnimation') -and $mediaIcon.Contains('Symbol.Play')) 'Animation option must have a localized accessible label and an animation-specific fallback glyph.'
Require ($viewModelConstructor.Contains('bool supportsAnimation = false') -and $popup.Contains('_supportsAnimation ? " / " + Strings.Resources.AttachGif')) 'Only answer-option controls may advertise animation; poll description and quiz explanation media remain photo/video only.'
Require ($popup.Contains('new PollOptionViewModel(forceQuiz, false, option => Remove_Click(option), true)') -and $popup.Contains('new PollOptionViewModel(Quiz.IsOn, true, option => Remove_Click(option), true)')) 'Initial and newly added answer options must expose animation authoring.'
Require ($xaml.Contains('Click="OptionMedia_Click"')) 'The poll answer media affordance was removed.'
[xml]$parsedXaml = Get-Content -LiteralPath (Resolve-Path $xamlPath)

'PASS: TDLib 1.8.67 schema and native validation accept captionless animation poll options; editor uses MP4 animation factory with generation/close/temp-file guards, leaving poll-body flow untouched.'
