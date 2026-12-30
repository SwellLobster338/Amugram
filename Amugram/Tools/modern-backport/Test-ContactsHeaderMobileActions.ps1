$ErrorActionPreference = 'Stop'

$viewPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$viewText = [IO.File]::ReadAllText((Resolve-Path $viewPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

try { [xml]$view = $viewText }
catch { throw "MainPage XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$list = $view.SelectSingleNode("//*[@x:Name='UsersListView' and local-name()='ListView']", $ns)
Require ($null -ne $list) 'The live contacts list is missing.'
$header = $list.SelectSingleNode('./*[local-name()="ListView.Header"]/*[local-name()="StackPanel"]')
Require ($null -ne $header) 'Contacts list header structure changed.'
$actions = @($header.ChildNodes | Where-Object { $_.NodeType -eq [Xml.XmlNodeType]::Element -and $_.LocalName -eq 'BadgeButton' })
Require ($actions.Count -eq 1) 'The contacts header must expose only the supported create-contact action.'

$expected = @(
    @{ Resource = 'CreateNewContact'; Handler = 'NewContact_Click'; Glyph = [char]0xE8FA }
)
for ($i = 0; $i -lt $expected.Count; $i++) {
    $action = $actions[$i]
    $contract = $expected[$i]
    Require ($action.GetAttribute('Content') -eq "{CustomResource $($contract.Resource)}") "Action $i lost its localized label."
    Require ($action.GetAttribute('AutomationProperties.Name') -eq "{CustomResource $($contract.Resource)}") "Action $i lost its accessible localized name."
    Require ($action.GetAttribute('Click') -eq $contract.Handler) "Action $i no longer uses the existing handler."
    Require ($action.GetAttribute('Glyph') -eq $contract.Glyph) "Action $i icon changed unexpectedly."
    Require ($action.GetAttribute('Style') -eq '{StaticResource GlyphBadgeButtonStyle}') "Action $i lost the existing glyph row style."
    Require ([double]$action.GetAttribute('MinHeight') -ge 48) "Action $i no longer meets the minimum phone touch target."
}

$sortHeader = $header.SelectSingleNode('./*[local-name()="Border"]')
Require ($null -ne $sortHeader -and $sortHeader.GetAttribute('MinHeight') -eq '40') 'The sort-mode section is missing its compact mobile header surface.'
Require ($sortHeader.GetAttribute('Background') -eq '{StaticResource AmugramMobileSurfaceBrush}' -and
    $sortHeader.GetAttribute('BorderBrush') -eq '{StaticResource AmugramMobileSeparatorBrush}' -and
    $sortHeader.GetAttribute('BorderThickness') -eq '0,1,0,0') 'The sort-mode header lost theme-aware surface/separator styling.'
$sortText = $sortHeader.SelectSingleNode('./*[local-name()="TextBlock"]')
Require ($null -ne $sortText -and
    $sortText.GetAttribute('Text') -eq '{x:Bind ConvertSortedBy(ViewModel.Contacts.IsSortedByEpoch), Mode=OneWay}' -and
    $sortText.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and
    $sortText.GetAttribute('TextWrapping') -eq 'NoWrap' -and
    $sortText.GetAttribute('VerticalAlignment') -eq 'Center') 'The live localized sort-mode binding or narrow-screen text handling changed.'

Write-Output 'PASS: contacts header exposes the localized create-contact action with its existing route and >=48px touch target, preserves sort binding, and uses the mobile theme surface for the sort label.'
