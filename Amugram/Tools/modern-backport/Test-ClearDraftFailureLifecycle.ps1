$ErrorActionPreference = 'Stop'

$viewModelPaths = @(
    '../../Amugram/ViewModels/Settings/SettingsDataAndStorageViewModel.cs',
    '../../Amugram/ViewModels/Settings/SettingsPrivacyAndSecurityViewModel.cs'
)

function Get-CSharpMember([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find C# member: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for C# member: $signature" }
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed C# member: $signature"
}

$helpers = @()
$index = 0
foreach ($relativePath in $viewModelPaths) {
    $path = Join-Path $PSScriptRoot $relativePath
    $source = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $path))
    $execute = Get-CSharpMember $source 'private async void ClearDraftsExecute()'
    $helper = Get-CSharpMember $source 'private static string ClearDraftFailureMessage(Error error)'

    $confirmAt = $execute.IndexOf('if (confirm != ContentDialogResult.Primary)', [StringComparison]::Ordinal)
    $requestAt = $execute.IndexOf('new ClearAllDraftMessages(true)', [StringComparison]::Ordinal)
    if ($confirmAt -lt 0 -or $requestAt -lt 0 -or $confirmAt -gt $requestAt) {
        throw "Clear drafts lost its explicit confirmation gate in $relativePath."
    }
    if ($execute.IndexOf('catch (Exception)', [StringComparison]::Ordinal) -lt 0 -or
        $execute.IndexOf('ClearDraftFailureMessage(null)', [StringComparison]::Ordinal) -lt 0) {
        throw "Transport exceptions no longer surface a localized fallback in $relativePath."
    }
    if ($execute.IndexOf('clear as Error', [StringComparison]::Ordinal) -lt 0 -or
        $execute.IndexOf('ClearDraftFailureMessage(error)', [StringComparison]::Ordinal) -lt 0 -or
        $execute.IndexOf('MessagePopup.ShowAsync', [StringComparison]::Ordinal) -lt 0) {
        throw "TDLib Error results no longer reach a user-visible error in $relativePath."
    }
    $helpers += "public sealed class Mapper$index { public static string Resolve(Error error) { return ClearDraftFailureMessage(error); } $helper }"
    $index++
}

$fixture = @'
using System;
namespace Telegram.Td.Api { public sealed class Error { public string Message { get; set; } } }
namespace Strings { public static class Resources { public static string ErrorOccurred { get { return "localized-error"; } } } }
namespace Fixture {
using Telegram.Td.Api;
'@ + ($helpers -join "`n") + @'
}
'@

$compiledTypes = Add-Type -TypeDefinition $fixture -Language CSharp -PassThru
foreach ($typeName in @('Mapper0', 'Mapper1')) {
    $type = $compiledTypes | Where-Object FullName -EQ "Fixture.$typeName" | Select-Object -First 1
    if ($null -eq $type) { throw "Compiled production helper type is missing: $typeName" }
    $resolve = $type.GetMethod('Resolve')
    $args = New-Object object[] 1
    $args[0] = $null
    $localized = $resolve.Invoke($null, $args)
    if ($localized -ne 'localized-error') { throw "$typeName did not fall back for null TDLib error." }
    $empty = [Telegram.Td.Api.Error]::new()
    $args[0] = $empty
    $fallback = $resolve.Invoke($null, $args)
    if ($fallback -ne 'localized-error') { throw "$typeName did not fall back for empty error text." }
    $server = [Telegram.Td.Api.Error]::new()
    $server.Message = 'simulated TDLib failure'
    $args[0] = $server
    $detail = $resolve.Invoke($null, $args)
    if ($detail -ne 'simulated TDLib failure') { throw "$typeName did not preserve the TDLib error text." }
}

Write-Output 'PASS: both ClearDrafts flows retain confirmation, display TDLib/transport failures, and their extracted production message mapper falls back correctly for missing error text. No draft operation was sent.'
