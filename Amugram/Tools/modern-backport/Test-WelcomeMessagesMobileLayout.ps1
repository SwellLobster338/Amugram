$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$popupPath = Join-Path $app 'Views/Popups/WelcomeMessagesPopup.cs'
$ruPath = Join-Path $app 'Strings/ru/Resources.resw'
$enPath = Join-Path $app 'Strings/en/Resources.resw'
foreach ($path in @($popupPath, $ruPath, $enPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Required welcome-message UI file is missing: $path" }
}

$source = [IO.File]::ReadAllText((Resolve-Path $popupPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Read-ResourceMap([string]$path) {
    [xml]$document = Get-Content -LiteralPath $path -Raw
    $result = @{}
    foreach ($entry in $document.root.data) { $result[[string]$entry.name] = [string]$entry.value }
    return ,$result
}

# Compile the exact production width policy in a tiny isolated harness. It does
# not load the app, open a picker, connect to TDLib, or mutate chat data.
$methodMatch = [regex]::Match($source, '(?s)internal\s+static\s+int\s+GetActionColumnCount\s*\(double\s+availableWidth\)\s*\{\s*return\s+availableWidth\s*<\s*240\s*\?\s*1\s*:\s*2\s*;\s*\}')
Require $methodMatch.Success 'The production mobile action-width policy is missing or changed unexpectedly.'
$productionMethod = $methodMatch.Value.Replace('internal static int GetActionColumnCount', 'public static int GetActionColumnCount')
$harness = @'
using System;
namespace WelcomeMessagesMobileLayoutProbe {
    public static class Production {
        METHOD
    }
    public static class TestEntry {
        private static void Check(bool value, string message) {
            if (!value) throw new InvalidOperationException(message);
        }
        public static void Run() {
            Check(Production.GetActionColumnCount(0) == 1, "A not-yet-measured action row must stack safely.");
            Check(Production.GetActionColumnCount(239.9) == 1, "Narrow action rows must stack to avoid clipped touch controls.");
            Check(Production.GetActionColumnCount(240) == 2, "The two-column layout must start at the documented width threshold.");
            Check(Production.GetActionColumnCount(320) == 2, "The 320-unit Lumia phone layout must keep paired actions compact.");
            Check(Production.GetActionColumnCount(720) == 2, "A wider viewport must retain the paired action layout.");
        }
    }
}
'@
Add-Type -TypeDefinition $harness.Replace('METHOD', $productionMethod) -ErrorAction Stop
[WelcomeMessagesMobileLayoutProbe.TestEntry]::Run()

# Validate the actual host and adaptive action grids for the compact phone view.
Require ($source.Contains('if (ScrollViewer != null)') -and $source.Contains('ScrollViewer.VerticalScrollMode = ScrollMode.Auto') -and $source.Contains('ScrollViewer.IsVerticalRailEnabled = true')) 'The message list/editor no longer use the popup host touch scrolling.'
Require ($source.Contains('ScrollViewer.HorizontalScrollMode = ScrollMode.Disabled') -and $source.Contains('ScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled')) 'The mobile popup can scroll sideways instead of wrapping content.'
Require ($source.Contains('CreateActionGrid(_cancelButton, _saveButton)')) 'The editor actions are not placed in the adaptive mobile row.'
Require ($source.Contains('CreateActionGrid(_cancelDeleteButton, _confirmDeleteButton)')) 'The confirmation actions are not placed in the adaptive mobile row.'
Require ($source.Contains('CreateActionGrid(rowActions.ToArray(), new Thickness(0, 6, 0, 0))')) 'Per-message actions are not placed in the adaptive mobile row.'
Require ($source.Contains('grid.SizeChanged +=') -and $source.Contains('ConfigureActionGrid(grid, args.NewSize.Width)')) 'Action rows do not adapt when the phone viewport changes size.'
Require ($source.Contains('if (columns == 1)') -and $source.Contains('var child = (FrameworkElement)grid.Children[index]') -and $source.Contains('Grid.SetRow(child, index / columns)')) 'The narrow-width layout does not stack framework-element action controls into separate rows.'
Require ($source.Contains('MinHeight = 48') -and $source.Contains('AutomationProperties.SetName(button, label)')) 'Action buttons miss the 48-unit touch target or accessible label.'
Require ($source.Contains('AutomationProperties.SetName(removeAttachment, Strings.Resources.Delete)')) 'The attachment-clear icon has no localized screen-reader label.'
Require ($source.Contains('MaxLines = 5') -and $source.Contains('TextWrapping = TextWrapping.Wrap')) 'Message previews do not wrap and stay compact in the mobile list.'

# Back/Escape first hides the touch keyboard, then dismisses the active
# confirmation/editor state, and only then lets the host navigate away.
Require ($source.Contains('KeyDown += OnKeyDown;') -and $source.Contains('e.Key == VirtualKey.Escape && TryGoBack()')) 'Escape is not wired to state-aware Back handling.'
Require ($source.Contains('public override bool TryGoBack()') -and $source.Contains('inputPane.OccludedRect.Height > 0 && inputPane.TryHide()')) 'Back does not first dismiss the visible on-screen keyboard.'
$backStart = $source.IndexOf('public override bool TryGoBack()', [StringComparison]::Ordinal)
$backEnd = $source.IndexOf('private async Task LoadAsync()', $backStart, [StringComparison]::Ordinal)
Require ($backStart -ge 0 -and $backEnd -gt $backStart) 'The popup Back method could not be isolated for state-order review.'
$backMethod = $source.Substring($backStart, $backEnd - $backStart)
Require ($backMethod.IndexOf('inputPane.TryHide()', [StringComparison]::Ordinal) -lt $backMethod.IndexOf('CancelDelete();', [StringComparison]::Ordinal) -and $backMethod.IndexOf('CancelDelete();', [StringComparison]::Ordinal) -lt $backMethod.IndexOf('CancelEditor();', [StringComparison]::Ordinal)) 'Back does not preserve the keyboard → delete-confirmation → editor dismissal order.'
Require ($backMethod.Contains('return false;')) 'Back must still be allowed to leave the popup when no nested state is active.'

# Keep the existing server-side operations, media preparation and preview
# lifecycle checks intact; this script never invokes their event handlers.
foreach ($apiName in @('LoadChatWelcomeMessages', 'AddChatWelcomeMessage', 'EditChatWelcomeMessage', 'DeleteChatWelcomeMessage')) {
    Require ($source.Contains($apiName)) "The existing welcome-message operation $apiName is missing."
}
Require ($source.Contains('if (_isWorking || _deletingId <= 0)')) 'Delete no longer requires an explicit selected confirmation target.'
Require ($source.Contains('_attachmentRow.Visibility = Visibility.Collapsed')) 'Media selection is no longer hidden while editing an existing text message.'
Require ($source.Contains('Service.DownloadFile(file.Id, 16)') -and $source.Contains('_previewImages.Clear()')) 'The current thumbnail download/close lifecycle has changed.'

# All labels continue to use existing resource keys in both shipped languages.
$ru = Read-ResourceMap $ruPath
$en = Read-ResourceMap $enPath
$keys = @([regex]::Matches($source, 'GetString\("(?<key>WelcomeMessages[A-Za-z0-9]+)"\)') | ForEach-Object { $_.Groups['key'].Value } | Sort-Object -Unique)
Require ($keys.Count -gt 0) 'No localized welcome-message labels were found.'
foreach ($key in $keys) {
    Require ($ru.ContainsKey($key) -and -not [string]::IsNullOrWhiteSpace($ru[$key])) "Russian label $key is missing or empty."
    Require ($en.ContainsKey($key) -and -not [string]::IsNullOrWhiteSpace($en[$key])) "English label $key is missing or empty."
}

'PASS: Welcome Messages mobile list/editor layout, adaptive touch actions, keyboard/Back transitions, accessibility labels and RU/EN resources; production width helper executed in an isolated mock harness.'
