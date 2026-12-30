$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$xamlPath = Join-Path $projectRoot 'Views/Desktop/DesktopPostStoryPopup.xaml'
$codePath = Join-Path $projectRoot 'Views/Desktop/DesktopPostStoryPopup.xaml.cs'
$projectPath = Join-Path $projectRoot 'Amugram.csproj'
[xml]$xaml = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$project = [xml][IO.File]::ReadAllText($projectPath)
$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Find-Element([string]$name) {
    $item = $xaml.SelectSingleNode("//*[@x:Name='$name']", $ns)
    if (-not $item) { throw "Missing story privacy element: $name" }
    return $item
}

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$scroll = Find-Element 'ScrollingHost'
Require ($scroll.GetAttribute('VerticalScrollBarVisibility') -eq 'Auto' -and
    $scroll.GetAttribute('VerticalScrollMode') -eq 'Auto' -and
    $scroll.GetAttribute('HorizontalScrollMode') -eq 'Disabled' -and
    [int]$scroll.GetAttribute('MaxHeight') -le 420) 'Story options must scroll vertically in a bounded Lumia layout and never pan sideways.'

foreach ($name in @('Everyone', 'Contacts', 'CloseFriends', 'SelectedContacts')) {
    $option = Find-Element $name
    Require ([int]$option.GetAttribute('MinHeight') -ge 48 -and
        $option.GetAttribute('GroupName') -eq 'StoryPrivacy' -and
        $option.GetAttribute('HorizontalContentAlignment') -eq 'Stretch') "Privacy choice $name lost its full-width 48 DIP touch target."
}

foreach ($name in @('EveryoneList', 'ContactsList', 'CloseFriendsList', 'SelectedContactsList')) {
    $link = Find-Element $name
    Require ($link.GetAttribute('Click') -eq 'List_Click' -and
        [int]$link.GetAttribute('MinHeight') -ge 44 -and
        $link.GetAttribute('HorizontalContentAlignment') -eq 'Left') "Audience selector $name lost its existing click route or touch target."
}

foreach ($name in @('AllowScreenshots', 'Keep')) {
    Require ([int](Find-Element $name).GetAttribute('MinHeight') -ge 48) "Story setting $name is too small to toggle reliably."
}
$period = Find-Element 'Period'
Require ([int]$period.GetAttribute('MinHeight') -ge 48 -and
    $period.GetAttribute('SelectionChanged') -eq 'Period_SelectionChanged') 'Story duration lost its touch size or Premium validation route.'

$caption = Find-Element 'CaptionInput'
$emoji = Find-Element 'EmojiButton'
$send = Find-Element 'Send'
Require ($caption.GetAttribute('TextChanged') -eq 'Caption_TextChanged' -and
    [int]$caption.GetAttribute('MinHeight') -ge 48 -and [int]$caption.GetAttribute('MaxHeight') -le 120) 'Story caption must preserve its formatting callback and bounded multiline editor.'
Require ($emoji.GetAttribute('Click') -eq 'Emoji_Click' -and
    [int]$emoji.GetAttribute('MinWidth') -ge 48 -and [int]$emoji.GetAttribute('MinHeight') -ge 48) 'Story emoji action lost its 48 DIP route/target.'
Require ($send.GetAttribute('Click') -eq 'Send_Click' -and
    [int]$send.GetAttribute('MinWidth') -ge 48 -and [int]$send.GetAttribute('MinHeight') -ge 48) 'Story post action lost its 48 DIP route/target.'

foreach ($handler in @('List_Click', 'Caption_TextChanged', 'Period_SelectionChanged', 'Emoji_Click', 'Send_Click')) {
    Require ($code -match ('\b' + [regex]::Escape($handler) + '\s*\(')) "Existing story handler is missing: $handler."
}
Require ($project.SelectSingleNode("//*[local-name()='Page'][@Include='Views\Desktop\DesktopPostStoryPopup.xaml']") -and
    $project.SelectSingleNode("//*[local-name()='TargetPlatformMinVersion']").InnerText -eq '10.0.15063.0') 'The story options view must remain in the ARM32 Mobile 15063 build target.'

Write-Output 'PASS: story privacy/options sheet uses a bounded phone layout, 44–48 DIP targets, its original audience/duration/caption routes and Windows 10 Mobile 15063 XAML.'
