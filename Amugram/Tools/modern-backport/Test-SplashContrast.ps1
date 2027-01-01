$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$rootPage = Get-Content -LiteralPath (Join-Path $root 'Amugram/Views/Host/RootPage.xaml') -Raw
$app = Get-Content -LiteralPath (Join-Path $root 'Amugram/App.xaml.cs') -Raw

if (-not $rootPage.Contains('<Grid x:Name="StartupOverlay"') -or
    -not $rootPage.Contains('Background="Black"') -or
    -not $rootPage.Contains('Source="/Assets/Logos/SplashScreen.png"')) {
    throw 'The extended startup splash must use the branded dark canvas so the white paper plane stays visible.'
}
if (-not $app.Contains('splash = new Grid { Background = new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Colors.Black) };')) {
    throw 'The early app splash must keep the same contrasting background as the extended splash.'
}
Write-Output 'PASS: both startup splash stages use the dark brand canvas, keeping the white plane visible in light theme.'
