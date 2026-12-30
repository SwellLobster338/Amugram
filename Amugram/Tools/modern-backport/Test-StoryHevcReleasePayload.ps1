$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$projectFile = Join-Path $projectRoot 'Amugram.csproj'
[xml]$project = Get-Content -LiteralPath $projectFile -Raw

$releaseArmGroup = $project.Project.ItemGroup | Where-Object {
    $_.Condition -eq "'`$(Platform)' == 'ARM' and '`$(Configuration)' == 'Release'"
} | Select-Object -First 1
if ($null -eq $releaseArmGroup) { throw 'ARM Release content group was not found.' }

$content = @($releaseArmGroup.Content | Where-Object { $_.Include -like 'NativeDependencies\FFmpeg-4.4.1-ARM\*.dll' })
if ($content.Count -ne 1) { throw 'ARM Release must package the pinned FFmpeg 4.4.1 runtime directory.' }
if ($projectFile -and (Select-String -LiteralPath $projectFile -Pattern 'FFmpeg\.UWP\.4\.1\.3.*win10-arm-aot' -Quiet)) {
    throw 'The HEVC-disabled FFmpeg 4.1.3 ARM payload must not also be packaged.'
}

$payloadRoot = Join-Path $projectRoot 'NativeDependencies/FFmpeg-4.4.1-ARM'
$expected = @{
    'avcodec-58.dll' = '6D2E21C79B40893C78C13E60E6C723AD262E29A9BA1287A5A5CC0F6E87A7528A'
    'avdevice-58.dll' = '861F38A9203BC7A14D05A3A2792C7040D9B94B2F982626C667386113A09B50B9'
    'avfilter-7.dll' = 'E73C2076E8CB5E3AA51B23CB1BF93D0B4068B64EDA2B93A6197D826A02DB88C5'
    'avformat-58.dll' = '5EFAD949C7DCD93D6641608E6EA5FFB182689FC0585DEC47572D715CAE4FD2D3'
    'avutil-56.dll' = '17273A0F4167B20ABE35D8E26ED30C4EC8A7795EC13F8C0BCC6092F3E785D4E6'
    'swresample-3.dll' = '0CF4275E07665A4F2C633C673CCF97931085F40C133BF7923339AA40BD0112DC'
    'swscale-5.dll' = '054952D4DC6E4A12B77DC0501510D10828E93A412429E84C5B9047CEE541DD2D'
}

foreach ($name in $expected.Keys) {
    $path = Join-Path $payloadRoot $name
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing ARM FFmpeg module: $name" }
    $actual = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    if ($actual -ne $expected[$name]) { throw "Unexpected ARM FFmpeg payload for $name`: $actual" }
}

$dlls = @(Get-ChildItem -LiteralPath $payloadRoot -Filter '*.dll' -File)
if ($dlls.Count -ne $expected.Count) { throw "Unexpected FFmpeg DLL count: $($dlls.Count)" }

'PASS: ARM Release selects the pinned FFmpeg 4.4.1 seven-DLL payload; hashes match the Lumia-tested candidate.'
