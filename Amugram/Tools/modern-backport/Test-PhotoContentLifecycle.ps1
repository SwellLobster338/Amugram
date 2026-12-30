$ErrorActionPreference = 'Stop'

function Read-Method([string]$path, [string]$signature) {
    $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $path))
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing method body: $signature" }

    $depth = 0
    $end = $open
    while ($end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
        $end++
        if ($depth -eq 0) { break }
    }
    if ($depth -ne 0) { throw "Unbalanced method body: $signature" }
    return $source.Substring($start, $end - $start)
}

$sourcePath = '../../Amugram/Controls/Messages/Content/PhotoContent.xaml.cs'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $sourcePath))
$photoXamlPath = '../../Amugram/Controls/Messages/Content/PhotoContent.xaml'
$photoXamlText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $photoXamlPath))
[xml]$photoXaml = $photoXamlText
$albumPath = '../../Amugram/Controls/Messages/Content/AlbumContent.xaml.cs'
$albumSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $albumPath))
$decodeSize = Read-Method $sourcePath 'private static void GetDecodePixelSize('
$decodeDimension = Read-Method $sourcePath 'private static uint ToDecodeDimension('

$harness = @"
using System;
public static class PhotoDecodeProbe
{
    private const double UnconstrainedDecodeLimit = 640;
    $decodeDimension
    $decodeSize

    private static void AssertSize(uint sourceWidth, uint sourceHeight, double maxWidth, double maxHeight, int expectedWidth, int expectedHeight)
    {
        int width, height;
        GetDecodePixelSize(sourceWidth, sourceHeight, maxWidth, maxHeight, out width, out height);
        if (width != expectedWidth || height != expectedHeight)
            throw new Exception(string.Format("Unexpected decode size {0}x{1}; expected {2}x{3}", width, height, expectedWidth, expectedHeight));
        if (width < 1 || height < 1 || width > Math.Ceiling(double.IsInfinity(maxWidth) ? 640 : maxWidth) || height > Math.Ceiling(double.IsInfinity(maxHeight) ? 640 : maxHeight))
            throw new Exception("Decode dimensions escaped their memory bounds");
    }

    public static void Run()
    {
        if (ToDecodeDimension(1920) != 1920 || ToDecodeDimension(1) != 1 ||
            ToDecodeDimension(0) != 0 || ToDecodeDimension(-25) != 0)
            throw new Exception("PhotoSize dimensions must convert to uint without changing positive geometry or wrapping invalid negatives");
        AssertSize(4000, 3000, 320, 420, 320, 240);
        AssertSize(1200, 4000, 320, 420, 126, 420);
        AssertSize(240, 120, 320, 420, 240, 120);
        AssertSize(4000, 3000, double.PositiveInfinity, double.PositiveInfinity, 640, 480);
        AssertSize(0, 0, 320, 420, 320, 420);
    }
}
"@

Add-Type -TypeDefinition $harness
[PhotoDecodeProbe]::Run()

if ($source -notmatch 'DecodePixelType\s*=\s*DecodePixelType\.Logical') { throw 'Photo decoding is not explicitly bounded in logical display pixels' }
if ($source -notmatch 'message\.ChatId\s*==\s*_message\.ChatId\s*&&\s*message\.Id\s*==\s*_message\.Id') { throw 'File updates are not scoped to the current chat/message instance' }
if ($source -notmatch 'generation\s*==\s*_textureGeneration\s*&&\s*IsTextureImage\(bitmap\)') { throw 'Stale image failures can clear the current recycled image' }
if ($source -notmatch '_textureFileId\s*==\s*file\.Id' -or $source -notmatch 'string\.Equals\(_textureFilePath,\s*path,\s*StringComparison\.Ordinal\)') { throw 'Completed photo source is not cached by file ID and path' }
if ($source -notmatch 'string\.IsNullOrWhiteSpace\(path\)') { throw 'Missing photo paths are not handled before URI construction' }
if ($source -notmatch 'small\s*!=\s*null\s*&&\s*big\s*!=\s*null') { throw 'Small-file updates can dereference an absent big photo size' }
if ($source -notmatch 'SetPhotoSource\(big\.Photo,\s*ToDecodeDimension\(big\.Width\),\s*ToDecodeDimension\(big\.Height\),\s*false\)' -or
    $source -notmatch 'SetPhotoSource\(file,\s*ToDecodeDimension\(big\.Width\),\s*ToDecodeDimension\(big\.Height\),\s*true\)') {
    throw 'Both message and downloaded-file photo paths must convert signed TDLib dimensions to uint before setting the BitmapImage source.'
}

$texture = $photoXaml.SelectSingleNode("//*[local-name()='Border' and @*[local-name()='Name']='Texture']")
if ($null -eq $texture -or $texture.GetAttribute('CornerRadius') -ne '8') {
    throw 'Photo pixels must be rendered by the rounded Border texture layer.'
}
if ($null -ne $photoXaml.SelectSingleNode("//*[local-name()='Image' and @*[local-name()='Name']='Texture']")) {
    throw 'The photo image must not bypass the rounded texture layer.'
}
if ($photoXamlText -notmatch '<controls:FileButton\s+x:Name="Button"') {
    throw 'Rounded photo rendering must preserve the existing media hit target.'
}
if ($source -notmatch 'Texture\.Background\s*=\s*new ImageBrush' -or
    $source -notmatch 'Stretch\s*=\s*Stretch\.UniformToFill') {
    throw 'Full-size and placeholder photos must render through the rounded ImageBrush layer while preserving crop behavior.'
}
if ($source -notmatch 'IsTextureImage\(bitmap\)' -or
    $source -notmatch 'private bool IsTextureImage\(BitmapImage bitmap\)') {
    throw 'Stale image failures must still be scoped to the current photo bitmap after changing the visual layer.'
}
if ($albumSource -notmatch 'element\s*=\s*new PhotoContent\(pos\)') {
    throw 'Photo album tiles must continue using the shared rounded PhotoContent renderer.'
}

Write-Output 'PASS: photo decode bounds, recycled-message lifecycle and stale-failure guards remain valid; rounded ImageBrush rendering preserves crop, media hit target and PhotoContent album tile reuse.'
