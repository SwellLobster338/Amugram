$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml.cs'
[xml]$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$ns = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

$topicName = $xaml.SelectSingleNode("//*[local-name()='TextBlock'][@Text='{Binding Name}']", $ns)
$indicatorGroup = $xaml.SelectSingleNode("//*[local-name()='StackPanel'][@Grid.Column='1']/*[local-name()='FontIcon'][@Visibility='{Binding MutedVisibility}']/..", $ns)
$titleRow = $topicName.ParentNode
$pinStatus = $indicatorGroup.SelectSingleNode("./*[local-name()='FontIcon'][@Glyph='{Binding StatusGlyph}']")
$muted = $indicatorGroup.SelectSingleNode("./*[local-name()='FontIcon'][@Visibility='{Binding MutedVisibility}']")
if (-not $topicName -or -not $indicatorGroup -or -not $pinStatus -or -not $muted) {
    throw 'Topic title and both status indicators must share the title row.'
}
if ($titleRow -ne $indicatorGroup.ParentNode -or
    $titleRow.LocalName -ne 'Grid' -or
    $titleRow.GetAttribute('SizeChanged') -ne 'TopicTitleRow_SizeChanged' -or
    $titleRow.SelectSingleNode("./*[local-name()='TextBlock'][@Text='{Binding Name}']") -ne $topicName) {
    throw 'Pin and mute indicators must sit immediately after the topic title in the same row.'
}
$columns = @($titleRow.SelectNodes("./*[local-name()='Grid.ColumnDefinitions']/*[local-name()='ColumnDefinition']"))
if ($columns.Count -ne 2 -or $columns[0].GetAttribute('Width') -ne 'Auto' -or $columns[1].GetAttribute('Width') -ne 'Auto') {
    throw 'Title and indicators must use content-sized columns; a star-width spacer would push icons to the row edge.'
}
if ($topicName.GetAttribute('TextTrimming') -ne 'CharacterEllipsis' -or
    $topicName.GetAttribute('DataContextChanged') -ne 'TopicTitleText_DataContextChanged' -or
    $topicName.GetAttribute('Loaded') -ne 'TopicTitleText_Loaded') {
    throw 'Long topic names must ellipsize within the width left after the indicators.'
}
if ($pinStatus.GetAttribute('Visibility') -ne '{Binding StatusVisibility}' -or
    $muted.GetAttribute('Visibility') -ne '{Binding MutedVisibility}') {
    throw 'Pin and mute icon visibility bindings must remain unchanged.'
}
if ($code -notmatch 'ToggleForumTopicIsPinned\(' -or
    $code -notmatch 'SetForumTopicNotificationSettings\(' -or
    $code -notmatch 'titleRow\.ActualWidth\s*-\s*indicators\.ActualWidth' -or
    $code -notmatch 'titleText\.MaxWidth\s*=\s*available') {
    throw 'Topic pin and notification commands must remain available.'
}

'PASS: forum topic pin and mute indicators render immediately after the title; visibility and command bindings remain intact; XAML parses.'
