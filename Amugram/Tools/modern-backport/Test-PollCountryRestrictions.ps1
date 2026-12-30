$ErrorActionPreference = 'Stop'

$popupPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreatePollPopup.xaml.cs'
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreatePollPopup.xaml'
$dialogPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Media.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$dialog = [IO.File]::ReadAllText((Resolve-Path $dialogPath))

function Assert([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-TypeSource([string]$text, [string]$declaration) {
    $start = $text.IndexOf($declaration, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find $declaration." }
    $open = $text.IndexOf('{', $start)
    $depth = 1
    $end = $open + 1
    while ($depth -gt 0 -and $end -lt $text.Length) {
        if ($text[$end] -eq '{') { $depth++ }
        if ($text[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "$declaration braces are unbalanced." }
    return $text.Substring($start, $end - $start)
}

$selection = Get-TypeSource $source 'internal static class PollCountrySelection'
$stub = @'
using System;
using System.Collections.Generic;
using System.Linq;
namespace Amugram.Views.Popups {
'@
$checks = @'
public static class PollCountryRestrictionProbe {
    private static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
    public static void Run() {
        Assert(PollCountrySelection.NormalizeLimit(3, 250) == 3, "TDLib limit was not retained.");
        Assert(PollCountrySelection.NormalizeLimit(1000, 250) == 250, "Limit must not exceed the available country set.");
        Assert(PollCountrySelection.NormalizeLimit(0, 250) == 0 && PollCountrySelection.NormalizeLimit(-1, 250) == 0, "Invalid limits must disable country restriction.");
        Assert(PollCountrySelection.NormalizeLimit(long.MaxValue, 250) == 250, "Large option value overflowed.");

        var selected = new[] { "us", "CA", "us", "bad", "", "DE" };
        Assert(PollCountrySelection.CreateCountryCodeList(true, true, selected, 3).SequenceEqual(new[] { "CA", "DE", "US" }), "Selected ISO country codes must normalize, deduplicate, and obey the max.");
        Assert(PollCountrySelection.CreateCountryCodeList(false, true, selected, 3).Count == 0, "Non-channel chats must never receive country restrictions.");
        Assert(PollCountrySelection.CreateCountryCodeList(true, false, selected, 3).Count == 0, "Opt-out must send an empty country list.");
        Assert(PollCountrySelection.CreateCountryCodeList(true, true, selected, 0).Count == 0, "Unavailable limit must send an empty country list.");
        Assert(PollCountrySelection.CreateCountryCodeList(true, true, selected, 2).SequenceEqual(new[] { "CA", "DE" }), "Payload must be bounded by the current TDLib maximum.");
    }
}
}
'@
Add-Type -TypeDefinition ($stub + $selection + $checks) -CompilerOptions '/langversion:7.3' -ErrorAction Stop
[Amugram.Views.Popups.PollCountryRestrictionProbe]::Run()

$inputStart = $source.IndexOf('public InputMessagePoll CreateInput()', [StringComparison]::Ordinal)
$inputEnd = $source.IndexOf('private async void LoadPollCountryLimit()', $inputStart, [StringComparison]::Ordinal)
$createInput = $source.Substring($inputStart, $inputEnd - $inputStart)
Assert ($createInput.Contains('input.CountryCodes = PollCountrySelection.CreateCountryCodeList(')) 'CreateInput must pass the selected codes into InputMessagePoll.'
Assert ($createInput.Contains('_isChannel') -and $createInput.Contains('RestrictPollCountries.IsOn') -and $createInput.Contains('_maximumPollCountries')) 'CreateInput must gate country codes by channel, opt-in, and TDLib max.'

$loadStart = $source.IndexOf('private async void LoadPollCountryLimit()', [StringComparison]::Ordinal)
$loadEnd = $source.IndexOf('private void RestrictPollCountries_Toggled', $loadStart, [StringComparison]::Ordinal)
$load = $source.Substring($loadStart, $loadEnd - $loadStart)
Assert ($load.Contains('new GetOption("poll_country_count_max")') -and $load.Contains('OptionValueInteger')) 'Country max must be fetched from TDLib using GetOption.'
Assert (-not $load.Contains('new SetOption') -and -not $load.Contains('SetProfile') -and -not $load.Contains('SendMessage')) 'Opening poll creation must not mutate account state or send a message.'

Assert ($source.Contains('Country.Countries') -and $source.Contains('DisplayName')) 'Picker must use the localized built-in country list.'
Assert ($source.Contains('public sealed class PollCountryOption')) 'The x:Bind item type must be visible to generated XAML code.'
Assert ($source.Contains('_selectedPollCountryCodes.Count > _maximumPollCountries')) 'The UI must reject selections beyond TDLib limit.'
Assert ($source.Contains('AutomationProperties.SetName(RestrictPollCountries') -and $source.Contains('AutomationProperties.SetHelpText(RestrictPollCountries')) 'Country restriction toggle needs an accessible name and help text.'
Assert ($xaml.Contains('x:Name="CountryRestrictionPanel"') -and $xaml.Contains('SelectionMode="None"') -and $xaml.Contains('PollCountry_Checked') -and $xaml.Contains('PollCountry_Unchecked')) 'Country picker must expose touch-friendly multiselect checkboxes.'
Assert ($xaml.Contains('AutomationProperties.LiveSetting="Polite"')) 'Selection count must announce changes to assistive technology.'
Assert ($source.Contains('_isChannel = forceAnonymous;')) 'The popup must retain the channel-only route indicator.'
Assert ($dialog.Contains('_chat?.Type is ChatTypeSupergroup super && super.IsChannel') -and $dialog.Contains('new CreatePollPopup(forceQuiz, forceRegular, forceAnonymous, _messageFactory)')) 'Poll creation currently derives forceAnonymous only from channel chats.'

$xml = New-Object System.Xml.XmlDocument
$xml.PreserveWhitespace = $true
$xml.Load((Resolve-Path $xamlPath))
foreach ($locale in @('en', 'ru')) {
    $reswPath = Join-Path $PSScriptRoot "../../Amugram/Strings/$locale/Resources.resw"
    $resw = New-Object System.Xml.XmlDocument
    $resw.PreserveWhitespace = $true
    $resw.Load((Resolve-Path $reswPath))
    $keys = @($resw.DocumentElement.SelectNodes('data') | ForEach-Object { $_.GetAttribute('name') })
    foreach ($key in @('PollCountryRestriction', 'PollCountryRestrictionHelp', 'PollCountryChoose', 'PollCountryLimitReached', 'PollCountrySearch', 'PollCountrySelectionCount')) {
        Assert ($keys -contains $key) "$locale resource key $key is missing."
    }
}
$accessors = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.cs')))
foreach ($key in @('PollCountryRestriction', 'PollCountryRestrictionHelp', 'PollCountryChoose', 'PollCountryLimitReached', 'PollCountrySearch', 'PollCountrySelectionCount')) {
    Assert ($accessors.Contains("public static string $key")) "EN generated resource accessor $key is missing."
}

Write-Output 'PASS: poll country limits use TDLib max, channel-only ISO codes, localized touch selection, and read-only option loading.'
