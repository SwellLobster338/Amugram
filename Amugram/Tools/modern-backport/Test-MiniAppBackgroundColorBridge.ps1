$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs'
$themePath = Join-Path $PSScriptRoot '../../Amugram/Common/MiniAppTheme.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$theme = [IO.File]::ReadAllText((Resolve-Path $themePath))
$failures = [System.Collections.Generic.List[string]]::new()

function Get-MethodBody([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { return $null }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { return $null }
    $depth = 1
    for ($index = $open + 1; $index -lt $text.Length; $index++) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($open, $index - $open + 1) }
        }
    }
    return $null
}

function Assert-Contract([string]$name, [bool]$condition) {
    if ($condition) { Write-Output "PASS: $name" }
    else { $script:failures.Add($name) }
}

$colorParser = Get-MethodBody $source 'private static bool TryGetMiniAppBackgroundColor('
function Get-EventBranch([string]$eventName) {
    $pattern = '(?s)if\s*\(type\s*==\s*"' + [regex]::Escape($eventName) + '"\)(.*?)(?=\r?\n\s*(?:else\s+)?if\s*\(type\s*==|\z)'
    return [regex]::Match($source, $pattern).Value
}

$backgroundBranch = Get-EventBranch 'web_app_set_background_color'
$headerBranch = Get-EventBranch 'web_app_set_header_color'
$bottomBarBranch = Get-EventBranch 'web_app_set_bottom_bar_color'
$navigationTo = Get-MethodBody $source 'protected override void OnNavigatedTo('
$navigationFrom = Get-MethodBody $source 'protected override void OnNavigatedFrom('

Assert-Contract 'Bridge has a dedicated web_app_set_background_color event branch' ($backgroundBranch.Length -gt 0)
Assert-Contract 'Background event requires present string eventData and successful JSON parsing' ($backgroundBranch -match 'ContainsKey\("eventData"\)' -and $backgroundBranch -match 'JsonValueType\.String' -and $backgroundBranch -match 'JsonObject\.TryParse')
Assert-Contract 'Direct background colors use strict #RRGGBB parsing' ($null -ne $colorParser -and $colorParser -match 'value\.Length\s*!=\s*7[\s\S]{0,80}value\[0\]\s*!=\s*''#''[\s\S]{0,260}TryParseHexByte')
Assert-Contract 'Theme color keywords resolve through MiniAppTheme parameters' ($null -ne $colorParser -and $colorParser -match 'color_key[\s\S]{0,160}MiniAppTheme\.Create\(\)[\s\S]{0,180}bg_color[\s\S]{0,80}BackgroundColor[\s\S]{0,180}secondary_bg_color[\s\S]{0,100}SecondaryBackgroundColor[\s\S]{0,180}bottom_bar_bg_color[\s\S]{0,110}BottomBarBackgroundColor' -and $theme -match 'BackgroundColor\s*=\s*bg')
Assert-Contract 'Malformed or missing color fields are rejected before a color is returned' ($null -ne $colorParser -and $colorParser -match 'if \(data == null\) return false;' -and $colorParser -match 'if \(!data\.ContainsKey\("color_key"\).*?return false;' -and $colorParser -match 'if \(rgb < 0\)[\s\S]{0,100}return false;')
Assert-Contract 'Oversized bridge envelopes are rejected before event dispatch' ($source -match 'message\.Length\s*>\s*65536')
Assert-Contract 'Invalid background event data cannot mutate the layout background' ($backgroundBranch -match 'TryGetMiniAppBackgroundColor\(backgroundData[\s\S]{0,240}\{[\s\S]{0,180}_layout\.Background\s*=')
Assert-Contract 'Header color event validates allowed keys and updates the actual header' ($headerBranch.Length -gt 0 -and $headerBranch -match 'bg_color' -and $headerBranch -match 'secondary_bg_color' -and $headerBranch -match 'TryGetMiniAppBackgroundColor\(' -and $headerBranch -match 'ApplyMiniAppHeaderColor\(header\)')
Assert-Contract 'An empty header payload restores the default header color' ($headerBranch -match 'ApplyMiniAppHeaderColor\(ToMiniAppColor\(Amugram\.Common\.MiniAppTheme\.Create\(\)\.HeaderBackgroundColor\)\)')
Assert-Contract 'Header color updates title and back control contrast' ($source -match '(?s)ApplyMiniAppHeaderColor\(Color color\).*?_miniAppHeader\.Background.*?_headerTitle\.Foreground.*?_miniAppHeaderBack\.Foreground')
Assert-Contract 'Header color resets on both navigation boundaries' ($null -ne $navigationTo -and $navigationTo -match 'ResetMiniAppHeaderColor\(\)' -and $null -ne $navigationFrom -and $navigationFrom -match 'ResetMiniAppHeaderColor\(\)')
Assert-Contract 'Bottom bar color event targets only the button bar and uses the shared validated color parser' ($bottomBarBranch.Length -gt 0 -and $bottomBarBranch -match 'TryGetMiniAppBackgroundColor\([\s\S]{0,400}_buttonBar\.Background\s*=')
Assert-Contract 'Background state is stored on the Mini App page layout' ($source -match 'private readonly Grid _layout' -and $source -match 'Content = _layout;')
Assert-Contract 'Page navigation clears layout, header and bottom bar colors before and after navigation' ($null -ne $navigationTo -and $navigationTo -match '_layout\.ClearValue\(Panel\.BackgroundProperty\)' -and $navigationTo -match '_settingsBar\.ClearValue\(Panel\.BackgroundProperty\)' -and $navigationTo -match '_buttonBar\.ClearValue\(Panel\.BackgroundProperty\)' -and $null -ne $navigationFrom -and $navigationFrom -match '_layout\.ClearValue\(Panel\.BackgroundProperty\)' -and $navigationFrom -match '_settingsBar\.ClearValue\(Panel\.BackgroundProperty\)' -and $navigationFrom -match '_buttonBar\.ClearValue\(Panel\.BackgroundProperty\)')

if ($failures.Count -gt 0) {
    throw ('Mini App background-color bridge contract is incomplete: ' + ($failures -join '; '))
}
Write-Output 'PASS: Mini App background-color event, validation, theme keywords and page-scoped background reset.'
