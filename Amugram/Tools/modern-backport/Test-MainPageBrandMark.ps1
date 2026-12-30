$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $project 'Views/MainPage.xaml'
$codePath = Join-Path $project 'Views/MainPage.xaml.cs'
$projectPath = Join-Path $project 'Amugram.csproj'
[xml]$xaml = [IO.File]::ReadAllText($xamlPath)
$source = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$projectFile = [IO.File]::ReadAllText($projectPath)

$logoStart = $source.IndexOf('<Grid x:Name="ClientLogo"', [StringComparison]::Ordinal)
$logoEnd = $source.IndexOf('<Grid x:Name="MainHeader"', $logoStart, [StringComparison]::Ordinal)
if ($logoStart -lt 0 -or $logoEnd -lt $logoStart) { throw 'Header landscape image is missing or malformed.' }
$logo = $source.Substring($logoStart, $logoEnd - $logoStart)
if ($logo -notmatch 'Grid\.ColumnSpan="2"' -or $logo -notmatch '<Viewbox Stretch="Fill" Height="16" VerticalAlignment="Bottom">' -or
    $logo -notmatch '<Canvas Width="720" Height="96"' -or
    ([regex]::Matches($logo, '<Path Data="')).Count -lt 5 -or
    $logo -notmatch 'Fill="#FF22C8EB"' -or $logo -notmatch 'Fill="#FF064C9A"' -or
    $logo -notmatch 'C60,80 95,68 145,68' -or
    $logo -notmatch '452,81 C365,71 326,79 224,88') {
    throw 'The layered mountain and river vector must fill the complete app bar width and height.'
}
$titleStart = $source.IndexOf('<TextBlock x:Name="ClientTitle"', [StringComparison]::Ordinal)
$titleEnd = $source.IndexOf('/>', $titleStart, [StringComparison]::Ordinal)
$title = $source.Substring($titleStart, $titleEnd - $titleStart)
if ($titleStart -lt 0 -or $titleEnd -lt $titleStart -or $title -notmatch 'Text="Amugram"') {
    throw 'The Amugram title must remain separate and readable over the full-header panorama.'
}
if ($title -notmatch 'Grid.Row="0" Grid.Column="0"' -or
    $title -notmatch 'Style="\{StaticResource AmugramRootHeaderTitleStyle\}"') {
    throw 'The Amugram title must use the shared root-tab title position and style.'
}
if ($source.Contains('x:Name="CallsHeading"') -or
    $code -notmatch 'ClientTitle\.Text = SelectedRootTab == 2 \? Strings\.Resources\.Calls : "Amugram";') {
    throw 'Calls must reuse the shared root title instead of creating a second independently positioned heading.'
}
$rootTitleStyle = [regex]::Match($source, '<Style x:Key="AmugramRootHeaderTitleStyle".*?</Style>', [Text.RegularExpressions.RegexOptions]::Singleline).Value
if ($rootTitleStyle -notmatch '<Setter Property="FontSize" Value="20"' -or
    $rootTitleStyle -notmatch '<Setter Property="VerticalAlignment" Value="Center"' -or
    $rootTitleStyle -notmatch '<Setter Property="FontWeight" Value="SemiBold"') {
    throw 'All root-tab titles must share the same centered baseline, size, and weight.'
}
$settingsButtonStart = $source.IndexOf('<StackPanel x:Name="SettingsOptions"', [StringComparison]::Ordinal)
$settingsButtonEnd = $source.IndexOf('</StackPanel>', $settingsButtonStart, [StringComparison]::Ordinal)
$settingsButton = $source.Substring($settingsButtonStart, $settingsButtonEnd - $settingsButtonStart)
if ($settingsButton -notmatch 'Width="48" Height="48" MinWidth="48" MinHeight="48"' -or
    $settingsButton -notmatch 'Background="Transparent"' -or
    ([regex]::Matches($settingsButton, '<Ellipse Width="4" Height="4"')).Count -ne 3) {
    throw 'The settings ellipsis must remain clearly visible and have a comfortable touch target.'
}
$contactsOptions = [regex]::Match($source, '<StackPanel x:Name="ContactsOptions".*?</StackPanel>', [Text.RegularExpressions.RegexOptions]::Singleline).Value
$chatMore = [regex]::Match($source, '<Button\s+x:Name="ChatMore".*?</Button>', [Text.RegularExpressions.RegexOptions]::Singleline).Value
if ($contactsOptions -notmatch 'Background="Transparent"' -or
    $contactsOptions -notmatch 'Foreground="\{ThemeResource PageHeaderHighlightBrush\}"' -or
    $contactsOptions -notmatch 'Width="48"' -or $contactsOptions -notmatch 'Height="48"' -or
    $contactsOptions -notmatch 'FontSize="22"') {
    throw 'Contact sorting must remain visible over the mountain artwork with a touch-sized target.'
}
if ($chatMore -notmatch 'Width="48"' -or $chatMore -notmatch 'Height="48"' -or
    $chatMore -notmatch 'MinWidth="48"' -or $chatMore -notmatch 'MinHeight="48"' -or
    $chatMore -notmatch 'Background="Transparent"' -or
    ([regex]::Matches($chatMore, '<Ellipse Width="4" Height="4"')).Count -ne 3) {
    throw 'The chat ellipsis must render three visible dots in a transparent touch-sized button.'
}
if ($projectFile.Contains('AmugramHeaderBanner.png')) {
    throw 'The obsolete raster banner must not be included in the app package.'
}
if ($code -notmatch 'ClientTitle\.Visibility\s*=\s*Visibility\.Visible' -or
    $code -notmatch 'ClientLogo\.Visibility\s*=\s*Visibility\.Visible') {
    throw 'All root tabs must retain the shared title and the lower full-width panorama strip.'
}
$backButtonVisibility = [regex]::Match($code, 'private void UpdateBackButtonVisibility\(\).*?\n\s*\}', [Text.RegularExpressions.RegexOptions]::Singleline).Value
if ($backButtonVisibility -match 'SelectedRootTab\s*!=\s*0' -or
    $backButtonVisibility -notmatch 'FolderPanel\.Visibility\s*==\s*Visibility\.Visible' -or
    $backButtonVisibility -notmatch 'SearchField\.Visibility\s*==\s*Visibility\.Visible') {
    throw 'Back must be hidden on root tabs and shown only for temporary folder/search modes.'
}
'PASS: Lightweight mountain-and-river vectors stay in the lower app-bar band; all root tabs use one legible shared title.'
