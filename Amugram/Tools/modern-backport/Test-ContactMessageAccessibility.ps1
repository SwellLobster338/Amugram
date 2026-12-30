$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/ContactContent.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/ContactContent.xaml.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))

try { [xml]$view = $xamlText }
catch { throw "Contact message XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$photo = $view.SelectSingleNode("//*[@x:Name='Photo']", $ns)
$details = $view.SelectSingleNode("//*[@x:Name='Button']", $ns)

if ($null -eq $photo -or $photo.GetAttribute('Click') -ne 'Photo_Click') {
    throw 'The contact profile picture lost its existing invokable profile action.'
}
if ($null -eq $details -or $details.GetAttribute('AutomationProperties.Name') -ne '{CustomResource ViewDetails}') {
    throw 'The vCard details action lost its localized accessible name.'
}
if ($codeText -notmatch 'AutomationProperties\.SetName\(Photo, Title\.Text\)' -or
    $codeText -notmatch 'Button\.Visibility = string\.IsNullOrEmpty\(contact\.Contact\.Vcard\)') {
    throw 'Contact name binding or vCard visibility behavior changed.'
}

Write-Output 'PASS: shared-contact profile navigation is named from the actual contact; the optional vCard action has a localized accessible name and remains hidden when absent.'
