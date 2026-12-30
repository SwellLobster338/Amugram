$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$viewModelPath = Join-Path $appRoot 'ViewModels/ProfileViewModel.cs'
$profilePagePath = Join-Path $appRoot 'Views/ProfilePage.xaml.cs'
$selectionPopupPath = Join-Path $appRoot 'Views/Popups/SelectRadioPopup.xaml.cs'
$queuePath = Join-Path $appRoot 'Common/MessageDialogExtensions.cs'
$englishPath = Join-Path $appRoot 'Strings/en/Resources.resw'
$russianPath = Join-Path $appRoot 'Strings/ru/Resources.resw'
foreach ($path in @($viewModelPath, $profilePagePath, $selectionPopupPath, $queuePath, $englishPath, $russianPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Required profile-report file is missing: $path" }
}

$viewModel = [IO.File]::ReadAllText($viewModelPath)
$profilePage = [IO.File]::ReadAllText($profilePagePath)
$selectionPopup = [IO.File]::ReadAllText($selectionPopupPath)
$queueSource = [IO.File]::ReadAllText($queuePath)
$startMarker = '// BEGIN PROFILE REPORT FLOW TESTABLE CONTRACT'
$endMarker = '// END PROFILE REPORT FLOW TESTABLE CONTRACT'
$start = $viewModel.IndexOf($startMarker, [StringComparison]::Ordinal)
$end = $viewModel.IndexOf($endMarker, [StringComparison]::Ordinal)
if ($start -lt 0 -or $end -le $start) { throw 'The production report-flow contract could not be extracted.' }
$start = $viewModel.IndexOf("`n", $start, [StringComparison]::Ordinal) + 1
$flow = $viewModel.Substring($start, $end - $start)

$checks = 0
function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
    $script:checks++
}

# The real profile overflow menu exposes reporting only for chats TDLib marks reportable.
Require ($profilePage.Contains('if (chat.CanBeReported)') -and
    ([regex]::Matches($profilePage, 'flyout\.CreateFlyoutItem\(ViewModel\.ReportCommand, Strings\.Resources\.ReportChat').Count -eq 3)) 'Profile overflow must expose Report for reportable private, basic-group and supergroup chats.'
Require ($profilePage.Contains('userId != ViewModel.CacheService.Options.MyId')) 'The profile menu must not offer reporting the current user.'
Require ($viewModel.Contains('_reportInProgress || chat == null || !chat.CanBeReported')) 'The report command must reject duplicate or non-reportable calls.'
Require ($viewModel.Contains('_chatGeneration == navigation') -and $viewModel.Contains('_reportGeneration == operation')) 'A stale profile/navigation must not continue a pending report flow.'
foreach ($apiType in @('ReportChatResultOptionRequired', 'ReportChatResultTextRequired', 'ReportChatResultOk', 'ReportChatResultMessagesRequired')) {
    Require ($viewModel.Contains("response is $apiType")) "TDLib result '$apiType' is not handled."
}
Require ($viewModel.Contains('new ReportChat(chatId, optionId ?? new byte[0], new long[0], text ?? string.Empty)')) 'The production request must use the TDLib 1.8.67 report protocol and no implicit message IDs.'
Require ($viewModel.Contains('SelectRadioPopup(true, items)') -and $viewModel.Contains('PrimaryButtonText = Strings.Resources.OK') -and $viewModel.Contains('SecondaryButtonText = Strings.Resources.Cancel')) 'A report option must require an explicit choice/confirmation with a cancel path.'
Require ($selectionPopup.Contains('IsPrimaryButtonEnabled = options.Any(item => item.IsChecked)') -and
    $selectionPopup.Contains('IsPrimaryButtonEnabled = true') -and
    $selectionPopup.Contains('_requireSelection && selected == null') -and
    $selectionPopup.Contains(': this(false, options)')) 'The report popup must gate confirmation until selection while retaining default behavior for existing callers.'
Require ($viewModel.Contains('IsPrimaryButtonEnabled = step.IsOptional') -and $viewModel.Contains('!step.IsOptional && string.IsNullOrWhiteSpace(input.Text)') -and
    $viewModel.Contains('MaxLength = 1024')) 'Optional and required report text must follow the server contract.'
Require (([regex]::Matches($viewModel, 'dialog.ShowQueuedAsync\(isCurrent\)').Count -eq 3) -and
    $viewModel -match '(?s)OnNavigatedFromAsync\([^\r\n]+.*?\+\+_reportGeneration;\s*_reportInProgress = false;') 'Choice, text and result dialogs must respect navigation invalidation.'
Require ($viewModel.Contains('ShowProfileReportMessageAsync(Strings.Resources.ErrorOccurred') -and
    $viewModel.Contains('GetString("ReportChatMessagesRequired")')) 'Report errors must be readable, including the message-selection requirement.'
Require (-not $viewModel.Contains('TLInputReportReason') -and -not $viewModel.Contains('LegacyService.ReportPeerAsync')) 'The profile flow still uses a pre-TDLib legacy report API.'
foreach ($resourcePath in @($englishPath, $russianPath)) {
    [xml]$resources = Get-Content -LiteralPath $resourcePath -Raw
    foreach ($key in @('ReportChat', 'ReportChatDescription', 'ReportChatMessagesRequired', 'ReportChatSent', 'ErrorOccurred', 'OK', 'Cancel')) {
        $node = $resources.SelectSingleNode("/root/data[@name='$key']/value")
        Require ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.InnerText)) "The report flow needs localized '$key' in $resourcePath."
    }
}

$harness = @'
namespace Amugram.ViewModels
{
    public static class ProfileReportFlowHarness
    {
        private static int _checks;
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new System.InvalidOperationException(message);
            _checks++;
        }

        private static byte[] Bytes(byte value) { return new byte[] { value }; }

        public static async System.Threading.Tasks.Task<string> RunAsync()
        {
            var requests = new System.Collections.Generic.List<ProfileReportOptionChoice>();
            var requestTexts = new System.Collections.Generic.List<string>();
            var sendCount = 0;
            var completed = await ProfileReportProtocolRunner.RunAsync((optionId, text) =>
            {
                sendCount++;
                requests.Add(new ProfileReportOptionChoice(true, optionId));
                requestTexts.Add(text);
                if (sendCount == 1)
                {
                    return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.OptionsRequired("Reason", new System.Collections.Generic.List<ProfileReportOption> { new ProfileReportOption(Bytes(7), "Spam") }));
                }
                if (sendCount == 2) return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.TextRequired(Bytes(8), false));
                return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.Success());
            },
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(true, step.Options[0].Id)),
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(true, "details")),
            () => true);
            Require(completed.Kind == ProfileReportOutcomeKind.Completed && sendCount == 3, "A confirmed option+text sequence must complete.");
            Require(requests[0].OptionId.Length == 0 && requestTexts[0] == string.Empty, "The first request must only obtain available server options.");
            Require(requests[1].OptionId.Length == 1 && requests[1].OptionId[0] == 7 && requestTexts[1] == string.Empty, "The selected server option must be sent only after confirmation.");
            Require(requests[2].OptionId.Length == 1 && requests[2].OptionId[0] == 8 && requestTexts[2] == "details", "Required text must use TDLib's follow-up option ID.");

            sendCount = 0;
            var cancelledOption = await ProfileReportProtocolRunner.RunAsync((optionId, text) =>
            {
                sendCount++;
                return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.OptionsRequired("Reason", new System.Collections.Generic.List<ProfileReportOption> { new ProfileReportOption(Bytes(1), "Other") }));
            },
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(false, null)),
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(false, null)),
            () => true);
            Require(cancelledOption.Kind == ProfileReportOutcomeKind.Cancelled && sendCount == 1, "Canceling category selection must not submit a report.");

            sendCount = 0;
            var cancelledText = await ProfileReportProtocolRunner.RunAsync((optionId, text) =>
            {
                sendCount++;
                if (sendCount == 1) return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.OptionsRequired("Reason", new System.Collections.Generic.List<ProfileReportOption> { new ProfileReportOption(Bytes(2), "Other") }));
                return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.TextRequired(Bytes(3), false));
            },
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(true, step.Options[0].Id)),
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(false, null)),
            () => true);
            Require(cancelledText.Kind == ProfileReportOutcomeKind.Cancelled && sendCount == 2, "Canceling required text must not submit the final report.");

            sendCount = 0;
            var optionalText = await ProfileReportProtocolRunner.RunAsync((optionId, text) =>
            {
                sendCount++;
                if (sendCount == 1) return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.TextRequired(Bytes(4), true));
                Require(optionId.Length == 1 && optionId[0] == 4 && text == string.Empty, "Optional text may be confirmed as empty.");
                return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.Success());
            },
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(true, Bytes(5))),
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(true, string.Empty)),
            () => true);
            Require(optionalText.Kind == ProfileReportOutcomeKind.Completed && sendCount == 2, "Optional text can be submitted empty after explicit confirmation.");

            sendCount = 0;
            var current = true;
            var stale = await ProfileReportProtocolRunner.RunAsync((optionId, text) =>
            {
                sendCount++;
                return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.OptionsRequired("Reason", new System.Collections.Generic.List<ProfileReportOption> { new ProfileReportOption(Bytes(9), "Spam") }));
            },
            step => { current = false; return System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(true, Bytes(9))); },
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(true, "")),
            () => current);
            Require(stale.Kind == ProfileReportOutcomeKind.Cancelled && sendCount == 1, "A stale page must stop before the next request.");

            sendCount = 0;
            var alreadyStale = await ProfileReportProtocolRunner.RunAsync((optionId, text) =>
            {
                sendCount++;
                return System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.Success());
            },
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(true, Bytes(1))),
            step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(true, "")),
            () => false);
            Require(alreadyStale.Kind == ProfileReportOutcomeKind.Cancelled && sendCount == 0, "An already stale page must not start a report request.");

            var messagesRequired = await ProfileReportProtocolRunner.RunAsync((optionId, text) => System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.SelectMessages()),
                step => System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(true, Bytes(1))),
                step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(true, "")),
                () => true);
            Require(messagesRequired.Kind == ProfileReportOutcomeKind.MessagesRequired, "The unsupported message-selection result must remain distinct from success.");

            var failed = await ProfileReportProtocolRunner.RunAsync((optionId, text) => System.Threading.Tasks.Task.FromResult(ProfileReportFlowStep.Error("denied")),
                step => System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(true, Bytes(1))),
                step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(true, "")),
                () => true);
            Require(failed.Kind == ProfileReportOutcomeKind.Failed && failed.Message == "denied", "TDLib errors must be returned as failures.");

            var thrown = await ProfileReportProtocolRunner.RunAsync((optionId, text) => throw new System.InvalidOperationException("transport"),
                step => System.Threading.Tasks.Task.FromResult(new ProfileReportOptionChoice(true, Bytes(1))),
                step => System.Threading.Tasks.Task.FromResult(new ProfileReportTextChoice(true, "")),
                () => true);
            Require(thrown.Kind == ProfileReportOutcomeKind.Failed && thrown.Message == "InvalidOperationException", "Transport failures must surface a generic error without leaking raw exception text.");

            return "PASS: " + _checks + " runtime report-flow mock assertions.";
        }
    }
}
'@

$prefix = @'
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
'@
Add-Type -TypeDefinition ($prefix + "`r`nnamespace Amugram.ViewModels {`r`n" + $flow + "`r`n}`r`n" + $harness) -CompilerOptions '/langversion:7.3' -ErrorAction Stop
$runtime = [Amugram.ViewModels.ProfileReportFlowHarness]::RunAsync().GetAwaiter().GetResult()
Write-Output "PASS: $checks source/UI/resource assertions; $runtime"

$queueHarness = @'
namespace Windows.UI.Xaml
{
    public sealed class Window
    {
        public static Window Current { get; } = new Window();
        public Window Dispatcher { get { return this; } }
        public bool HasThreadAccess { get { return true; } }
    }
}

namespace Windows.UI.Xaml.Controls
{
    public enum ContentDialogResult { None, Primary }

    public sealed class ContentDialog
    {
        public Func<Task<ContentDialogResult>> OnShow { get; set; }
        public int ShowCount { get; private set; }

        public Task<ContentDialogResult> ShowAsync()
        {
            ShowCount++;
            return OnShow == null ? Task.FromResult(ContentDialogResult.Primary) : OnShow();
        }
    }
}

namespace Amugram.Common
{
    public static class ProfileReportQueueHarness
    {
        public static async Task RunAsync()
        {
            var showing = new TaskCompletionSource<ContentDialogResult>();
            var first = new ContentDialog { OnShow = () => showing.Task };
            var firstResult = first.ShowQueuedAsync();
            bool isCurrent = true;
            var stale = new ContentDialog();
            var staleResult = stale.ShowQueuedAsync(() => isCurrent);
            var next = new ContentDialog();
            var nextResult = next.ShowQueuedAsync();
            var nonQueued = new ContentDialog();
            if (await nonQueued.ShowIfPossibleAsync() != ContentDialogResult.None || nonQueued.ShowCount != 0 ||
                stale.ShowCount != 0 || next.ShowCount != 0)
            {
                throw new InvalidOperationException("Another dialog is already showing.");
            }

            isCurrent = false;
            showing.SetException(new InvalidOperationException("show failed"));
            try
            {
                await firstResult;
                throw new Exception("Show failures must propagate to the original caller.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "show failed")
            {
            }

            if (await staleResult != ContentDialogResult.None || stale.ShowCount != 0)
            {
                throw new InvalidOperationException("A stale prompt opened after release of the queue.");
            }
            if (await nextResult != ContentDialogResult.Primary || next.ShowCount != 1)
            {
                throw new InvalidOperationException("A failed prompt blocked the next dialog.");
            }
            if (await nonQueued.ShowIfPossibleAsync() != ContentDialogResult.Primary || nonQueued.ShowCount != 1)
            {
                throw new InvalidOperationException("The released queue must accept immediate dialogs.");
            }
        }
    }
}
'@
Add-Type -TypeDefinition ($queueSource + "`r`n" + $queueHarness) -CompilerOptions '/langversion:7.3' -ErrorAction Stop
$null = [Amugram.Common.ProfileReportQueueHarness]::RunAsync().GetAwaiter().GetResult()
Write-Output 'PASS: shared UWP dialog queue mock for failures and stale requests.'
Write-Output 'Source/mock only: no Telegram report request or account action was sent.'
