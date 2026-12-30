$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreatePollPopup.xaml.cs') -Raw
$x = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreatePollPopup.xaml') -Raw
foreach ($fragment in @('input.Description = PollDescription.GetFormattedText();', 'input.Media = PollMedia.Media;', 'quiz.ExplanationMedia = ExplanationMedia.Media;', '_pendingPollMedia.Add(target);', 'if (_pendingPollMedia.Count > 0)', 'new InputPollMediaAnimation(content.Animation)')) {
 if (!$s.Contains($fragment)) { throw "Missing $fragment" }
}
if (!$x.Contains('x:Name="PollMediaButton"') -or !$x.Contains('x:Name="ExplanationMediaButton"')) { throw 'Missing body media controls' }
$doc = [xml]$x
Write-Output 'PASS: poll body media source contract and XAML'
