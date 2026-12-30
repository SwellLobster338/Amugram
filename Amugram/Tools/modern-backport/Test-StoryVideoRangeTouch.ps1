$ErrorActionPreference = 'Stop'

$controlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/VideoRangeSlider.cs'
$control = [IO.File]::ReadAllText((Resolve-Path $controlPath))
$storyPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreateStoryPopup.cs'
$story = [IO.File]::ReadAllText((Resolve-Path $storyPath))
$genericPath = Join-Path $PSScriptRoot '../../Amugram/Themes/Generic.xaml'
$generic = [IO.File]::ReadAllText((Resolve-Path $genericPath))
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$editMediaPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/EditMediaPopup.xaml'
$editMedia = [IO.File]::ReadAllText((Resolve-Path $editMediaPath))

function Assert-True([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Extract-Method([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production method has no body: $signature" }
    $depth = 0
    $index = $open
    while ($index -lt $source.Length) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
        if ($depth -eq 0) { break }
    }
    if ($depth -ne 0) { throw "Production method has unbalanced braces: $signature" }
    return $source.Substring($start, $index - $start)
}

$pointerPressed = Extract-Method $control 'protected override void OnPointerPressed(PointerRoutedEventArgs e)'
$pointerMoved = Extract-Method $control 'protected override void OnPointerMoved(PointerRoutedEventArgs e)'
$pointerReleased = Extract-Method $control 'protected override void OnPointerReleased(PointerRoutedEventArgs e)'
$pointerCanceled = Extract-Method $control 'private void Slider_OnPointerCanceled(object sender, PointerRoutedEventArgs e)'
$captureLost = Extract-Method $control 'private void Slider_OnPointerCaptureLost(object sender, PointerRoutedEventArgs e)'
$calculate = Extract-Method $control 'private void Calculate(double x, bool set)'
$arrange = Extract-Method $control 'private void Arrange()'

Assert-True ($control.Contains('private const double TOUCH_TARGET_WIDTH = 44;')) 'Touch target should remain 44 effective pixels wide.'
Assert-True ($control.Contains('PointerCanceled += Slider_OnPointerCanceled;')) 'Pointer cancellation is not connected.'
Assert-True ($control.Contains('PointerCaptureLost += Slider_OnPointerCaptureLost;')) 'Pointer capture loss is not connected.'
Assert-True ($project.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'The Windows 10 Mobile 15063 compatibility floor changed.'
Assert-True ($generic -match 'x:Name="MinimumThumb"\s+Background="\{TemplateBinding Foreground\}"\s+Width="12"') 'Minimum thumb visual width changed.'
Assert-True ($generic -match 'x:Name="MaximumThumb"\s+Background="\{TemplateBinding Foreground\}"\s+Width="12"') 'Maximum thumb visual width changed.'
Assert-True ($story.Contains('new Amugram.Controls.VideoRangeSlider { Height = 48, MinHeight = 48')) 'Story trim lost its 48px phone touch row.'
Assert-True ($editMedia.Contains('<controls:VideoRangeSlider') -and $editMedia.Contains('x:Name="TrimRange"')) 'The existing edit-media slider caller changed or disappeared.'
Assert-True ($story.Contains('SetName(_trimSlider, LocaleService.Current.GetString("Additional.StoryVideoTrimControlName"))')) 'Story trim accessible name is missing.'
Assert-True ($story.Contains('SetHelpText(_trimSlider, LocaleService.Current.GetString("Additional.StoryVideoTrimControlHelp"))')) 'Story trim accessible help is missing.'
Assert-True ($story.Contains('private const int StoryVideoWidth = 720;') -and $story.Contains('private const int StoryVideoHeight = 1280;')) 'Story video output dimensions changed.'
Assert-True ($story.Contains('private const int StoryTimelineThumbnailCount = 5;')) 'Story timeline thumbnail budget changed.'
Assert-True ($story.Contains('selectionVersion != _mediaSelectionVersion')) 'Story media selection cancellation guard is missing.'
Assert-True ($story.Contains('_trimSlider = new Amugram.Controls.VideoRangeSlider')) 'Story popup no longer uses the audited range slider.'

foreach ($culture in @('en', 'ru')) {
    $resourcePath = Join-Path $PSScriptRoot "../../Amugram/Strings/$culture/Additional.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
    foreach ($key in @('StoryVideoTrimControlName', 'StoryVideoTrimControlHelp')) {
        $entry = @($resources.root.data | Where-Object { $_.name -eq $key })
        Assert-True ($entry.Count -eq 1 -and -not [string]::IsNullOrWhiteSpace($entry[0].value)) "$culture resource is missing or duplicated: $key"
        if ($culture -eq 'ru') { Assert-True ($entry[0].value -match '\p{IsCyrillic}') "Russian resource is not localized: $key" }
    }
}

# Compile the actual pointer handlers and geometry helpers in a small C# 7.3
# mock. No UWP window, file picker, media decoder, account or publish call runs.
$fixture = @'
using System;
namespace Windows.UI.Xaml {
 public struct Thickness {
  public double Left, Top, Right, Bottom;
  public Thickness(double left, double top, double right, double bottom) { Left=left; Top=top; Right=right; Bottom=bottom; }
 }
 public sealed class FrameworkElement {
  public Thickness Margin;
  public double ActualWidth;
 }
}
namespace Windows.UI.Xaml.Input {
 public sealed class Pointer { }
 public sealed class Point { public double X, Y; public Point(double x, double y) { X=x; Y=y; } }
 public sealed class PointerPoint { public Point Position; }
 public sealed class PointerRoutedEventArgs {
  public Pointer Pointer = new Pointer();
  public object OriginalSource;
  public Point Position;
  public PointerPoint GetCurrentPoint(object element) { return new PointerPoint { Position=Position }; }
 }
}
namespace Windows.UI.Xaml.Controls.Primitives {
 using Windows.UI.Xaml.Input;
 public class RangeBase {
  public double ActualWidth;
  public double Minimum, Maximum, Value;
  public int CaptureCount, ReleaseCount;
  protected void CapturePointer(Pointer pointer) { CaptureCount++; }
  protected void ReleasePointerCapture(Pointer pointer) { ReleaseCount++; }
  protected virtual void OnPointerPressed(PointerRoutedEventArgs e) { }
  protected virtual void OnPointerMoved(PointerRoutedEventArgs e) { }
  protected virtual void OnPointerReleased(PointerRoutedEventArgs e) { }
 }
}
namespace VideoRangeTouchProbe {
 using Windows.UI.Xaml;
 using Windows.UI.Xaml.Controls.Primitives;
 using Windows.UI.Xaml.Input;
 public sealed class Slider : RangeBase {
  private bool _pressed;
  private double _delta;
  private double _distance;
  private FrameworkElement _target;
  private double _tempMin=0, _tempMax=1;
  private double _minimum=0, _maximum=1, _value=0.5;
  private double _minLength=0.1, _maxLength=1;
  private const double THICKNESS=12;
  private const double TOUCH_TARGET_WIDTH=44;
  private FrameworkElement BackgroundMinimum, BackgroundMaximum, MiddleThumb1, MinimumThumb, MaximumThumb, MiddleThumb2;
  public event EventHandler<double> MinimumChanged;
  public event EventHandler<double> MaximumChanged;
  public Slider() {
   ActualWidth=240;
   BackgroundMinimum=new FrameworkElement(); BackgroundMaximum=new FrameworkElement();
   MiddleThumb1=new FrameworkElement(); MinimumThumb=new FrameworkElement();
   MaximumThumb=new FrameworkElement(); MiddleThumb2=new FrameworkElement();
   MinimumThumb.ActualWidth=12; MaximumThumb.ActualWidth=12; MiddleThumb2.ActualWidth=12;
   SetRange(0.25, 0.75, 0.5, 0.1, 1);
  }
  public FrameworkElement SourceMin { get { return BackgroundMinimum; } }
  public FrameworkElement SourceMax { get { return BackgroundMaximum; } }
  public FrameworkElement SourceRange { get { return MiddleThumb1; } }
  public FrameworkElement SourceCursor { get { return MiddleThumb2; } }
  public FrameworkElement SourceStart { get { return MinimumThumb; } }
  public FrameworkElement SourceEnd { get { return MaximumThumb; } }
  public bool Pressed { get { return _pressed; } }
  public double Start { get { return _minimum; } }
  public double End { get { return _maximum; } }
  public double Cursor { get { return _value; } }
  public int Captures { get { return CaptureCount; } }
  public int Releases { get { return ReleaseCount; } }
  public string Target {
   get { if (_target==MinimumThumb) return "start"; if (_target==MaximumThumb) return "end"; if (_target==MiddleThumb1) return "range"; if (_target==MiddleThumb2) return "cursor"; return "none"; }
  }
  public void SetRange(double minimum, double maximum, double value, double minimumLength, double maximumLength) {
   _minimum=minimum; _maximum=maximum; _value=value; _minLength=minimumLength; _maxLength=maximumLength; Arrange();
  }
  public void Press(PointerRoutedEventArgs e) { OnPointerPressed(e); }
  public void Move(PointerRoutedEventArgs e) { OnPointerMoved(e); }
  public void Release(PointerRoutedEventArgs e) { OnPointerReleased(e); }
  public void Cancel(PointerRoutedEventArgs e) { Slider_OnPointerCanceled(this, e); }
  public void LoseCapture(PointerRoutedEventArgs e) { Slider_OnPointerCaptureLost(this, e); }
  public void RunArrange() { Arrange(); }
  ARRANGE_METHOD
  POINTER_PRESSED
  POINTER_MOVED
  POINTER_RELEASED
  POINTER_CANCELED
  CAPTURE_LOST
  CALCULATE
 }
 public static class Tests {
  private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
  private static PointerRoutedEventArgs Event(object source, double x) { return new PointerRoutedEventArgs { OriginalSource=source, Position=new Point(x, 20) }; }
  public static void Run() {
   var expanded=new Slider();
   expanded.Press(Event(expanded.SourceMin, 40)); // 20px from the 12px start grip; within the 44px target.
   Check(expanded.Target=="start" && expanded.Captures==1 && expanded.Pressed, "Expanded start hit region did not capture a touch outside the visual grip.");
   expanded.Release(Event(expanded.SourceMin, 40));
   Check(!expanded.Pressed && expanded.Releases==1, "A captured pointer did not release cleanly.");

   var nearestStart=new Slider(); nearestStart.SetRange(0.45, 0.55, 0.55, 0.1, 1);
   nearestStart.Press(Event(nearestStart.SourceRange, 115));
   Check(nearestStart.Target=="start", "Overlapping hit regions did not select the nearest start edge.");
   var nearestEnd=new Slider(); nearestEnd.SetRange(0.45, 0.55, 0.45, 0.1, 1);
   nearestEnd.Press(Event(nearestEnd.SourceRange, 125));
   Check(nearestEnd.Target=="end", "Overlapping hit regions did not select the nearest end edge.");
   var expandedCursor=new Slider(); expandedCursor.SetRange(0.25, 0.75, 0.5, 0.1, 1);
   expandedCursor.Press(Event(expandedCursor.SourceRange, 100));
   Check(expandedCursor.Target=="cursor", "Expanded cover-frame hit region did not select its nearest handle.");

   var exactVisual=new Slider(); exactVisual.SetRange(0.45, 0.55, 0.5, 0.1, 1);
   exactVisual.Press(Event(exactVisual.SourceStart, 125));
   Check(exactVisual.Target=="start", "Direct contact with the visual start grip lost its existing target semantics.");
   var exactCursor=new Slider(); exactCursor.SetRange(0.45, 0.55, 0.5, 0.1, 1);
   exactCursor.Press(Event(exactCursor.SourceCursor, 120));
   Check(exactCursor.Target=="cursor", "The cover-frame handle lost its existing cursor semantics.");
   var tie=new Slider(); tie.SetRange(0.45, 0.55, 0.5, 0.1, 1);
   tie.Press(Event(tie.SourceRange, 111.6));
   Check(tie.Target=="range", "An exact tie on the range surface did not preserve the range-drag gesture.");

   var translated=new Slider(); translated.SetRange(0.25, 0.75, 0.5, 0.1, 1);
   var oldLength=translated.End-translated.Start;
   translated.Press(Event(translated.SourceRange, 90));
   translated.Move(Event(translated.SourceRange, 110));
   Check(translated.Start>0.25 && Math.Abs((translated.End-translated.Start)-oldLength)<0.000001, "Dragging the selected range changed its duration or stopped translating both edges together.");

   var canceled=new Slider(); canceled.Press(Event(canceled.SourceStart, 60));
   canceled.Move(Event(canceled.SourceStart, 110)); var startAtCancel=canceled.Start;
   canceled.Cancel(Event(canceled.SourceStart, 110)); canceled.Move(Event(canceled.SourceStart, 180));
   Check(!canceled.Pressed && canceled.Target=="none" && canceled.Releases==1 && Math.Abs(canceled.Start-startAtCancel)<0.000001, "Pointer cancellation left a live drag or continued changing trim values.");
   var captureLost=new Slider(); captureLost.Press(Event(captureLost.SourceEnd, 180));
   captureLost.Move(Event(captureLost.SourceEnd, 210)); var endAtLoss=captureLost.End;
   captureLost.LoseCapture(Event(captureLost.SourceEnd, 210)); captureLost.Move(Event(captureLost.SourceEnd, 230));
   Check(!captureLost.Pressed && captureLost.Target=="none" && Math.Abs(captureLost.End-endAtLoss)<0.000001, "Capture loss left a live drag or continued changing trim values.");

   var outside=new Slider(); outside.Press(Event(outside.SourceMax, 239));
   Check(!outside.Pressed && outside.Captures==0, "A touch outside all hit regions was captured.");

   var leftBound=new Slider(); leftBound.Press(Event(leftBound.SourceStart, 60));
   leftBound.Move(Event(leftBound.SourceStart, -100));
   Check(leftBound.Start>=0 && leftBound.Start<=leftBound.End-0.1+0.000001, "Start trim crossed its lower or minimum-duration bound.");
   var rightBound=new Slider(); rightBound.Press(Event(rightBound.SourceEnd, 180));
   rightBound.Move(Event(rightBound.SourceEnd, 400));
   Check(rightBound.End<=1 && rightBound.End>=rightBound.Start+0.1-0.000001, "End trim crossed its upper or minimum-duration bound.");
   var crossingStart=new Slider(); crossingStart.Press(Event(crossingStart.SourceStart, 60));
   crossingStart.Move(Event(crossingStart.SourceStart, 230));
   Check(crossingStart.Start<=crossingStart.End-0.1+0.000001, "Start trim crossed the selected end.");
   var crossingEnd=new Slider(); crossingEnd.Press(Event(crossingEnd.SourceEnd, 180));
   crossingEnd.Move(Event(crossingEnd.SourceEnd, 0));
   Check(crossingEnd.End>=crossingEnd.Start+0.1-0.000001, "End trim crossed the selected start.");
  }
 }
}
'@

$fixture = $fixture.Replace('POINTER_PRESSED', $pointerPressed)
$fixture = $fixture.Replace('POINTER_MOVED', $pointerMoved)
$fixture = $fixture.Replace('POINTER_RELEASED', $pointerReleased)
$fixture = $fixture.Replace('POINTER_CANCELED', $pointerCanceled)
$fixture = $fixture.Replace('CAPTURE_LOST', $captureLost)
$fixture = $fixture.Replace('CALCULATE', $calculate)
$fixture = $fixture.Replace('ARRANGE_METHOD', $arrange)
Add-Type -TypeDefinition $fixture -Language CSharp -ErrorAction Stop
[VideoRangeTouchProbe.Tests]::Run()
Write-Output 'PASS: production VideoRangeSlider pointer handlers preserve gestures, select 44px nearest trim/cover targets, release canceled/lost captures, and enforce existing trim bounds.'
