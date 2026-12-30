$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreateStoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Assert-True([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Assert-Contains([string]$text, [string]$value, [string]$message) {
    Assert-True ($text.Contains($value)) $message
}

$signature = 'private void ConfigureEditor(Button publish, TextBox caption, TextBlock fileLabel)'
$start = $source.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) { throw "Production method is missing: $signature" }
$open = $source.IndexOf('{', $start)
if ($open -lt 0) { throw 'ConfigureEditor has no body.' }
$depth = 0
$end = $open
while ($end -lt $source.Length) {
    if ($source[$end] -eq '{') { $depth++ }
    elseif ($source[$end] -eq '}') { $depth-- }
    $end++
    if ($depth -eq 0) { break }
}
if ($depth -ne 0) { throw 'ConfigureEditor has unbalanced braces.' }
$editor = $source.Substring($start, $end - $start)

# The fixed header and Next footer reserve a small, predictable amount of height;
# canvas and all editor controls share the flexible stage on a short phone.
Assert-True ([regex]::Matches($editor, 'root\.RowDefinitions\.Add\(').Count -eq 3) 'Story editor should keep only the fixed header/footer and flexible media stage rows.'
Assert-Contains $editor 'var header = new Grid { Height = 56' 'Touch header height changed.'
Assert-Contains $editor 'Grid.SetRow(viewport, 1)' 'Media stage no longer occupies the flexible middle row.'
Assert-Contains $editor 'Grid.SetRow(footer, 2)' 'Next action no longer remains in the bottom footer.'
Assert-Contains $editor 'publish.Content = Strings.Resources.Next;' 'Next action label/route changed.'
Assert-Contains $editor 'publish.MinHeight = 56;' 'Next action touch height changed.'

# Stage creation order is important: the dock overlays the live canvas and does
# not shrink the 9:16 preview when trimming or a tool sheet is open.
$previewAdded = $editor.IndexOf('viewport.Children.Add(previewSurface)', [StringComparison]::Ordinal)
$dockAdded = $editor.IndexOf('viewport.Children.Add(dockSurface)', [StringComparison]::Ordinal)
Assert-True ($previewAdded -ge 0 -and $dockAdded -gt $previewAdded) 'Editor dock must layer over the media preview.'
Assert-Contains $editor 'dock.Children.Add(toolScroll);' 'Tool sheet is missing from the stage dock.'
Assert-Contains $editor 'dock.Children.Add(_trimPanel);' 'Video trim controls are missing from the stage dock.'
Assert-Contains $editor 'dock.Children.Add(_paintTabs);' 'Photo editor tabs are missing from the stage dock.'
Assert-Contains $editor 'VerticalAlignment = VerticalAlignment.Bottom' 'Editor controls are not anchored to the bottom of the phone stage.'
Assert-Contains $editor 'MaxHeight = 144' 'Open tool panels are no longer bounded on a short screen.'
Assert-Contains $editor 'VerticalScrollBarVisibility = ScrollBarVisibility.Auto' 'Long tool panels cannot scroll in the bounded sheet.'
Assert-True ($editor -notmatch 'Grid\.SetRow\(_paintTabs|Grid\.SetRow\(toolScroll') 'Tool tabs or sheet still reserve a fixed root row.'

Assert-Contains $editor '_preview.Width = 288; _preview.Height = 512' '9:16 editor preview dimensions changed.'
Assert-Contains $editor 'new Viewbox { Child = _preview, Stretch = Stretch.Uniform }' 'Preview no longer fits the available portrait stage without distorting ink coordinates.'
Assert-Contains $editor 'new Windows.Foundation.Rect(0, 0, 288, 512)' 'Preview clipping rectangle changed.'
Assert-Contains $editor 'StoryTimelineThumbnailCount' 'Video timeline thumbnails are no longer generated.'
Assert-Contains $source 'new Amugram.Controls.VideoRangeSlider { Height = 48, MinHeight = 48' 'Timeline range slider touch target changed.'
Assert-Contains $editor 'EnsureEditorTabTouchTargets(_paintTabs)' 'Editor tool tabs lost their 48px touch-target enforcement.'

# Back closes the current editing layer before leaving the editor. Without an
# open layer it keeps the original popup close route, which still raises Closed
# and runs the existing lifecycle cleanup.
Assert-Contains $editor 'Glyph(Symbol.Back, Strings.Resources.Back, (s, e) => { if (!TryGoBack()) Hide(); })' 'Visible Back action does not match the nested editor/back-stack contract.'
Assert-Contains $source 'Closed += (s, e) => CloseEditor();' 'Editor close lifecycle cleanup was disconnected.'
Assert-Contains $source 'if (_publishing || (_postStoryStarted && !_postStorySucceeded)) return;' 'Temporary media cleanup no longer protects a pending TDLib upload.'
Assert-Contains $source 'var result = await Request(new CanPostStory(chatId));' 'Story permission/eligibility check was removed.'
Assert-Contains $source 'await options.ChooseAsync()' 'Confirmation and privacy options step was removed.'
Assert-Contains $source 'await RunEditorActionAsync(CropPhotoAsync);' 'Photo crop route was removed.'
Assert-Contains $source '_trimSlider.MinimumChanged' 'Video trim start route was removed.'
Assert-Contains $source '_trimSlider.MaximumChanged' 'Video trim end route was removed.'
Assert-Contains $source 'new PostStory(' 'Story publication route was removed.'
Assert-Contains $source 'CompletePostStory(postStory);' 'TDLib publish result handling was removed.'

$profilePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryProfilePopup.cs'
$profileSource = [IO.File]::ReadAllText((Resolve-Path $profilePath))
Assert-Contains $profileSource 'new CreateStoryPopup(Service).ShowQueuedAsync()' 'Profile story creation route no longer opens this editor.'
$mainPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$mainSource = [IO.File]::ReadAllText((Resolve-Path $mainPath))
Assert-Contains $mainSource 'new Amugram.Views.Popups.CreateStoryPopup(ViewModel.ProtoService).ShowQueuedAsync(ViewModel.NavigationService)' 'Main-page story creation route no longer opens this editor.'

foreach ($culture in @('en', 'ru')) {
    $resourcePath = Join-Path $PSScriptRoot "../../Amugram/Strings/$culture/Resources.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
    $resource = $resources.SelectSingleNode("//*[local-name()='data' and @name='Back']")
    Assert-True ($resource -ne $null) "Localized Back label is missing for $culture."
}

$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
[xml]$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$minVersion = $project.SelectSingleNode("//*[local-name()='TargetPlatformMinVersion']")
Assert-True ($minVersion -ne $null -and $minVersion.InnerText -eq '10.0.15063.0') 'Story editor target API floor is no longer Windows 10 Mobile 15063.'

Write-Output 'PASS: story editor stage/dock/back layout, creation routes, crop/trim/publish guards, RU/EN Back label, and API 15063 floor.'
