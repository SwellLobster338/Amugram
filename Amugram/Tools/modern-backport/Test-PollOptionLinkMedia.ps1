$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$popupPath = Join-Path $app 'Views/Popups/CreatePollPopup.xaml.cs'
$enPath = Join-Path $app 'Strings/en/Resources.resw'
$ruPath = Join-Path $app 'Strings/ru/Resources.resw'
$generatedResourcesPath = Join-Path $app 'Strings/en/Resources.cs'
$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$generatedResources = [IO.File]::ReadAllText((Resolve-Path $generatedResourcesPath), [Text.Encoding]::Default)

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

$parseMethod = Get-CSharpBlock $popup 'internal static Uri ParsePollOptionLinkUri('
$createMethod = Get-CSharpBlock $popup 'internal static InputPollMediaLink CreatePollOptionLink('
$parseMethod = $parseMethod.Replace('internal static', 'public static')
$createMethod = $createMethod.Replace('internal static', 'public static')
$optionClick = Get-CSharpBlock $popup 'private async void OptionMedia_Click('
$bodyClick = Get-CSharpBlock $popup 'private void BodyMedia_Click('
$menu = Get-CSharpBlock $popup 'private void ShowPollMediaMenu('
$editor = Get-CSharpBlock $popup 'private void ShowPollOptionLinkEditor('
$optionViewModelStart = $popup.IndexOf('public class PollOptionViewModel')
$optionViewModel = if ($optionViewModelStart -ge 0) { $popup.Substring($optionViewModelStart) } else { '' }

if (-not $optionClick.Contains('ShowPollMediaMenu(button, option, true)') -or
    -not $bodyClick.Contains('ShowPollMediaMenu(button, media, false)') -or
    -not $menu.Contains('if (refreshOptionsFooter)') -or
    -not $menu.Contains('ShowPollOptionLinkEditor(button, media)')) {
    throw 'Link media must be available only from the answer-option media menu, not poll question or explanation.'
}
if ($editor.Contains('.ShowAsync(') -or $editor.Contains('ShowQueuedAsync(') -or
    -not $editor.Contains('new Flyout') -or -not $editor.Contains('new TextBox') -or
    -not $editor.Contains('InputScopeNameValue.Url') -or
    -not $editor.Contains('flyout.Opened += (s, args) => input.Focus(FocusState.Programmatic)') -or
    -not $editor.Contains('input.TextChanged += (s, args) => error.Visibility = Visibility.Collapsed') -or
    -not $editor.Contains('error.Visibility = Visibility.Visible') -or
    -not $editor.Contains('CreatePollOptionLink(input.Text)') -or
    -not $editor.Contains('target.SetMedia(media, null)') -or
    -not $editor.Contains('cancel.Click += (s, args) => flyout.Hide()') -or
    -not $editor.Contains('flyout.Hide()')) {
    throw 'The URL editor must be inline in a Flyout with URL input scope, inline validation, Save, and Cancel.'
}
if (-not $menu.Contains('media.Media is InputPollMediaLink') -or
    -not $menu.Contains('Strings.Resources.PollOptionEditLink') -or
    -not $menu.Contains('if (media.Media != null)') -or
    -not $menu.Contains('media.SetMedia(null, null)')) {
    throw 'An existing link must be editable and removable through the existing media delete action.'
}
if (-not $createMethod.Contains('new InputPollMediaLink(uri.AbsoluteUri)')) {
    throw 'The validated URL is not wrapped in TDLib InputPollMediaLink.'
}
if (-not $optionViewModel.Contains('Media is InputPollMediaLink') -or
    -not $optionViewModel.Contains('return Symbol.Link;') -or
    -not $optionViewModel.Contains('Strings.Resources.PollOptionEditMedia') -or
    -not $optionViewModel.Contains('Strings.Resources.PollOptionAddMedia')) {
    throw 'The answer media button must expose a localized action name and use a link glyph for an attached link.'
}

$en = New-Object System.Xml.XmlDocument
$en.XmlResolver = $null
$en.Load((Resolve-Path $enPath))
$ru = New-Object System.Xml.XmlDocument
$ru.XmlResolver = $null
$ru.Load((Resolve-Path $ruPath))
$keys = @('PollOptionAddLink','PollOptionEditLink','PollOptionLinkHeader','PollOptionLinkPlaceholder','PollOptionLinkInvalid','PollOptionAddMedia','PollOptionEditMedia')
foreach ($key in $keys) {
    if (-not $generatedResources.Contains("public static string $key")) {
        throw "Missing generated Resources property '$key'."
    }
    foreach ($doc in @($en, $ru)) {
        $nodes = $doc.SelectNodes("/root/data[@name='$key']/value")
        if ($nodes.Count -ne 1 -or [string]::IsNullOrWhiteSpace($nodes[0].InnerText)) {
            throw "Missing or duplicate localized poll-link string '$key'."
        }
    }
}

$typeDefinition = @'
using System;
using Telegram.Td.Api;
namespace Telegram.Td.Api
{
    public sealed class InputPollMediaLink
    {
        public string Url { get; private set; }
        public InputPollMediaLink(string url) { Url = url; }
    }
}
 public static class PollOptionLinkProductionHarness
{
'@ + "`n" + $parseMethod + "`n" + $createMethod + "`n}"
Add-Type -TypeDefinition $typeDefinition -Language CSharp

$accepted = @('https://example.com/poll?x=1', 'http://example.org/path', ' HTTPS://example.net/a ')
foreach ($value in $accepted) {
    $parsed = [PollOptionLinkProductionHarness]::ParsePollOptionLinkUri($value)
    $built = [PollOptionLinkProductionHarness]::CreatePollOptionLink($value)
    if ($null -eq $parsed -or $null -eq $built -or $built.Url -ne $parsed.AbsoluteUri) {
        throw "Production URL parser/builder rejected valid HTTP(S) URL: $value"
    }
}
$rejected = @('', 'example.com', '//example.com/path', 'ftp://example.com/file', 'javascript:alert(1)', 'mailto:test@example.com', 'https:///missing-host', 'https://user:password@example.com/')
foreach ($value in $rejected) {
    if ($null -ne [PollOptionLinkProductionHarness]::ParsePollOptionLinkUri($value) -or
        $null -ne [PollOptionLinkProductionHarness]::CreatePollOptionLink($value)) {
        throw "Production URL parser accepted unsupported/unsafe URL: $value"
    }
}

Write-Output 'PASS: Answer-option links validate/build from the production methods; question/explanation menus stay unchanged; RU/EN resources are present.'
