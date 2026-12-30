$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$profilePath = Join-Path $app 'Views/ProfilePage.xaml.cs'
$xamlPath = Join-Path $app 'Views/ProfilePage.xaml'
$protoPath = Join-Path $app 'Services/ProtoService.cs'
$upstreamPath = Join-Path $PSScriptRoot 'upstream/unigram-desktop-v13.4/Telegram/Controls/ProfileColorBadge.xaml.cs'
$tdApiPath = Join-Path $PSScriptRoot 'upstream/td_api.tl'
$profile = [IO.File]::ReadAllText((Resolve-Path $profilePath))
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$proto = [IO.File]::ReadAllText((Resolve-Path $protoPath))
$upstream = [IO.File]::ReadAllText((Resolve-Path $upstreamPath))
$tdApi = [IO.File]::ReadAllText((Resolve-Path $tdApiPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Contains([string]$source, [string]$value, [string]$message) {
    Require $source.Contains($value) $message
}

function Get-BracedBlock([string]$source, [string]$marker) {
    $start = $source.IndexOf($marker, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find source marker: $marker" }

    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find opening brace for: $marker" }

    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }

    throw "Unclosed source block: $marker"
}

# Match the upstream source of truth: the badge resolves the configured profile ID,
# selects colors for the current theme and only displays a profile color if it exists.
Contains $upstream 'SetColors(clientService, user.AccentColorId, user.ProfileAccentColorId)' 'Unigram v13.4 must source the selected profile color from the user model.'
Contains $upstream 'chat.ProfileAccentColorId' 'Unigram v13.4 must source the selected profile color from the chat model.'
Contains $upstream 'TryGetProfileColor(profileId, out ProfileColor profile)' 'Unigram v13.4 must resolve IDs through its server profile-color catalog.'
Contains $upstream 'profile.ForTheme(ActualTheme)' 'Unigram v13.4 must render the palette for the active theme.'
Contains $upstream 'colors.PaletteColors[0]' 'Unigram v13.4 must use the server-provided first palette color.'

# TDLib 1.8.67's pinned schema distinguishes the complete server palette from
# the subset currently available for setting a color.
Require ($tdApi -match '(?m)^profileAccentColors palette_colors:vector<int32> background_colors:vector<int32> story_colors:vector<int32> = ProfileAccentColors;$') 'TDLib must supply profile palettes as RGB integer vectors.'
Require ($tdApi -match '(?m)^profileAccentColor id:int32 light_theme_colors:profileAccentColors dark_theme_colors:profileAccentColors .* = ProfileAccentColor;$') 'TDLib must supply distinct light and dark palettes keyed by profile color ID.'
Require ($tdApi -match '(?m)^updateProfileAccentColors colors:vector<profileAccentColor> available_accent_color_ids:vector<int32> = Update;$') 'TDLib must update the full palette separately from the available-to-set IDs.'
Contains $tdApi 'available_accent_color_ids The list of accent color identifiers, which can be set through setProfileAccentColor and setChatProfileAccentColor' 'The available IDs must be treated as picker/set permissions, not as the only colors safe to display.'
Contains $tdApi 'profile_accent_color_id:int32' 'TDLib profile models must expose the selected profile color ID.'

# The lightweight W10M badge is present in both title presentations and starts hidden.
foreach ($name in @('ProfileAccentBadge', 'ProfileAccentBadgeInfo')) {
    $match = [regex]::Match($xaml, "(?s)<Border\s+x:Name=`"$name`"(?<body>.*?)</Border>")
    Require $match.Success "The profile title must contain the $name accent badge."
    $body = $match.Groups['body'].Value
    Contains $body 'Width="12"' "$name must remain a small header decoration."
    Contains $body 'Height="12"' "$name must remain a small header decoration."
    Contains $body 'Visibility="Collapsed"' "$name must stay hidden until authoritative palette data is available."
    Contains $body 'IsHitTestVisible="False"' "$name must not intercept profile header input."
}

$resolver = Get-BracedBlock $profile 'internal static class ProfileAccentPaletteResolver'
$resolve = Get-BracedBlock $resolver 'internal static IList<int> Resolve(ProfileAccentColor color, ElementTheme theme)'
Contains $resolve 'theme == ElementTheme.Dark ? color.DarkThemeColors : color.LightThemeColors' 'The badge must choose the server palette for the current theme.'
Contains $resolve 'themedColors?.PaletteColors' 'The badge must only use TDLib palette colors.'
Contains $resolve 'Array.Empty<int>()' 'Missing server palettes must resolve to no colors.'

$brush = Get-BracedBlock $resolver 'internal static Brush CreateBrush(IList<int> palette)'
Contains $brush 'palette == null || palette.Count == 0' 'An empty palette must not produce an invented fallback brush.'
Contains $brush 'if (palette.Count == 1)' 'A single server color must display without requiring a gradient.'
Contains $brush 'Math.Min(2, palette.Count)' 'Only the documented one-to-two palette colors may be used for the compact badge.'
Contains $brush 'new LinearGradientBrush' 'Two server colors must remain visible as a gradient.'
$toColor = Get-BracedBlock $resolver 'private static Windows.UI.Color ToColor(int rgb)'
Contains $toColor 'Color.FromArgb(255' 'RGB palette values must be displayed fully opaque.'
Contains $toColor '0x00ff0000' 'The server RGB red component must be preserved.'
Contains $toColor '0x0000ff00' 'The server RGB green component must be preserved.'
Contains $toColor '0x000000ff' 'The server RGB blue component must be preserved.'

$page = Get-BracedBlock $profile 'public sealed partial class ProfilePage'
$refresh = Get-BracedBlock $page 'private void UpdateProfileAccentBadges(Chat chat)'
Contains $refresh 'chat.ProfileAccentColorId' 'The badge must follow the configured profile accent ID.'
Contains $refresh 'GetProfileAccentColor(chat.ProfileAccentColorId)' 'The profile accent ID must be resolved from TDLib palette data.'
Contains $refresh 'SettingsService.Current.Appearance.GetCalculatedElementTheme()' 'The palette theme must come from the app settings API supported on Windows 10 Mobile 15063.'
Contains $refresh 'SetProfileAccentBadge(ProfileAccentBadge, brush)' 'The main title badge must be refreshed.'
Contains $refresh 'SetProfileAccentBadge(ProfileAccentBadgeInfo, brush)' 'The compact title badge must be refreshed.'
Require (-not $page.Contains('ActualThemeChanged')) 'The profile page must not use the unsupported/unprotected ActualThemeChanged API.'
Require (-not $page.Contains('ActualTheme')) 'The profile page must not read the unsupported/unprotected ActualTheme API.'
Contains $page 'ViewModel.Aggregator.Subscribe(this)' 'The page must observe server palette updates while active.'
Contains $page 'ViewModel.Aggregator.Unsubscribe(this)' 'The page must stop observing palette updates when navigated away.'
Contains $page 'IHandle<UpdateDefaultBackground>' 'The page must observe the app theme refresh event available on Windows 10 Mobile 15063.'
$handle = Get-BracedBlock $page 'public void Handle(UpdateProfileAccentColors update)'
Contains $handle 'UpdateProfileAccentBadges(ViewModel?.Chat)' 'A refreshed TDLib palette must update the visible badge.'
$themeHandle = Get-BracedBlock $page 'public void Handle(UpdateDefaultBackground update)'
Contains $themeHandle 'Dispatcher.HasThreadAccess' 'The theme-refresh callback must marshal to the UI thread when needed.'
Contains $themeHandle 'update.ForDarkTheme == (SettingsService.Current.Appearance.GetCalculatedElementTheme() == ElementTheme.Dark)' 'Only the currently active light/dark palette should refresh the badge.'
Contains $themeHandle 'UpdateProfileAccentBadges(ViewModel?.Chat)' 'A theme change must re-resolve the selected palette for the profile.'
$setBadge = Get-BracedBlock $page 'private static void SetProfileAccentBadge(Border badge, Brush brush)'
Contains $setBadge 'badge.Visibility = brush == null ? Visibility.Collapsed : Visibility.Visible' 'The badge must hide when its selected color is not available in the server palette.'

# Read-only resolver: it searches all colors delivered by UpdateProfileAccentColors,
# including an already-selected color omitted from the currently available picker IDs.
Contains $proto 'ProfileAccentColor GetProfileAccentColor(int profileAccentColorId);' 'The read-only palette lookup must be exposed through IProtoService.'
$lookup = Get-BracedBlock $proto 'public ProfileAccentColor GetProfileAccentColor(int profileAccentColorId)'
Contains $lookup 'if (profileAccentColorId < 0)' 'Unset profile IDs must be rejected.'
Contains $lookup 'lock (_profileAccentColorsSync)' 'The palette snapshot must be read safely.'
Contains $lookup 'foreach (var color in _profileAccentColors)' 'The selected ID must resolve against the full TDLib palette snapshot.'
Contains $lookup 'color.Id == profileAccentColorId' 'The lookup must match the configured profile accent ID.'
Require (-not $lookup.Contains('_availableProfileAccentColorIds')) 'Rendering an already-selected color must not be restricted to the picker availability list.'
Contains $proto '_profileAccentColors = updateProfileAccentColors.Colors?.ToArray() ?? Array.Empty<ProfileAccentColor>()' 'The resolver must be fed from TDLib UpdateProfileAccentColors.'

'PASS: Unigram v13.4 behavior, 15063-safe app-theme refresh, server palette selection, unknown-color hiding, and read-only TDLib resolution.'
