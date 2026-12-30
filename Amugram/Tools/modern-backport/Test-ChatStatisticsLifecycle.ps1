$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$helperPath = Join-Path $appRoot 'Common/ChatStatisticsRequestPipeline.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Chats/ChatStatisticsViewModel.cs'
$pagePath = Join-Path $appRoot 'Views/Chats/ChatStatisticsPage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Chats/ChatStatisticsPage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
foreach ($path in @($helperPath, $viewModelPath, $pagePath, $pageCodePath, $projectPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing statistics lifecycle source: $path" }
}

$helper = [IO.File]::ReadAllText((Resolve-Path $helperPath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$pageCode = [IO.File]::ReadAllText((Resolve-Path $pageCodePath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))

if (-not $viewModel.Contains('new ChatStatisticsLoadGate()') -or
    -not $viewModel.Contains('ChatStatisticsRequestPipeline.RunAsync<BaseObject, BaseObject>') -or
    -not $viewModel.Contains('_loadGate.TryComplete(lease, () => IsLoading = false)') -or
    -not $viewModel.Contains('_loadGate.Cancel(() => IsLoading = false)') -or
    -not $viewModel.Contains('RecentPostsFailed = true')) {
    throw 'The Amugram statistics view model no longer wires load invalidation, optional recent-post failure, and finally cleanup.'
}
if (-not $page.Contains('Header="{CustomResource RecentPosts}"') -or
    -not $page.Contains('ViewModel.RecentPostsFailed') -or
    -not $page.Contains('Text="{CustomResource RecentPostsLoadFailed}"') -or
    -not $page.Contains('Click="RefreshStatistics_Click"') -or
    -not $project.Contains('<Compile Include="Common\ChatStatisticsRequestPipeline.cs" />')) {
    throw 'The recent-post partial-error/retry UI or helper project inclusion is missing.'
}
$refreshStart = $pageCode.IndexOf('private async void RefreshStatistics_Click', [StringComparison]::Ordinal)
$refreshEnd = $pageCode.IndexOf('private void RecentPost_Click', $refreshStart, [StringComparison]::Ordinal)
if ($refreshStart -lt 0 -or $refreshEnd -le $refreshStart) { throw 'Statistics retry handler could not be located.' }
$refreshHandler = $pageCode.Substring($refreshStart, $refreshEnd - $refreshStart)
if (-not $refreshHandler.Contains('await ViewModel.OnNavigatedToAsync(_chatId, NavigationMode.Refresh, null);') -or
    $refreshHandler.Contains('ViewModel.IsLoading = false')) {
    throw 'The refresh handler must rely on the view-model lease gate and must not overwrite a newer loading state.'
}

$pageDocument = New-Object System.Xml.XmlDocument
$pageDocument.XmlResolver = $null
$pageDocument.Load((Resolve-Path $pagePath))
foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path (Join-Path $appRoot "Strings/$culture") 'Resources.resw'
    $resourceDocument = New-Object System.Xml.XmlDocument
    $resourceDocument.XmlResolver = $null
    $resourceDocument.Load((Resolve-Path $resourcePath))
    $resource = $resourceDocument.SelectSingleNode("/root/data[@name='RecentPostsLoadFailed']/value")
    if ($null -eq $resource -or [string]::IsNullOrWhiteSpace($resource.InnerText)) {
        throw "Missing localized RecentPostsLoadFailed text in $culture resources."
    }
    $duplicate = $resourceDocument.SelectNodes('/root/data') |
        Group-Object { $_.GetAttribute('name') } |
        Where-Object Count -gt 1
    if ($duplicate) { throw "Duplicate resource key '$($duplicate[0].Name)' in $culture Resources.resw." }
}

$testCode = @'
namespace Amugram.Common
{
    public static class ChatStatisticsRequestPipelineTests
    {
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static Task<T> Result<T>(T value) { return Task.FromResult(value); }

        public static async Task RunAsync()
        {
            var successfulGate = new ChatStatisticsLoadGate();
            var successfulLease = successfulGate.Begin();
            var primaryApplied = false;
            var secondaryApplied = false;
            var secondaryFailed = false;
            await ChatStatisticsRequestPipeline.RunAsync<string, string>(
                successfulLease.Token,
                token => Result("statistics"),
                value => value == "statistics",
                value => primaryApplied = true,
                value => true,
                (value, token) => Result("recent posts"),
                value => value == "recent posts",
                value => secondaryApplied = true,
                () => secondaryFailed = true,
                () => successfulGate.IsCurrent(successfulLease));
            var loading = true;
            Require(successfulGate.TryComplete(successfulLease, () => loading = false), "The current successful load could not complete its loading gate.");
            Require(primaryApplied && secondaryApplied && !secondaryFailed && !loading, "The valid primary and secondary responses did not commit and release loading.");
            Require(!successfulGate.IsCurrent(successfulLease) && successfulLease.IsDisposed, "A completed lease remained current or retained its cancellation source.");

            var nullGate = new ChatStatisticsLoadGate();
            var nullLease = nullGate.Begin();
            primaryApplied = false;
            secondaryApplied = false;
            secondaryFailed = false;
            await ChatStatisticsRequestPipeline.RunAsync<string, string>(
                nullLease.Token,
                token => Result("statistics"),
                value => value == "statistics",
                value => primaryApplied = true,
                value => true,
                (value, token) => Result<string>(null),
                value => value != null,
                value => secondaryApplied = true,
                () => secondaryFailed = true,
                () => nullGate.IsCurrent(nullLease));
            Require(nullGate.TryComplete(nullLease, () => loading = false), "Null recent-post results prevented completion.");
            Require(primaryApplied && !secondaryApplied && secondaryFailed && !loading, "A null optional response discarded primary statistics or left loading active.");

            var errorGate = new ChatStatisticsLoadGate();
            var errorLease = errorGate.Begin();
            primaryApplied = false;
            secondaryApplied = false;
            secondaryFailed = false;
            await ChatStatisticsRequestPipeline.RunAsync<string, string>(
                errorLease.Token,
                token => Result("statistics"),
                value => value == "statistics",
                value => primaryApplied = true,
                value => true,
                (value, token) => Task.FromException<string>(new InvalidOperationException("mock optional request failure")),
                value => value != null,
                value => secondaryApplied = true,
                () => secondaryFailed = true,
                () => errorGate.IsCurrent(errorLease));
            errorGate.TryComplete(errorLease, () => loading = false);
            Require(primaryApplied && !secondaryApplied && secondaryFailed && !loading, "A thrown optional request discarded primary statistics or failed to set the partial-error state.");

            var staleGate = new ChatStatisticsLoadGate();
            var staleLease = staleGate.Begin();
            var pendingSecondary = new TaskCompletionSource<string>();
            primaryApplied = false;
            secondaryApplied = false;
            secondaryFailed = false;
            var staleWork = ChatStatisticsRequestPipeline.RunAsync<string, string>(
                staleLease.Token,
                token => Result("old statistics"),
                value => true,
                value => primaryApplied = true,
                value => true,
                (value, token) => pendingSecondary.Task,
                value => true,
                value => secondaryApplied = true,
                () => secondaryFailed = true,
                () => staleGate.IsCurrent(staleLease));
            var activeLease = staleGate.Begin();
            pendingSecondary.SetResult("old recent posts");
            var staleCancellationObserved = false;
            try { await staleWork; }
            catch (OperationCanceledException) { staleCancellationObserved = true; }
            Require(staleCancellationObserved && primaryApplied && !secondaryApplied && !secondaryFailed, "A stale secondary response changed visible state or surfaced an obsolete error.");
            Require(!staleGate.TryComplete(staleLease, () => { }), "A stale lease was allowed to complete the active load.");
            Require(staleGate.IsCurrent(activeLease), "Starting a replacement request invalidated its current lease.");
            staleGate.Cancel();

            var cancelledGate = new ChatStatisticsLoadGate();
            var cancelledLease = cancelledGate.Begin();
            var pendingPrimary = new TaskCompletionSource<string>();
            primaryApplied = false;
            var cancelledWork = ChatStatisticsRequestPipeline.RunAsync<string, string>(
                cancelledLease.Token,
                token => pendingPrimary.Task,
                value => true,
                value => primaryApplied = true,
                value => true,
                (value, token) => Result("recent posts"),
                value => true,
                value => { },
                () => { },
                () => cancelledGate.IsCurrent(cancelledLease));
            var cancelledLoading = true;
            cancelledGate.Cancel(() => cancelledLoading = false);
            pendingPrimary.SetResult("late statistics");
            var observedCancellation = false;
            try { await cancelledWork; }
            catch (OperationCanceledException) { observedCancellation = true; }
            Require(observedCancellation && !primaryApplied && !cancelledLoading, "Navigation cancellation allowed a late primary result to update the page or left loading active.");

            var failedPrimaryGate = new ChatStatisticsLoadGate();
            var failedPrimaryLease = failedPrimaryGate.Begin();
            var failedPrimaryLoading = true;
            var observedFailure = false;
            try
            {
                await ChatStatisticsRequestPipeline.RunAsync<string, string>(
                    failedPrimaryLease.Token,
                    token => Task.FromException<string>(new InvalidOperationException("mock primary failure")),
                    value => true,
                    value => { },
                    value => false,
                    (value, token) => Result("unused"),
                    value => true,
                    value => { },
                    () => { },
                    () => failedPrimaryGate.IsCurrent(failedPrimaryLease));
            }
            catch (InvalidOperationException) { observedFailure = true; }
            failedPrimaryGate.TryComplete(failedPrimaryLease, () => failedPrimaryLoading = false);
            Require(observedFailure && !failedPrimaryLoading, "A required-request error did not propagate to the view-model catch/finally lifecycle.");

            var repeatedGate = new ChatStatisticsLoadGate();
            ChatStatisticsLoadGate.Lease previousLease = null;
            for (var index = 0; index < 1000; index++)
            {
                var nextLease = repeatedGate.Begin();
                if (previousLease != null)
                {
                    Require(previousLease.IsDisposed, "Replacing a load did not dispose its superseded cancellation source.");
                }
                previousLease = nextLease;
            }
            repeatedGate.Cancel();
            Require(previousLease.IsDisposed, "Navigation cancellation did not dispose the active cancellation source.");

            var cancelOrderGate = new ChatStatisticsLoadGate();
            var cancelOrderLease = cancelOrderGate.Begin();
            var cancelLoading = true;
            var cancellationSawReset = false;
            cancelOrderLease.Token.Register(() => cancellationSawReset = !cancelLoading);
            cancelOrderGate.Cancel(() => cancelLoading = false);
            Require(cancellationSawReset && !cancelLoading && cancelOrderLease.IsDisposed, "Navigation cancellation signaled callbacks before resetting state or left its source undisposed.");

            var completionRaceGate = new ChatStatisticsLoadGate();
            var completingLease = completionRaceGate.Begin();
            var callbackEntered = new ManualResetEventSlim(false);
            var releaseCallback = new ManualResetEventSlim(false);
            var raceLoading = true;
            var completing = Task.Run(() => completionRaceGate.TryComplete(completingLease, () =>
            {
                callbackEntered.Set();
                if (!releaseCallback.Wait(5000)) throw new TimeoutException("completion callback timed out");
                raceLoading = false;
            }));
            Require(callbackEntered.Wait(2000), "The current completion callback did not start.");
            var replacementLoad = Task.Run(() => completionRaceGate.Begin());
            var replacementStartedDuringCallback = replacementLoad.Wait(100);
            releaseCallback.Set();
            var replacementLease = await replacementLoad;
            await completing;
            raceLoading = true;
            Require(!replacementStartedDuringCallback && completionRaceGate.IsCurrent(replacementLease) && raceLoading,
                "A new load raced the old completion callback and its loading state was overwritten.");
            completionRaceGate.Cancel();

            var cancelRaceGate = new ChatStatisticsLoadGate();
            var cancellingLease = cancelRaceGate.Begin();
            var loadingAfterCancel = true;
            ChatStatisticsLoadGate.Lease loadStartedDuringCancel = null;
            var cancelCallbackSawNewLease = false;
            cancellingLease.Token.Register(() => cancelCallbackSawNewLease = loadStartedDuringCancel != null && cancelRaceGate.IsCurrent(loadStartedDuringCancel));
            cancelRaceGate.Cancel(() =>
            {
                loadingAfterCancel = false;
                loadStartedDuringCancel = cancelRaceGate.Begin();
                loadingAfterCancel = true;
            });
            Require(loadingAfterCancel && cancelCallbackSawNewLease && cancelRaceGate.IsCurrent(loadStartedDuringCancel),
                "Cancelling an old lease disturbed a replacement started during the state-reset callback.");
            cancelRaceGate.Cancel();

            Console.WriteLine("PASS: production statistics gate and request pipeline cover success, null/error optional fetch, stale request, navigation cancellation, and loading completion.");
        }
    }
}
'@

Add-Type -TypeDefinition ($helper + "`r`n" + $testCode) -Language CSharp
[void][Amugram.Common.ChatStatisticsRequestPipelineTests]::RunAsync().GetAwaiter().GetResult()
