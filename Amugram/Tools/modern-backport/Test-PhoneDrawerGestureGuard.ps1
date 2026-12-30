$ErrorActionPreference = 'Stop'

$navigation = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/NavigationView.cs'))
$mainPage = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

Require ($mainPage.Contains('Root?.SetDrawerEnabled(!compactPhone);')) 'Compact phone state must disable the root drawer.'
Require ($navigation.Contains('RootSplitView.DisplayMode = SplitViewDisplayMode.Inline;') -and $navigation.Contains('RootSplitView.OpenPaneLength = 0;') -and $navigation.Contains('RootSplitView.CompactPaneLength = 0;')) 'Compact phone must remove the overlay pane and its swipe-reveal surface using supported SplitView properties.'
Require (-not $navigation.Contains('IsSwipeGestureEnabled')) 'The phone drawer guard must use properties supported by the Windows 10 Mobile 15063 SDK.'
Require ($navigation.Contains('DependencyProperty.Register("IsPaneOpen", typeof(bool), typeof(NavigationView), new PropertyMetadata(false, OnIsPaneOpenChanged))')) 'IsPaneOpen binding updates must pass through the guard callback.'
Require ($navigation.Contains('if (!navigation._drawerEnabled)') -and $navigation.Contains('navigation.SetValue(IsPaneOpenProperty, false);')) 'A stale binding or programmatic toggle must be rejected while the drawer is disabled.'
Require ($navigation.Contains('if (!_drawerEnabled)') -and $navigation.Contains('IsPaneOpen = false;')) 'A hidden button click must not reopen the compact drawer.'
Require ($navigation.Contains('private void OnPaneOpening(SplitView sender, object args)') -and $navigation.Contains('if (!_drawerEnabled)') -and $navigation.Contains('IsPaneOpen = false;')) 'The pane-opening path must remain disabled for compact phones.'
Require ($navigation.Contains('if (_hasCapturedDrawerDefaults)') -and $navigation.Contains('RootSplitView.DisplayMode = _defaultDrawerDisplayMode;')) 'Desktop mode must restore the original drawer configuration.'
Require ($navigation.Contains('if (RootSplitView != null && !_hasCapturedDrawerDefaults)')) 'Reapplying the template must not overwrite desktop defaults with compact values.'

'PASS: compact phone uses zero-width Inline mode and rejects toggle/binding reopens; desktop drawer configuration remains restorable.'
