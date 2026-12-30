$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/MainPage.xaml'
$codePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

$script:checks = 0
[xml]$xaml = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$tokens = [IO.File]::ReadAllText($tokensPath)
$project = [IO.File]::ReadAllText($projectPath)
$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

$header = $xaml.SelectSingleNode("//*[local-name()='Grid'][@Loaded='SearchMessagesGroupHeader_Loaded']", $ns)
$button = $header.SelectSingleNode("./*[local-name()='Button'][@Click='SearchMessagesTypeFilterButton_Click']", $ns)
$label = $header.SelectSingleNode("./*[local-name()='TextBlock'][@Text='{Binding Key}']", $ns)
Assert-That ($header -and $button -and $label) 'The message type selector must be a child of the Messages group header beside its label.'
Assert-That ($button.GetAttribute('Grid.Column') -eq '1' -and $label.GetAttribute('Grid.Column') -eq '0') 'The selector must occupy the header action column.'
Assert-That ($xaml.SelectSingleNode("//*[local-name()='Canvas'][@x:Name='SearchMessagesFilterOverlay']", $ns) -eq $null) 'The search selector must not be a floating Canvas overlay.'
Assert-That ($button.GetAttribute('Height') -eq '{StaticResource AmugramMobileTouchPreferred}') 'The selector must use the shared mobile touch height token.'
Assert-That ($button.GetAttribute('MinWidth') -eq '{StaticResource AmugramMobileTouchPreferred}') 'The selector must remain at least 44 DIP wide.'
Assert-That ($button.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileTouchPreferred}') 'The selector must remain at least 44 DIP tall.'
Assert-That ($button.GetAttribute('Background') -eq 'Transparent') 'The selector must blend into the group header without a detached block background.'
Assert-That ($button.GetAttribute('Foreground') -eq '{ThemeResource SystemControlForegroundAccentBrush}') 'The selector must retain readable accent contrast.'
Assert-That ($header.GetAttribute('LayoutUpdated') -eq '') 'The inline selector must not refresh continuously on every header layout pass.'
Assert-That ($tokens -match '<x:Double x:Key="AmugramMobileTouchPreferred">44</x:Double>') 'The shared touch target token must remain 44 DIP.'
$updateStart = $code.IndexOf('private void UpdateSearchMessagesTypeFilterButton()')
$updateEnd = $code.IndexOf('private string GetSearchMessagesTypeLabel(', $updateStart)
$updateMethod = $code.Substring($updateStart, $updateEnd - $updateStart)
Assert-That ($updateMethod -notmatch 'TransformToVisual|Canvas\.Set') 'The selector must not use manually calculated overlay coordinates.'
Assert-That ($code -match [regex]::Escape('AddSearchMessagesTypeMenuItem(options, SearchMessagesChatType.All);') + '[\s\S]*?SearchMessagesTypeMenuItem_Click') 'All/private/group/channel filters and their selection flow must remain connected.'
$handlerMatch = [regex]::Match($code, 'private void SearchMessagesTypeFilterButton_Click\(object sender, RoutedEventArgs e\)(?<body>[\s\S]*?)\n        }')
Assert-That $handlerMatch.Success 'The search type filter click handler must remain implemented.'
Assert-That ($handlerMatch.Groups['body'].Value -match 'button\.TransformToVisual\(root\)') 'The filter menu must remain anchored to the inline header button.'
Assert-That ($handlerMatch.Groups['body'].Value -notmatch 'new\s+FlyoutShowOptions|FlyoutPlacementMode') 'The Lumia 15063 path must not instantiate the Windows 10 version 1809 FlyoutShowOptions API.'
Assert-That ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The minimum Lumia-compatible OS version changed.'
Assert-That ($button.OuterXml -notmatch 'Microsoft\.UI\.Xaml|\bmuxc:|NavigationView|ItemsRepeater|TeachingTip|CornerRadius=') 'The inline target must not introduce newer XAML controls or unsupported properties.'

Write-Output "PASS: $script:checks inline search filter placement, 44-DIP touch target, menu routing and Windows 10 Mobile 15063 compatibility. Source check only; no TDLib requests or account mutations were made."
