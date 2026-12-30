$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$sourcePath = Join-Path $app 'Controls/Messages/Content/PollContent.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Assert([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-CSharpBlock([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find C# member: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed C# block: $signature"
}

$builder = Get-CSharpBlock $source 'internal static string BuildCountryRestrictionMessage('
$stub = @'
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Amugram.Common;
namespace Amugram.Common {
    internal static class Strings {
        internal static class Resources {
            internal static string PollCountryVoteRestricted = "Allowed countries: {0}.";
            internal static string PollCountryVoteRestrictedUnknown = "Country restriction applies.";
        }
    }
}
namespace Amugram.Controls.Messages.Content {
    public class PollCountryRestrictionMessageProbe {
        private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
        public static void Run() {
            var one = PollContent.BuildCountryRestrictionMessage(new[] { "US" });
            Assert(one.Contains(new RegionInfo("US").DisplayName), "Allowed country names must be localized from ISO codes.");
            var many = PollContent.BuildCountryRestrictionMessage(new[] { "US", "ca", "US", "", "bad" });
            Assert(many.Contains(new RegionInfo("US").DisplayName) && many.Contains(new RegionInfo("CA").DisplayName), "Multiple allowed countries must be shown.");
            Assert(many.IndexOf("US", StringComparison.OrdinalIgnoreCase) < 0, "Valid ISO codes should be rendered as country names.");
            Assert(PollContent.BuildCountryRestrictionMessage(null) == "Country restriction applies.", "An empty country list must show a safe generic reason.");
            Assert(PollContent.BuildCountryRestrictionMessage(new[] { "", " " }) == "Country restriction applies.", "Blank country entries must use the generic reason.");
        }
    }
}
'@
$wrapper = @'
namespace Amugram.Controls.Messages.Content {
    internal static class PollContent {
'@ + $builder + @'
    }
}
'@
Add-Type -TypeDefinition ($stub + $wrapper) -CompilerOptions '/langversion:7.3' -ErrorAction Stop
[Amugram.Controls.Messages.Content.PollCountryRestrictionMessageProbe]::Run()

$feedback = Get-CSharpBlock $source 'private async Task<bool> ShowCountryRestrictionFeedbackAsync('
Assert ($feedback.Contains('PollVoteRestrictionReasonCountryRestricted') -and $feedback.Contains('BuildCountryRestrictionMessage(poll.CountryCodes)') -and $feedback.Contains('await MessagePopup.ShowAsync')) 'Country restriction feedback must map the TDLib restriction and show a localized allowed-country message.'
foreach ($signature in @('private async void Option_Click(', 'private async void Submit_Click(')) {
    $handler = Get-CSharpBlock $source $signature
    $feedbackIndex = $handler.IndexOf('await ShowCountryRestrictionFeedbackAsync(poll.Poll)', [StringComparison]::Ordinal)
    $voteIndex = $handler.IndexOf('_message.Delegate.VotePoll(', [StringComparison]::Ordinal)
    Assert ($feedbackIndex -ge 0 -and $voteIndex -gt $feedbackIndex) "$signature must show restriction feedback before sending a vote."
    $blockedBranch = $handler.Substring($feedbackIndex, $voteIndex - $feedbackIndex)
    Assert ($blockedBranch.Contains('return;') -and -not $blockedBranch.Contains('VotePoll(')) "$signature must stop the vote request when TDLib reports a country restriction."
}
Assert ($source.Contains('new RegionInfo(code.Trim()).DisplayName') -and $source.Contains('catch (ArgumentException)')) 'Country names must use platform localization and safely fall back for malformed codes.'

$accessorsPath = Join-Path $app 'Strings/en/Resources.cs'
$accessors = [IO.File]::ReadAllText((Resolve-Path $accessorsPath))
foreach ($key in @('PollCountryVoteRestricted', 'PollCountryVoteRestrictedUnknown')) {
    Assert ($accessors.Contains("public static string $key")) "EN generated resource accessor $key is missing."
}
foreach ($locale in @('en', 'ru')) {
    $reswPath = Join-Path $app "Strings/$locale/Resources.resw"
    $xml = New-Object System.Xml.XmlDocument
    $xml.PreserveWhitespace = $true
    $xml.Load((Resolve-Path $reswPath))
    $keys = @($xml.DocumentElement.SelectNodes('data') | ForEach-Object { $_.GetAttribute('name') })
    foreach ($key in @('PollCountryVoteRestricted', 'PollCountryVoteRestrictedUnknown')) {
        Assert ($keys -contains $key) "$locale resource key $key is missing."
    }
}

$mediaPath = Join-Path $app 'ViewModels/DialogViewModel.Media.cs'
$messagesPath = Join-Path $app 'ViewModels/DialogViewModel.Messages.cs'
$mediaSource = [IO.File]::ReadAllText((Resolve-Path $mediaPath))
$messagesSource = [IO.File]::ReadAllText((Resolve-Path $messagesPath))
Assert ($mediaSource.Contains('SendPollAsync(false, false, _chat?.Type is ChatTypeSupergroup super && super.IsChannel)')) 'Attachment-menu poll creation must pass the channel flag.'
Assert ($messagesSource.Contains('SendPollAsync(requestPoll.ForceQuiz, requestPoll.ForceRegular, _chat?.Type is ChatTypeSupergroup super && super.IsChannel)')) 'Keyboard-button poll creation must pass the channel flag.'

Write-Output 'PASS: TDLib country restriction shows localized allowed countries for both vote paths; both poll creation callers pass channel status.'
