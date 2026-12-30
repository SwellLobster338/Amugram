#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$xml = [xml](Get-Content -LiteralPath $path -Raw)
$grip = $xml.SelectSingleNode('//*[@*[local-name()="Name"]="Grip"]')
$detail = $xml.SelectSingleNode('//*[@*[local-name()="Name"]="DetailPresenter"]')
$header = $xml.SelectSingleNode('//*[@*[local-name()="Name"]="ClientLogo"]')
if (!$grip -or $grip.BorderBrush -ne '{ThemeResource PageHeaderBorderBrush}' -or
    !$detail -or $detail.SelectNodes('./*').Count -ne 0 -or
    !$header) { throw 'Continuum chat surfaces must use Amugram header resources.' }
Write-Output 'PASS: master/detail surfaces use Amugram header resources.'
