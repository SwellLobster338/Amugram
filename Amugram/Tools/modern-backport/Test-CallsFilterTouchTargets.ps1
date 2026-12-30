$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/MainPage.xaml'
$codePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$xaml = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$project = [IO.File]::ReadAllText($projectPath)
$checks = 0

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

$styleMatch = [regex]::Match($xaml, '<Style x:Key="CallFilterButtonStyle" TargetType="RadioButton">(?<style>[\s\S]*?)</Style>')
Assert-That $styleMatch.Success 'The calls filter style must remain available.'
$style = $styleMatch.Groups['style'].Value
Assert-That ($style -match '<Setter Property="MinHeight" Value="48"\s*/>') 'All and missed filters must provide 48 DIP touch targets.'
Assert-That ($style -match '<Setter Property="MinWidth" Value="104"\s*/>') 'Both filter labels must remain readable at phone width.'
Assert-That ($style -match '<Setter Property="Padding" Value="12,0"\s*/>') 'Filter buttons must not add oversized vertical padding around the 48 DIP touch target.'
Assert-That ($xaml -match 'AllCallsFilter[^>]*VerticalContentAlignment="Center"') 'The all calls label must remain vertically centered in its touch target.'
Assert-That ($xaml -match 'MissedCallsFilter[\s\S]{0,250}VerticalContentAlignment="Center"') 'The missed calls label must remain vertically centered in its touch target.'
Assert-That ($xaml -match '<Grid x:Name="CallsFilterHeader"\s+Grid.Row="1"\s+Height="56"\s+Visibility="Collapsed"') 'The Calls filter must occupy the mobile header row directly below the page title and stay hidden on other tabs.'
Assert-That ($xaml -match '<controls:MasterDetailView\.MasterHeader>[\s\S]*?<Grid x:Name="CallsFilterHeader"[\s\S]*?</controls:MasterDetailView\.MasterHeader>') 'The Calls filter must be hosted by the shared header, outside the Pivot content inset.'
Assert-That ($xaml -match '<PivotItem x:Name="Calls"[\s\S]*?<Grid x:Name="CallsTabContent"[^>]*>[\s\S]*?<ListView ItemsSource="\{x:Bind ViewModel\.Calls\.Items') 'The Calls history must remain in the Calls tab after moving its filter above the Pivot viewport.'
Assert-That ($xaml -match '<Border HorizontalAlignment="Center"\s+VerticalAlignment="Center"\s+Padding="2"') 'The filter pill must be vertically centered with compact outer padding.'
  Assert-That ($xaml -match '<Viewbox Stretch="Fill" Height="48" VerticalAlignment="Bottom">') 'The root header artwork must fill the full title band so the wave is visibly tall on Lumia.'
Assert-That ($xaml -match 'AllCallsFilter[^>]*Content="\{CustomResource Calls\}" Click="CallsFilter_Click" Tag="false"') 'The all calls filter route must stay connected.'
Assert-That ($xaml -match 'MissedCallsFilter[\s\S]{0,250}Click="CallsFilter_Click" Tag="true"') 'The missed calls filter route must stay connected.'
Assert-That ($xaml -match 'ItemsSource="\{x:Bind ViewModel\.Calls\.Items, Mode=OneWay\}"') 'The real call history collection must remain bound.'
Assert-That ($xaml -match '<Setter Property="MinHeight" Value="72"/>') 'Call rows must retain their mobile minimum height.'
Assert-That ($xaml -match 'Click="RetryCalls_Click"') 'Call-history recovery must remain reachable.'
Assert-That ($code -match 'ViewModel\.Calls\.SetMissedOnly\(missedOnly\)') 'The missed-only filter must still update the existing view model.'
Assert-That ($code -match 'CallsFilterHeader\.Visibility = SelectedRootTab == 2 \? Visibility\.Visible : Visibility\.Collapsed;') 'The shared-header Calls filter must be visible only on the Calls root tab.'
Assert-That ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The app minimum OS must remain Windows 10 Mobile 15063.'

Write-Output "PASS: $script:checks call filter touch target, call-list bindings, missed-call routing, retry action and Lumia 15063 target. Source check only; no calls were placed."
