$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$xamlPath = Join-Path $projectRoot 'Views/ProfilePage.xaml'
$xamlText = [IO.File]::ReadAllText($xamlPath)
$xaml = [xml]$xamlText
$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Find-ProfileElement([string]$name) {
    $nodes = $xaml.SelectNodes("//*[@x:Name='$name']", $ns)
    if ($nodes.Count -ne 1) {
        throw "Expected one runtime ProfilePage element named $name."
    }

    $nodes[0]
}

$header = Find-ProfileElement 'HeaderPanel'
$identity = Find-ProfileElement 'ProfileIdentity'
$photo = Find-ProfileElement 'Photo'
$title = Find-ProfileElement 'Title'
$titleGrid = Find-ProfileElement 'LabelTitle'
$compactTitle = Find-ProfileElement 'TitleInfo'
$compactSubtitle = Find-ProfileElement 'SubtitleInfo'
$sendMessage = Find-ProfileElement 'SendMessage'
$audio = Find-ProfileElement 'ModernProfileAudio'
$media = Find-ProfileElement 'SharedMedia'
$scroller = Find-ProfileElement 'ScrollingHost'

if ($identity.ParentNode -ne $header -or $photo.ParentNode -ne $identity -or
    $title.ParentNode -ne $titleGrid -or $titleGrid.ParentNode.ParentNode -ne $identity) {
    throw 'The profile identity must keep avatar and bounded text side by side.'
}

$titleColumns = $titleGrid.SelectNodes("./*[local-name()='Grid.ColumnDefinitions']/*")
if ($titleColumns.Count -ne 4 -or $titleColumns[0].GetAttribute('Width') -ne '*' -or
    ($titleColumns | Select-Object -Skip 1 | Where-Object { $_.GetAttribute('Width') -ne 'Auto' })) {
    throw 'The identity title must shrink before the three status badges.'
}

if ($compactTitle.ParentNode -eq $compactSubtitle.ParentNode -or
    (Find-ProfileElement 'EmojiStatusInfo').ParentNode -ne $compactSubtitle.ParentNode -or
    (Find-ProfileElement 'ProfileAccentBadgeInfo').ParentNode -ne $compactSubtitle.ParentNode) {
    throw 'The collapsed header must give the title a full text row.'
}

$padding = $header.GetAttribute('Padding').Split(',')
$textMargin = $titleGrid.ParentNode.GetAttribute('Margin').Split(',')
$textBudget = 320 - [int]$padding[0] - [int]$padding[2] - [int]$photo.GetAttribute('Width') - [int]$textMargin[0]
foreach ($name in @('EmojiStatus', 'ProfileAccentBadge')) {
    $badge = Find-ProfileElement $name
    $textBudget -= [int]$badge.GetAttribute('Width') + [int]$badge.GetAttribute('Margin').Split(',')[0]
}
$verified = Find-ProfileElement 'Verified'
$verifiedGlyph = $verified.SelectSingleNode("./*[local-name()='Path']")
$textBudget -= [int]$verifiedGlyph.GetAttribute('Width') + [int]$verified.GetAttribute('Margin').Split(',')[0]
if ($textBudget -lt 120 -or [int]$photo.GetAttribute('Height') -lt 88 -or $title.GetAttribute('MaxLines') -ne '2') {
    throw 'The 320 DIP portrait layout must reserve avatar and readable two-line title width with all badges visible.'
}

if ($sendMessage.ParentNode -ne $header -or $sendMessage.GetAttribute('Grid.Row') -ne '1' -or
    [int]$sendMessage.GetAttribute('Height') -lt 48 -or
    $null -eq $sendMessage.SelectSingleNode(".//*[@Command='{x:Bind ViewModel.SendMessageCommand}']") -or
    $audio.GetAttribute('Grid.Row') -ne '2' -or [int]$audio.GetAttribute('MinHeight') -lt 48 -or
    $audio.GetAttribute('Click') -ne 'ModernProfile_Click' -or $audio.GetAttribute('Tag') -ne 'profileAudio') {
    throw 'The header must keep the original message and music routes below the identity.'
}

if ($media.GetAttribute('IsEmbedded') -ne 'True' -or $media.ParentNode.ParentNode -ne $scroller -or
    $scroller.GetAttribute('HorizontalScrollMode') -ne 'Disabled') {
    throw 'The existing embedded ProfilePage scroll and Shared Media host must remain active.'
}

$project = [xml][IO.File]::ReadAllText((Join-Path $projectRoot 'Amugram.csproj'))
$page = $project.SelectSingleNode("//*[local-name()='Page'][@Include='Views\ProfilePage.xaml']")
if ($null -eq $page -or $project.SelectSingleNode("//*[local-name()='TargetPlatformMinVersion']").InnerText -ne '10.0.15063.0') {
    throw 'The live ProfilePage must remain in the Windows 10 Mobile 15063 build target.'
}

# The upstream header uses newer UI APIs. Flag common members unavailable on this target.
if ($xamlText -match '(?:\bRowSpacing=|\bColumnSpacing=|\bHorizontalTextAlignment=|Microsoft\.UI\.Xaml)') {
    throw 'The ProfilePage uses a XAML member or namespace unavailable on Mobile 15063.'
}

# Shared coverage validates the full list of existing actions, runtime names and visibility gates.
& (Join-Path $PSScriptRoot 'Test-ProfilePageMobileRedesign.ps1')
Write-Output "PASS: portrait identity, collapsed name row, 48 DIP actions, current media route and 15063 XAML preflight ($textBudget DIP available for the title at 320 DIP width with all badges)."
