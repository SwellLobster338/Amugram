param([string]$Browser = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')
$ErrorActionPreference = 'Stop'
$staging = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../_chat_archives/desktop-icons'))
$output = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../Amugram/Assets/DesktopIcons'))
$profile = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../_chat_archives/icon-export-profile-281'))
[void][IO.Directory]::CreateDirectory($output)
foreach ($source in Get-ChildItem -LiteralPath $staging -Filter '*.svg') {
    $name = $source.BaseName
    $htmlPath = Join-Path $staging "$name-raster.html"
    $html = '<!doctype html><html><head><style>html,body{margin:0;padding:0;background:transparent}img{position:fixed;left:0;top:0;width:96px;height:96px}</style></head><body><img src="' + $source.Name + '"></body></html>'
    [IO.File]::WriteAllText($htmlPath, $html, [Text.UTF8Encoding]::new($false))
    $pngPath = Join-Path $output "$name.png"
    $arguments = @('--headless','--disable-gpu','--no-first-run','--no-default-browser-check','--disable-extensions','--hide-scrollbars','--default-background-color=00000000',"--user-data-dir=`"$profile`"","--screenshot=`"$pngPath`"",'--window-size=96,96','--force-device-scale-factor=1',([Uri]$htmlPath).AbsoluteUri)
    $process = Start-Process -FilePath $Browser -ArgumentList $arguments -PassThru -WindowStyle Hidden
    if (!$process.WaitForExit(20000)) { throw "Icon renderer did not finish: $name" }
    if (!(Test-Path -LiteralPath $pngPath)) { throw "Renderer produced no PNG: $name" }
    Copy-Item -LiteralPath $source.FullName -Destination (Join-Path $output $source.Name) -Force
    "Rendered 96px transparent source icon: $name"
}
