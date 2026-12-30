$ErrorActionPreference='Stop'
$xaml=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'))
$styles=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/CommonStyles.xaml'))
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$style=[regex]::Match($styles,'(?s)<Style x:Key="HeaderGlyphButtonStyle".*?</Style>').Value
if($style -notmatch 'FontFamily="\{TemplateBinding FontFamily\}"' -or $style -notmatch 'FontSize="\{TemplateBinding FontSize\}"'){throw 'Icon template loses the explicitly selected font or size'}
$proxy=[regex]::Match($xaml,'(?s)<controls:GlyphButton\s+x:Name="Proxy".*?/>').Value
if($proxy -notmatch 'TelegramThemeFontFamily' -or $proxy -notmatch 'HeaderGlyphButtonStyle' -or $proxy -notmatch 'Glyph="&#xE915;"'){throw 'Original proxy icon resource/style not restored'}
if($source -notmatch 'Proxy.Glyph = connectionState is ConnectionStateReady && proxyId != 0 \? "\\uE916" : "\\uE915";'){throw 'Proxy connection glyph mapping changed'}
'PASS: original Telegram proxy glyphs/style restored with explicit template font/size. On-device rendering still requires verification.'
