$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
try { [xml]$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath)) }
catch { throw "MainPage XAML is invalid: $_" }

$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$label = $xaml.SelectSingleNode("//*[@x:Name='StoryLabel']", $ns)
$card = if ($null -ne $label) { $label.ParentNode }
if ($null -eq $card -or
    $card.GetAttribute('Tapped') -ne 'StoriesStripCard_Tapped' -or
    $card.GetAttribute('AutomationProperties.Name') -ne '{Binding ElementName=StoryLabel, Path=Text}' -or
    $card.GetAttribute('AutomationProperties.AccessibilityView') -ne 'Control') {
    throw 'Story cards must expose their resolved source title to accessibility while retaining the existing tap route.'
}

if ($null -eq $label -or $label.GetAttribute('IsHitTestVisible') -ne 'False') {
    throw 'The accessible story title must come from the runtime-populated visual label without intercepting touch.'
}

'PASS: story cards expose the runtime chat title to accessibility and preserve the existing touch route.'
