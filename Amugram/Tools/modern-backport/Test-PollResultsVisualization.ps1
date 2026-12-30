$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$optionXamlPath = Join-Path $app 'Controls/PollOptionControl.xaml'
$optionCodePath = Join-Path $app 'Controls/PollOptionControl.xaml.cs'
$pollContentPath = Join-Path $app 'Controls/Messages/Content/PollContent.xaml.cs'
$policyPath = Join-Path $app 'Common/PollPresentation.cs'

$optionXaml = [IO.File]::ReadAllText((Resolve-Path $optionXamlPath))
$optionCode = [IO.File]::ReadAllText((Resolve-Path $optionCodePath))
$pollContent = [IO.File]::ReadAllText((Resolve-Path $pollContentPath))
$policy = [IO.File]::ReadAllText((Resolve-Path $policyPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

[xml]$parsedOptionXaml = Get-Content -LiteralPath (Resolve-Path $optionXamlPath)

Require ($optionXaml.Contains('x:Name="OptionLayout"')) 'Poll option grid must expose its result row.'
Require ($optionXaml.Contains('<RowDefinition Height="0"/>')) 'The compact result track must start collapsed until CanSeeResults allows it.'
Require ($optionXaml.Contains('Height="4"') -and $optionXaml.Contains('MinHeight="4"')) 'The vote track must stay four pixels high on Windows 10 Mobile.'
Require ($optionXaml.Contains('IsHitTestVisible="False"')) 'The result visualization must not intercept poll input.'
Require ($optionXaml.Contains('SystemControlBackgroundBaseLowBrush')) 'The vote track must remain legible behind the percentage fill.'

Require ($optionCode.Contains('PollPresentation.ShowResults(poll)')) 'Result visibility must use the shared CanSeeResults policy.'
Require ($optionCode.Contains('Math.Max(0, Math.Min(100, option.VotePercentage))')) 'Vote percentage must be clamped to the TDLib 0–100 range.'
Require ($optionCode.Contains('Votes.Maximum = 100;')) 'The progress track must be expressed as a percentage, not a voter-count ratio.'
Require ($optionCode.Contains('Votes.Value = results ? votePercentage : 0;')) 'A hidden result must never leave a visible vote fill.'
Require ($optionCode.Contains('Votes.Visibility = results ? Visibility.Visible : Visibility.Collapsed;')) 'The progress track must be hidden until results are visible.'
Require ($optionCode.Contains('OptionLayout.RowDefinitions[1].Height = new GridLength(resultRowHeight);')) 'The hidden result row must collapse to avoid wasted vertical space.'
Require ($optionCode.Contains('Zero.Visibility = results && votePercentage == 0 ? Visibility.Visible : Visibility.Collapsed;')) 'A zero-percent option must retain a compact visible mark when results are allowed.'
Require ($optionCode.Contains('AutomationProperties.SetName(this, results') -and $optionCode.Contains('{votePercentage}%')) 'Screen readers must announce vote count and percentage with visible results.'

Require ($policy.Contains('public static bool ShowResults(Poll poll) => poll.CanSeeResults;')) 'CanSeeResults must remain the authority for hidden and closed poll results.'
Require ($policy.Contains('if (poll.OptionOrder != null)')) 'Shuffled options must follow TDLib OptionOrder.'
Require ($policy.Contains('if (seen.Add(i)) result.Add(poll.Options[i]);')) 'Missing/invalid OptionOrder entries must not drop poll choices.'
Require ($pollContent.Contains('PollPresentation.OrderedOptions(poll.Poll)')) 'PollContent must render the safe TDLib option order.'
Require ($pollContent.Contains('button.UpdatePollOption(poll.Poll, orderedOptions[i]);')) 'Each bar must remain paired with its displayed option.'

'PASS: poll options show a four-pixel low-cost vote distribution based on bounded TDLib VotePercentage; CanSeeResults gates both value and layout, zero-vote options remain legible, and TDLib OptionOrder is preserved.'
