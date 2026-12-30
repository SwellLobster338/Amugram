$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$view = Get-Content (Join-Path $root 'Controls/RichSlideshowView.cs') -Raw
$rich = Get-Content (Join-Path $root 'Controls/Messages/MessageBubble.Rich.cs') -Raw
$instant = Get-Content (Join-Path $root 'Views/InstantPage.xaml.cs') -Raw
$project = Get-Content (Join-Path $root 'Amugram.csproj') -Raw
foreach ($pattern in @(
    'new FlipView\s*\{\s*ItemsSource = items',
    '_flip.SelectionChanged\s*\+=',
    '_flip.SelectedIndex--',
    '_flip.SelectedIndex\+\+',
    '_indicator.Visibility = multiple',
    '_pages\[i\].Fill',
    'IsHitTestVisible = false'
)) {
    if ($view -notmatch $pattern) { throw "Missing slideshow behavior: $pattern" }
}
if ($rich -notmatch 'PageBlockSlideshow slideshow[\s\S]{0,500}new Amugram.Controls.RichSlideshowView\(items\)') { throw 'Rich message slideshow is not using the shared view.' }
if ($instant -notmatch 'ProcessSlideshow\(PageBlockSlideshow block\)[\s\S]{0,3500}new RichSlideshowView\(items\)') { throw 'Instant view slideshow is not using the shared view.' }
if ($project -notmatch 'Compile Include="Controls\\RichSlideshowView.cs"') { throw 'Slideshow view is missing from the project.' }
'PASS: rich and instant view slideshows share swipe navigation, arrows and page indicators.'
