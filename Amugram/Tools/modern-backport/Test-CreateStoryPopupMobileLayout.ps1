$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreateStoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Assert-Contains([string]$text, [string]$reason) {
    if (-not $source.Contains($text)) { throw $reason }
}

function Extract-Method([string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production method has no body: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $source.Length -and $depth -gt 0) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    return $source.Substring($start, $index - $start)
}

# The source uses the real Story popup and its existing editor route. These checks
# lock the mobile composition, accessibility and lifecycle wiring without opening
# the picker, making a TDLib request, or publishing a Story.
Assert-Contains 'Opened += (s, e) => AttachEditorInputPane();' 'Opening the editor does not attach keyboard layout handling.'
Assert-Contains 'Closed += (s, e) => CloseEditor();' 'Closing the editor no longer cleans up its editor lifecycle.'
Assert-Contains 'Closed += (s, e) => DetachEditorInputPane();' 'Closing the editor does not detach keyboard handling.'
Assert-Contains '_editorInputPane.Showing += EditorInputPane_Showing;' 'Keyboard showing is not connected to the editor layout.'
Assert-Contains '_editorInputPane.Hiding += EditorInputPane_Hiding;' 'Keyboard hiding is not connected to the editor layout.'
Assert-Contains 'args.EnsuredFocusedElementInView = true;' 'The editor does not take responsibility for keeping the focused control visible.'
Assert-Contains 'UpdateEditorKeyboardLayout(GetEditorFooterOverlap(args.OccludedRect));' 'Keyboard geometry does not move the editor footer and viewport together.'
Assert-Contains 'TransformToVisual(windowContent)' 'Footer overlap is not measured in the window coordinate space.'
Assert-Contains 'occludedRect.Y' 'Footer overlap does not use the keyboard top edge.'
Assert-Contains 'VerticalScrollBarVisibility = ScrollBarVisibility.Auto' 'Editor tool options cannot scroll vertically on a compact screen.'
Assert-Contains 'HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled' 'The editor tool panel can create a hidden horizontal overflow.'
Assert-Contains '_preview.Width = 288; _preview.Height = 512;' 'The editor preview no longer preserves the 9:16 media ratio.'
Assert-Contains 'publish.MinHeight = 56;' 'The primary story action is below the mobile touch target.'
Assert-Contains 'HorizontalAlignment = HorizontalAlignment.Stretch;' 'The primary story action is not sized for one-handed mobile reach.'
Assert-Contains 'AutomationProperties.SetName(publish, Strings.Resources.Next);' 'The primary story action has no accessible name.'
Assert-Contains 'EnsureEditorTabTouchTargets(content);' 'Newly opened tools do not receive mobile touch sizing.'
Assert-Contains 'glyphButton.MinWidth = 48;' 'Tool action buttons have no 48px minimum width.'
Assert-Contains 'glyphButton.MinHeight = 48;' 'Tool action buttons have no 48px minimum height.'
Assert-Contains 'if (!TryGoBack()) Hide();' 'Back no longer exits the active tool before navigating away.'
Assert-Contains '_postOptions ?? (_postOptions = new Amugram.Views.Desktop.DesktopPostStoryPopup' 'The post-options draft is not retained when returning to the editor.'
if ($source -notmatch 'await CheckPostingAsync\(chat\.Id\);[\s\S]*?var prepared = await PrepareAsync[\s\S]*?Service\.SendAsync\(new PostStory\([\s\S]*?CompletePostStory\(postStory\);\s*Hide\(\);') {
    throw 'The existing eligibility, preparation and final publish sequence changed.'
}

$layoutMethod = Extract-Method 'private void UpdateEditorKeyboardLayout(double overlap)'
$keyboardHarness = @'
using System;
namespace Windows.UI.Xaml {
 public sealed class Thickness {
  public double Left, Top, Right, Bottom;
  public Thickness(double left, double top, double right, double bottom) { Left=left; Top=top; Right=right; Bottom=bottom; }
 }
 public class FrameworkElement { public double ActualHeight; public object RenderTransform; }
 public sealed class Grid : FrameworkElement { public Thickness Margin; }
 public sealed class Border : FrameworkElement { }
 public sealed class TranslateTransform { public double Y; }
}
namespace StoryPopupMobileLayout {
 using Windows.UI.Xaml;
 public sealed class Probe {
  public Grid _editorViewport = new Grid();
  public Border _editorFooter = new Border { ActualHeight = 72 };
  LAYOUT_METHOD
 }
 public static class TestEntry {
  private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
  public static void Run() {
   var view = new Probe();
   view.UpdateEditorKeyboardLayout(184);
   Check(view._editorViewport.Margin.Bottom == 184, "The editor viewport did not reserve the exact region needed to lift the CTA above the keyboard.");
   var moved = view._editorFooter.RenderTransform as TranslateTransform;
   Check(moved != null && moved.Y == -184, "The primary footer was not translated by the keyboard overlap.");
   view.UpdateEditorKeyboardLayout(0);
   Check(view._editorViewport.Margin.Bottom == 0 && view._editorFooter.RenderTransform == null, "Hiding the keyboard did not restore the full canvas and footer position.");
   view.UpdateEditorKeyboardLayout(-40);
   Check(view._editorViewport.Margin.Bottom == 0 && view._editorFooter.RenderTransform == null, "A negative keyboard overlap corrupted the editor layout.");
   view.UpdateEditorKeyboardLayout(double.NaN);
   Check(view._editorViewport.Margin.Bottom == 0 && view._editorFooter.RenderTransform == null, "A NaN keyboard overlap corrupted the editor layout.");
   view.UpdateEditorKeyboardLayout(double.PositiveInfinity);
   Check(view._editorViewport.Margin.Bottom == 0 && view._editorFooter.RenderTransform == null, "An infinite keyboard overlap corrupted the editor layout.");
  }
 }
}
'@
$publicLayoutMethod = $layoutMethod.Replace('private void UpdateEditorKeyboardLayout(', 'public void UpdateEditorKeyboardLayout(')
Add-Type -TypeDefinition $keyboardHarness.Replace('LAYOUT_METHOD', $publicLayoutMethod) -ErrorAction Stop
[StoryPopupMobileLayout.TestEntry]::Run()
Write-Output 'PASS: story editor mobile layout and action wiring; actual production keyboard method preserves the CTA above the keyboard and restores safely.'
