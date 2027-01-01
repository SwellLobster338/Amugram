$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
[xml]$xaml = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Views/SignIn/SignInPage.xaml') -Raw
$names = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$names.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Get-NamedElement([string]$name) {
    $element = $xaml.SelectSingleNode("//*[@x:Name='$name']", $names)
    if ($null -eq $element) { throw "Missing element '$name'." }
    return $element
}

$country = Get-NamedElement 'CountryPicker'
$phone = Get-NamedElement 'PrimaryInput'
$panel = Get-NamedElement 'PhonePanel'
$inner = Get-NamedElement 'PhoneInnerPanel'
$card = Get-NamedElement 'PhoneEntryCard'
$next = Get-NamedElement 'NextButton'
if ($panel.HorizontalAlignment -ne 'Stretch' -or [double]$panel.MaxWidth -gt 400 -or
    $inner.Margin -ne '12,0' -or $card.HorizontalAlignment -ne 'Stretch' -or
    $card.Margin -ne '0' -or $next.Margin -ne '0,12,0,4') {
    throw 'The input card and action must share symmetric responsive margins.'
}
foreach ($file in @('SignInPasswordPage.xaml','SignInRecoveryPage.xaml')) {
    [xml]$page = Get-Content -LiteralPath (Join-Path $repo "Amugram/Views/SignIn/$file") -Raw
    $content = $page.SelectSingleNode("//*[@x:Name='ContentPanel']", $names)
    if (!$content -or $content.HorizontalAlignment -ne 'Stretch' -or
        $content.MaxWidth -ne '400' -or $content.Padding -ne '28,20,28,112' -or
        $content.ParentNode.HorizontalContentAlignment -ne 'Stretch') {
        throw "$file must use the same bounded, responsive field width."
    }
}
if ([double]$country.MinHeight -gt 46 -or $country.VerticalContentAlignment -ne 'Center' -or
    $country.LocalName -ne 'Button' -or $country.Click -ne 'CountryPicker_Click') {
    throw 'Country selection must remain compact with left-aligned, vertically centered content.'
}
$dialog = Get-NamedElement 'CountryPanel'
$search = Get-NamedElement 'CountrySearch'
$list = Get-NamedElement 'CountryList'
if ($dialog.LocalName -ne 'Grid' -or $dialog.Visibility -ne 'Collapsed' -or
    $search.TextChanged -ne 'CountrySearch_TextChanged' -or $list.ItemClick -ne 'CountryList_ItemClick') {
    throw 'Country selection must provide a bounded, searchable list.'
}
if ([double]$phone.MinHeight -ne 48 -or $phone.HorizontalAlignment -ne 'Stretch' -or $phone.HorizontalContentAlignment -ne 'Left' -or $phone.TextAlignment -ne 'Left' -or $phone.VerticalContentAlignment -ne 'Center') {
    throw 'Phone input must retain a 48-DIP touch target and left/center text alignment.'
}
if ($phone.Text -notmatch 'ViewModel\.PhoneNumber' -or $phone.InputScope -ne 'TelephoneNumber' -or $phone.KeyDown -ne 'PhoneNumber_KeyDown') {
    throw 'Phone input binding, keyboard and submit handling must remain intact.'
}

$logo = Get-NamedElement 'Logo2'
$canvas = $logo.SelectSingleNode(".//*[local-name()='Canvas']")
$plane = $canvas.SelectSingleNode("./*[local-name()='Path']")
if ($null -eq $plane) { throw 'The login logo must have an explicitly centered plane.' }
$viewbox = $logo.SelectSingleNode("./*[local-name()='Viewbox']")
$opticalOffset = $viewbox.SelectSingleNode("./*[local-name()='Viewbox.RenderTransform']/*[local-name()='TranslateTransform']")
if ($viewbox.Width -ne '38' -or $null -eq $opticalOffset -or $opticalOffset.X -ne '-2') {
    throw 'The plane must use the compact size and optical left correction.'
}
Add-Type -AssemblyName PresentationCore
$bounds = [System.Windows.Media.Geometry]::Parse($plane.Data).Bounds
$culture = [Globalization.CultureInfo]::InvariantCulture
$left = [double]::Parse($plane.GetAttribute('Canvas.Left'), $culture)
$top = [double]::Parse($plane.GetAttribute('Canvas.Top'), $culture)
if ([Math]::Abs($bounds.X + $bounds.Width / 2 + $left - [double]$canvas.Width / 2) -gt 0.1 -or
    [Math]::Abs($bounds.Y + $bounds.Height / 2 + $top - [double]$canvas.Height / 2) -gt 0.1) {
    throw 'The plane geometry must be centered in the logo canvas.'
}

Write-Output 'PASS: compact sign-in fields preserve input behavior and the plane is centered by its geometry bounds.'
