$ErrorActionPreference = 'Stop'

$root = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $root 'Views/ChatView.xaml'
[xml]$xaml = Get-Content -LiteralPath $xamlPath -Raw
$namespaces = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$namespaces.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$button = $xaml.SelectSingleNode("//*[local-name()='GlyphButton' and @Command='{x:Bind ViewModel.RemoveActionBarCommand}']")
if ($null -eq $button) { throw 'The action-bar dismiss GlyphButton or its existing command was removed.' }
if ($button.GetAttribute('AutomationProperties.Name') -ne '{CustomResource Close}') {
    throw 'The action-bar dismiss button must expose a localized Close name to UI Automation.'
}
if ($button.GetAttribute('Glyph') -ne [string][char]0xE10A) {
    throw 'The action-bar dismiss button glyph changed unexpectedly.'
}

$collapse = $xaml.SelectSingleNode("//*[local-name()='GlyphButton' and @x:Name='GroupCallPanelCollapse']", $namespaces)
$primary = $xaml.SelectSingleNode("//*[local-name()='GlyphButton' and @x:Name='GroupCallPanelPrimaryButton']", $namespaces)
$leave = $xaml.SelectSingleNode("//*[local-name()='GlyphButton' and @x:Name='GroupCallPanelLeaveButton']", $namespaces)
if ($null -eq $collapse -or $collapse.GetAttribute('Click') -ne 'GroupCallPanelCollapse_Click' -or
    $collapse.GetAttribute('AutomationProperties.Name') -ne '{CustomResource AccDescrCollapsePanel}') {
    throw 'The group-call collapse button must preserve its click handler and expose a localized name.'
}
if ($null -eq $primary -or $primary.GetAttribute('Click') -ne 'GroupCallPanelPrimary_Click' -or
    $primary.GetAttribute('AutomationProperties.Name') -ne '{Binding Text, ElementName=GroupCallPanelPrimaryLabel}') {
    throw 'The group-call primary button must preserve its action and announce the current localized sibling label.'
}
if ($null -eq $leave -or $leave.GetAttribute('Click') -ne 'GroupCallPanelLeave_Click' -or
    $leave.GetAttribute('AutomationProperties.Name') -ne '{Binding Text, ElementName=GroupCallPanelLeaveLabel}') {
    throw 'The group-call leave button must preserve its action and announce its localized sibling label.'
}

foreach ($locale in 'en','ru') {
    $resourcePath = Join-Path $root "Strings/$locale/Resources.resw"
    [xml]$resources = Get-Content -LiteralPath $resourcePath -Raw
    foreach ($resourceName in 'Close','AccDescrCollapsePanel') {
        $resource = $resources.SelectSingleNode("/root/data[@name='$resourceName']/value")
        if ($null -eq $resource -or [string]::IsNullOrWhiteSpace($resource.InnerText)) {
            throw "The localized $resourceName resource is missing for $locale."
        }
    }
}

'PASS: the action-bar dismiss and three group-call panel buttons preserve their actions and expose localized UI Automation names.'
