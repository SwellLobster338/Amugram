$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewPath = Join-Path $app 'Views/Settings/SettingsAppearancePage.xaml'
[xml]$view = [IO.File]::ReadAllText($viewPath)
$code = [IO.File]::ReadAllText($viewPath + '.cs')
$themeService = [IO.File]::ReadAllText((Join-Path $app 'Services/ThemeService.cs'))
[xml]$sharedStyles = [IO.File]::ReadAllText((Join-Path $app 'Common/CommonStyles.xaml'))
$ns = [Xml.XmlNamespaceManager]::new($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$styleNs = [Xml.XmlNamespaceManager]::new($sharedStyles.NameTable)
$styleNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$scroll = $view.SelectSingleNode("//*[@x:Name='ScrollingHost']", $ns)
$list = $view.SelectSingleNode("//*[@x:Name='List']", $ns)
$preview = $view.SelectSingleNode("//*[@x:Name='Preview']", $ns)
$moreOptions = $view.SelectSingleNode("//*[@x:Name='EllipsisIcon']/..", $ns)
Require ($scroll.GetAttribute('HorizontalContentAlignment') -eq 'Stretch' -and $scroll.GetAttribute('HorizontalScrollMode') -eq 'Disabled') `
    'The outer page must give the theme picker a bounded portrait width.'
Require ($preview.ParentNode -eq $list.ParentNode -and $preview.NextSibling -eq $list) `
    'The live chat preview must remain immediately above the theme choices.'
Require ($null -ne $moreOptions -and
    $moreOptions.GetAttribute('MinWidth') -eq '{StaticResource AmugramMobileTouchPreferred}' -and
    $moreOptions.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileTouchPreferred}') `
    'The Appearance header overflow action must keep a 44-DIP minimum touch target.'
foreach ($name in @('BackgroundPresenter', 'Message1', 'Message2')) {
    Require ($null -ne $preview.SelectSingleNode(".//*[@x:Name='$name']", $ns)) "The live preview lost '$name'."
}
Require ($null -ne $preview.SelectSingleNode(".//*[@Source='ms-appx:///Themes/OutgoingOverride.xaml']") -and
    $code.Contains('Message1.UpdateMockup()') -and $code.Contains('Message2.UpdateMockup()')) `
    'Live text size, radius and outgoing theme styling must remain wired.'

$wrap = $list.SelectSingleNode(".//*[local-name()='ItemsWrapGrid']")
Require ($null -ne $wrap -and $wrap.GetAttribute('Orientation') -eq 'Horizontal' -and
    $list.GetAttribute('ScrollViewer.HorizontalScrollMode') -eq 'Disabled' -and
    $list.GetAttribute('ScrollViewer.VerticalScrollMode') -eq 'Disabled') `
    'Built-in themes must wrap into page-visible rows rather than a clipped strip or nested vertical viewport.'
Require ($themeService.Contains('new ThemeSystemInfo { Name = Strings.Additional.ThemeSystemTheme }')) `
    'The built-in theme source no longer includes the system theme.'
foreach ($width in @(320, 360, 450)) {
    $columns = [Math]::Min([int]$wrap.GetAttribute('MaximumRowsOrColumns'), [Math]::Floor(($width - 34) / [int]$wrap.GetAttribute('ItemWidth')))
    Require ($columns -ge 2 -and [Math]::Ceiling(5 / $columns) -le 3) "The built-in theme tiles cannot fit within the $width-pixel mobile layout."
}

$radio = $list.SelectSingleNode(".//*[local-name()='DataTemplate']/*[local-name()='RadioButton']")
$label = $radio.SelectSingleNode(".//*[local-name()='TextBlock' and @Text='{x:Bind Name}']")
Require ($radio.GetAttribute('GroupName') -eq 'Theme' -and $radio.GetAttribute('Tag') -eq '{x:Bind}' -and
    $label.GetAttribute('TextWrapping') -eq 'Wrap' -and $label.GetAttribute('MaxLines') -eq '2') `
    'The localized name should wrap inside the native radio hit target and maintain the recycled theme tag.'
Require ($list.GetAttribute('ChoosingItemContainer') -eq 'OnChoosingItemContainer' -and
    $list.GetAttribute('ContainerContentChanging') -eq 'OnContainerContentChanging' -and
    $code.Contains('radio.Click += Switch_Click;') -and $code.Contains('if (args.ItemContainer.ContentTemplateRoot is StackPanel root)')) `
    'The theme radio and theme context routes must remain compatible with the existing recycler.'

$style = $view.SelectSingleNode("//*[@x:Key='AppearanceThemeOptionStyle']", $ns)
$base = $sharedStyles.SelectSingleNode("//*[@x:Key='ThemeRadioButtonStyle']", $styleNs)
Require ($style.GetAttribute('BasedOn') -eq '{StaticResource ThemeRadioButtonStyle}' -and
    $null -ne $style.SelectSingleNode("*[@Property='MinHeight' and @Value='{StaticResource AmugramMobileRowMinimum}']") -and
    $null -ne $base.SelectSingleNode(".//*[local-name()='VisualState' and @x:Name='Checked']", $styleNs) -and
    $code.Contains('radio.RequestedTheme = ElementTheme.Default;')) `
    'Built-in tiles must retain adequate targets, their checked state and live system-theme preview.'

$accents = $view.SelectSingleNode("//*[local-name()='ListView' and @ItemsSource='{x:Bind ViewModel.Accents, Mode=OneWay}']")
Require ($accents.GetAttribute('Style') -eq '{StaticResource HorizontalListViewStyle}' -and
    $accents.GetAttribute('ScrollViewer.HorizontalScrollMode') -eq 'Enabled' -and
    $accents.GetAttribute('ScrollViewer.BringIntoViewOnFocusChange') -eq 'True' -and
    $accents.GetAttribute('ScrollViewer.IsHorizontalScrollChainingEnabled') -eq 'False' -and
    $null -ne $accents.SelectSingleNode(".//*[local-name()='HyperlinkButton' and @Command='{x:Bind ViewModel.AccentThemeCommand}' and @AutomationProperties.Name]")) `
    'Accent choices must remain horizontally pannable, follow focus and expose the custom accent action.'

$layouts = $view.SelectNodes("//*[local-name()='RadioButton' and @GroupName='Layout']")
Require ($layouts.Count -eq 2 -and $layouts[0].ParentNode -eq $layouts[1].ParentNode -and $layouts[1].GetAttribute('Grid.Column') -eq '1' -and
    $layouts[0].GetAttribute('IsChecked') -eq '{x:Bind ViewModel.UseDefaultLayout, Mode=TwoWay}' -and
    $layouts[1].GetAttribute('IsChecked') -eq '{x:Bind ViewModel.UseThreeLinesLayout, Mode=TwoWay}') `
    'Both chat list treatments must remain visible and selectable without horizontal scrolling.'

Require ($view.OuterXml -notmatch 'RowSpacing=|ColumnSpacing=|<[^>]+\sCornerRadius="\{TemplateBinding CornerRadius\}"' -and
    $null -ne $view.SelectSingleNode("//*[local-name()='Style' and @TargetType='controls:HeaderedControl']//*/@CornerRadius[.='{TemplateBinding Radius}']")) `
    'The mobile templates must use the compatible Radius property and omit later grid properties.'

'PASS: bounded mobile theme grid, complete system-theme choice, native selection/recycler, live preview, horizontal accents and responsive chat-list options verified from source.'
