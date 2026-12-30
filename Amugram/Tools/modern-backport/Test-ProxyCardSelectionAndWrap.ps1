#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$page = Get-Content -LiteralPath (Join-Path $root 'Views/Settings/SettingsProxiesPage.xaml') -Raw
[xml]$status = Get-Content -LiteralPath (Join-Path $root 'Controls/ProxyStatusControl.xaml') -Raw
$template = $page.SelectSingleNode("//*[local-name()='ControlTemplate' and @TargetType='ListViewItem']")
if ($null -eq $template -or $null -ne $template.SelectSingleNode(".//*[local-name()='ListViewItemPresenter']")) {
    throw 'Proxy cards must not use the stock square ListViewItem selection chrome.'
}
$presenter = $template.SelectSingleNode(".//*[local-name()='ContentPresenter']")
if ($null -ne $template.SelectSingleNode(".//*[local-name()='Border' or local-name()='VisualState']") -or
    $null -eq $presenter -or $presenter.GetAttribute('ContentTemplate') -ne '{TemplateBinding ContentTemplate}' -or
    $null -eq $page.SelectSingleNode("//*[local-name()='TableListView' and @SelectedItem]") -or
    $null -eq $page.SelectSingleNode("//*[local-name()='Setter' and @Property='UseSystemFocusVisuals' and @Value='False']")) {
    throw 'ListViewItem must retain accessible selection and content without edge or corner chrome.'
}
$label = $status.SelectSingleNode("//*[local-name()='TextBlock' and @*[local-name()='Name']='Label']")
if ($null -eq $label -or $label.GetAttribute('TextWrapping') -ne 'Wrap' -or $label.GetAttribute('TextTrimming') -ne 'None') {
    throw 'Proxy status must wrap instead of truncating.'
}
$proxy = $page.SelectSingleNode("//*[local-name()='ConnectionTemplateSelector.ProxyTemplate']//*[local-name()='ProxyStatusControl']")
if ($null -eq $proxy -or $proxy.ParentNode.LocalName -ne 'StackPanel') {
    throw 'Status must occupy its own row below the title.'
}
$badge = $page.SelectSingleNode("//*[local-name()='ConnectionTemplateSelector.ProxyTemplate']//*[local-name()='Border' and ./*[local-name()='TextBlock' and @Text='{x:Bind TypeLabel}']]")
if ($null -eq $badge -or $badge.GetAttribute('CornerRadius') -ne '2' -or
    $badge.ParentNode.GetAttribute('Grid.Column') -ne '2' -or $badge.ParentNode.GetAttribute('HorizontalAlignment') -ne 'Right') {
    throw 'Transport labels must use a rectangular badge in the trailing card column.'
}
Write-Output 'PASS: proxy cards have no selection chrome, retain ListViewItem selection, and wrap status beside rectangular trailing badges.'
