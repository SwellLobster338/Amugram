$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$codePath = Join-Path $app 'Controls/PollOptionControl.xaml.cs'
$xamlPath = Join-Path $app 'Controls/PollOptionControl.xaml'
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$document = New-Object System.Xml.XmlDocument
$document.XmlResolver = $null
$document.Load((Resolve-Path $xamlPath))

function Get-CSharpBlock([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find C# member: $Signature" }
    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for C# member: $Signature" }
    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed C# block: $Signature"
}

$parser = Get-CSharpBlock $code 'internal static Uri ParsePollMediaLinkUri('
$parser = $parser.Replace('internal static', 'public static')
$presentation = Get-CSharpBlock $code 'private string UpdateMediaPresentation('
$unloaded = Get-CSharpBlock $code 'private void PollOptionControl_Unloaded('
$click = Get-CSharpBlock $code 'private async void MediaLinkButton_Click('
$pointerPressed = Get-CSharpBlock $code 'private void MediaLinkButton_PointerPressed('
$pointerReleased = Get-CSharpBlock $code 'private void MediaLinkButton_PointerReleased('

if ($parser.Contains('Uri.UriSchemeHttp') -or $parser.Contains('Uri.UriSchemeHttps') -or
    -not $parser.Contains('string.Equals(uri.Scheme, "http"') -or
    -not $parser.Contains('string.Equals(uri.Scheme, "https"')) {
    throw 'The production URL validator must use scheme values available on the Windows 10 Mobile Uri API.'
}

if (-not $xaml.Contains('x:Name="MediaLinkButton"') -or
    -not $xaml.Contains('Width="48"') -or -not $xaml.Contains('Height="48"') -or
    -not $xaml.Contains('Click="MediaLinkButton_Click"') -or
    -not $xaml.Contains('PointerPressed="MediaLinkButton_PointerPressed"') -or
    -not $xaml.Contains('PointerReleased="MediaLinkButton_PointerReleased"')) {
    throw 'Poll links require a 48-DIP accessible hit target with a dedicated activation handler.'
}
if (-not $presentation.Contains('option.Media is PollMediaLink linkMedia') -or
    -not $presentation.Contains('MediaGlyph.Symbol = Symbol.Link;') -or
    -not $presentation.Contains('ParsePollMediaLinkUri(linkMedia.Url)') -or
    -not $presentation.Contains('AutomationProperties.SetName(MediaLinkButton')) {
    throw 'Incoming link media must render with a link glyph, validated activation target, and accessible name.'
}
if (-not $unloaded.Contains('_pollMediaLinkUri = null;') -or
    -not $unloaded.Contains('MediaLinkButton.Visibility = Visibility.Collapsed;')) {
    throw 'Recycled/unloaded poll rows must clear their link activation state.'
}
if (-not $click.Contains('await Launcher.LaunchUriAsync(uri);') -or
    $click.Contains('SendMessage') -or $click.Contains('Vote(')) {
    throw 'Tapping the link must be handled locally and open the external URI without voting or sending a message.'
}
if (-not $pointerPressed.Contains('e.Handled = true;') -or -not $pointerReleased.Contains('e.Handled = true;')) {
    throw 'The nested link hit target must stop pointer events from toggling/voting on the parent poll option.'
}

$harness = @'
using System;
public static class PollMediaLinkParserHarness
{
'@ + "`n" + $parser + "`n}"
Add-Type -TypeDefinition $harness -Language CSharp
$accepted = @('https://example.com/a?b=1', 'HTTP://example.org/', ' https://пример.рф/путь ')
foreach ($value in $accepted) {
    $uri = [PollMediaLinkParserHarness]::ParsePollMediaLinkUri($value)
    if ($null -eq $uri -or ($uri.Scheme -ne 'http' -and $uri.Scheme -ne 'https')) {
        throw "Production parser rejected valid HTTP(S) target: $value"
    }
}
$rejected = @('', 'example.com', '//example.com', 'ftp://example.com/file', 'javascript:alert(1)', 'mailto:a@example.com', 'https:///missing-host', 'https://user:pass@example.com')
foreach ($value in $rejected) {
    if ($null -ne [PollMediaLinkParserHarness]::ParsePollMediaLinkUri($value)) {
        throw "Production parser accepted unsupported/unsafe target: $value"
    }
}

Write-Output 'PASS: PollMediaLink is keyboard/touch accessible, lifecycle-scoped, and only launches safe HTTP(S) targets.'
