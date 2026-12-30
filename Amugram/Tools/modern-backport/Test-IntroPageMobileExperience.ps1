$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$appRoot = Join-Path $repoRoot 'Amugram\Amugram'
$pagePath = Join-Path $appRoot 'Views\IntroPage.xaml'
$pageCodePath = Join-Path $appRoot 'Views\IntroPage.xaml.cs'
$rootNavigationPath = Join-Path $appRoot 'Common\TLRootNavigationService.cs'
$windowContextPath = Join-Path $appRoot 'Common\WindowContext.cs'
$appPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes\AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

function Assert-Condition([bool]$Condition, [string]$Message) {
    if (-not $Condition) {
        throw "FAIL: $Message"
    }
    Write-Output "PASS: $Message"
}

function Read-RequiredFile([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "FAIL: Required source not found: $Path"
    }
    return [System.IO.File]::ReadAllText($Path)
}

$pageText = Read-RequiredFile $pagePath
$pageCode = Read-RequiredFile $pageCodePath
$rootNavigation = Read-RequiredFile $rootNavigationPath
$windowContext = Read-RequiredFile $windowContextPath
$appText = Read-RequiredFile $appPath
$tokensText = Read-RequiredFile $tokensPath

try {
    [xml]$pageXml = $pageText
} catch {
    throw "FAIL: IntroPage XAML is not well-formed XML: $($_.Exception.Message)"
}

$ns = New-Object System.Xml.XmlNamespaceManager($pageXml.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('controls', 'using:Amugram.Controls')

Assert-Condition ($pageXml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.IntroPage') 'Intro page class and XAML stay paired'
Assert-Condition ($null -ne $pageXml.SelectSingleNode('/p:Page/p:Page.Transitions/p:TransitionCollection/p:NavigationThemeTransition', $ns)) 'Existing quiet navigation transition remains in place'

$rootGrid = $pageXml.SelectSingleNode('/p:Page/p:Grid', $ns)
Assert-Condition ($null -ne $rootGrid -and $rootGrid.GetAttribute('Background') -match 'AmugramMobileCanvasBrush') 'Page uses the shared mobile canvas surface'
Assert-Condition (($rootGrid.SelectNodes('p:Grid.RowDefinitions/p:RowDefinition', $ns)).Count -eq 4) 'Composition reserves compact rows for illustration, copy, progress, and action'

$hero = $pageXml.SelectSingleNode('//p:SwapChainPanel[@x:Name="SwapChain"]', $ns)
Assert-Condition ($null -ne $hero -and $hero.GetAttribute('Loaded') -eq 'SwapChain_Loaded' -and $hero.GetAttribute('Unloaded') -eq 'SwapChain_Unloaded') 'Intro animation panel retains its load and cleanup lifecycle'
Assert-Condition ($pageCode -match 'SwapChain_Loaded[\s\S]*?new TLIntroRenderer\(SwapChain') 'Optional intro renderer remains connected to the panel'
$art = $pageXml.SelectSingleNode('//p:Image[@Source="ms-appx:///Assets/Images/BoxArt.png"]', $ns)
Assert-Condition ($null -ne $art -and $art.GetAttribute('AutomationProperties.AccessibilityView') -eq 'Raw') 'Decorative brand art is hidden from the accessibility tree'

$layout = $pageXml.SelectSingleNode('//p:Grid[@x:Name="LayoutRoot"]', $ns)
Assert-Condition ($null -ne $layout -and $layout.GetAttribute('Grid.Row') -eq '1' -and $layout.GetAttribute('HorizontalAlignment') -eq 'Left') 'Animated slide track stays in the flexible content row'
$slides = $layout.SelectNodes('p:Border', $ns)
Assert-Condition ($slides.Count -eq 6) 'All six intro slides remain available'
$expectedSlides = @('Page1Title', 'Page2Title', 'Page3Title', 'Page5Title', 'Page4Title', 'Page6Title')
for ($i = 0; $i -lt $expectedSlides.Count; $i++) {
    $slideTitle = $slides[$i].SelectSingleNode('p:StackPanel/p:TextBlock', $ns)
    Assert-Condition ($null -ne $slideTitle -and $slideTitle.GetAttribute('Text') -eq "{CustomResource $($expectedSlides[$i])}") "Slide $($i + 1) preserves its localized title/order"
    $body = $slides[$i].SelectSingleNode('p:StackPanel/p:TextBlock[2]', $ns)
    Assert-Condition ($null -ne $body -and $body.GetAttribute('common:TextBlockHelper.Markdown') -match ('CustomResource ' + $expectedSlides[$i].Replace('Title', 'Message'))) "Slide $($i + 1) preserves its localized body copy"
    Assert-Condition ($slides[$i].GetAttribute('Style') -match 'AmugramMobileSurfaceCardStyle') "Slide $($i + 1) keeps the shared mobile card composition"
}
Assert-Condition ($pageText -notmatch 'Padding="12,200,12,12"|Opacity="0"') 'Intro copy has no oversized top spacer or invisible legacy header'

$carousel = $pageXml.SelectSingleNode('//p:ListView[@x:Name="Carousel"]', $ns)
Assert-Condition ($null -ne $carousel -and $carousel.GetAttribute('Grid.Row') -eq '2' -and $carousel.GetAttribute('IsHitTestVisible') -eq 'False' -and $carousel.GetAttribute('IsTabStop') -eq 'False') 'Six-step indicator remains visual-only and noninteractive'
Assert-Condition (($carousel.SelectNodes('p:ListViewItem', $ns)).Count -eq 6) 'Progress indicator still matches the six slides'

$previous = $pageXml.SelectSingleNode('//p:Button[@x:Name="BackButton"]', $ns)
$next = $pageXml.SelectSingleNode('//p:Button[@x:Name="NextButton"]', $ns)
$start = $pageXml.SelectSingleNode('//controls:BadgeButton[@x:Name="Start"]', $ns)
Assert-Condition ($null -ne $previous -and $previous.GetAttribute('Click') -eq 'Back_Click' -and $previous.GetAttribute('AutomationProperties.Name') -match 'Back') 'Previous-slide control keeps its handler and localized accessible name'
Assert-Condition ($previous.GetAttribute('MinWidth') -ge 48 -and $previous.GetAttribute('MinHeight') -ge 48) 'Previous-slide control meets the 48-pixel phone touch target'
Assert-Condition ($null -ne $next -and $next.GetAttribute('Click') -eq 'Next_Click' -and $next.GetAttribute('AutomationProperties.Name') -match 'Next') 'Next-slide control keeps its handler and localized accessible name'
Assert-Condition ($next.GetAttribute('MinWidth') -ge 48 -and $next.GetAttribute('MinHeight') -ge 48) 'Next-slide control meets the 48-pixel phone touch target'
Assert-Condition ($null -ne $start -and $start.GetAttribute('Click') -eq 'Start_Click' -and $start.GetAttribute('Content') -match 'StartMessaging') 'Start action keeps its sign-in entry handler and localized label'
Assert-Condition ($start.GetAttribute('AutomationProperties.Name') -match 'StartMessaging' -and $start.GetAttribute('MinHeight') -ge 56) 'Start action is accessible and keeps a comfortable touch target'
Assert-Condition ($pageCode -match 'OnLoaded[\s\S]*?Start\.Focus\(FocusState\.Keyboard\)') 'Initial keyboard focus remains on the primary sign-in action'
Assert-Condition ($pageCode -match 'private void Start_Click[\s\S]*?Frame\.Navigate\(typeof\(SignInPage\)\)') 'Start action still opens the existing sign-in page'
Assert-Condition ($pageCode -match 'private void Back_Click[\s\S]*?Scroll\(-1\)' -and $pageCode -match 'private void Next_Click[\s\S]*?Scroll\(\+1\)') 'Previous and next actions continue to use the established slide state machine'
Assert-Condition ($pageCode -match 'LayoutRoot\.ManipulationStarted \+= LayoutRoot_ManipulationStarted' -and $pageCode -match 'LayoutRoot\.ManipulationDelta \+= LayoutRoot_ManipulationDelta' -and $pageCode -match 'LayoutRoot\.ManipulationCompleted \+= LayoutRoot_ManipulationCompleted') 'Touch swipe navigation remains connected to the slide track'

Assert-Condition ($rootNavigation -match 'AuthorizationStateWaitPhoneNumber[\s\S]*?Navigate\(typeof\(SignInPage\)\)') 'Normal unauthenticated startup routes directly to SignInPage'
Assert-Condition ($rootNavigation -notmatch 'Navigate\(typeof\(IntroPage\)\)' -and $windowContext -notmatch 'Navigate\(typeof\(IntroPage\)\)') 'IntroPage is not currently reached by the regular authorization startup route'
Assert-Condition ($rootNavigation -match 'legacy intro shell') 'Startup source documents why authorization bypasses the legacy intro page'

foreach ($key in @('AmugramMobileCanvasBrush', 'AmugramMobileSurfaceCardStyle', 'AmugramMobileTitleTextStyle', 'AmugramMobileBodyTextStyle')) {
    Assert-Condition ($tokensText -match ('x:Key="' + [regex]::Escape($key) + '"')) "Mobile design token exists: $key"
}
Assert-Condition ($appText -match 'Themes/AmugramMobileTokens\.xaml') 'Application merges the mobile token dictionary used by the intro page'

foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path $appRoot ("Strings\{0}\Resources.resw" -f $culture)
    $resourceText = Read-RequiredFile $resourcePath
    try {
        [xml]$resources = $resourceText
    } catch {
        throw "FAIL: $culture resource file is not well-formed XML: $($_.Exception.Message)"
    }
    foreach ($key in @('Page1Title', 'Page1Message', 'Page2Title', 'Page2Message', 'Page3Title', 'Page3Message', 'Page4Title', 'Page4Message', 'Page5Title', 'Page5Message', 'Page6Title', 'Page6Message', 'StartMessaging', 'Back', 'Next')) {
        $resource = $resources.SelectSingleNode("/root/data[@name='$key']/value")
        Assert-Condition ($null -ne $resource -and -not [string]::IsNullOrWhiteSpace($resource.InnerText)) "$culture resource exists: $key"
    }
}

try {
    [xml]$project = Read-RequiredFile $projectPath
} catch {
    throw "FAIL: Project file is not well-formed XML: $($_.Exception.Message)"
}
$projectNs = New-Object System.Xml.XmlNamespaceManager($project.NameTable)
$projectNs.AddNamespace('msb', 'http://schemas.microsoft.com/developer/msbuild/2003')
$minimumVersion = $project.SelectSingleNode('//msb:TargetPlatformMinVersion', $projectNs)
Assert-Condition ($null -ne $minimumVersion -and $minimumVersion.InnerText -eq '10.0.15063.0') 'Project minimum API remains Windows 10 version 15063 for Lumia 640'
Assert-Condition ($pageText -notmatch 'NavigationView|TabView|AppWindow|WindowChrome') 'Intro page does not introduce desktop-only navigation or window APIs'

Write-Output 'PASS: Intro page mobile source checks complete. Static only; no authentication call, build, install, or account action was performed.'
