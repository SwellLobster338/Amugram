#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$xml = [xml](Get-Content -LiteralPath $path -Raw)
$detail = $xml.SelectSingleNode('//*[@*[local-name()="Name"]="DetailPresenter"]')
if (!$detail) { throw 'DetailPresenter is missing.' }
# MasterDetailView inserts its navigation frame into this grid. The header is
# already hosted separately by the DetailHeader content control.
if ($detail.SelectNodes('./*').Count -ne 0 -or $detail.HasAttribute('Background')) {
    throw 'DetailPresenter must remain transparent and contain no placeholder header.'
}
$header = $xml.SelectSingleNode('//*[local-name()="ContentControl" and @Content="{TemplateBinding DetailHeader}"]')
if (!$header) { throw 'The separate detail header host is missing.' }
Write-Output 'PASS: detail frame has no extra header overlay.'
