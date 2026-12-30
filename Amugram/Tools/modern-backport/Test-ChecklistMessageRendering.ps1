$ErrorActionPreference = 'Stop'

$app = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$sourcePath = Join-Path $app 'Controls/Messages/Content/ChecklistContent.cs'
$source = [IO.File]::ReadAllText($sourcePath)

function Assert-Match([string] $Name, [string] $Text, [string] $Pattern) {
    if ($Text -notmatch $Pattern) { throw "FAIL: $Name" }
    Write-Output "PASS: $Name"
}

Assert-Match 'Checklist renders inside a rounded themed card with internal padding' $source 'new Border\s*\{[\s\S]{0,260}CornerRadius = new CornerRadius\(12\)[\s\S]{0,260}Padding = new Thickness\(12, 10, 12, 10\)'
Assert-Match 'Task rows use wrapping labels and a usable touch height' $source 'Content = new TextBlock \{ Text = task\.Text\?\.Text \?\? string\.Empty, TextWrapping = TextWrapping\.Wrap \}[\s\S]{0,180}MinHeight = 40'
Assert-Match 'Read-only capability combines server permission and a rejected account action' $source 'var canMark = checklist\.List\.CanMarkTasksAsDone && !_markingUnavailable;'
Assert-Match 'Tasks remain visible but disabled when marking is unavailable' $source 'IsChecked = done,[\s\S]{0,120}IsEnabled = canMark && !_busy'
Assert-Match 'Read-only helper visibility follows the latest checklist permission' $source '_permissionHint\.Visibility = canMark \? Visibility\.Collapsed : Visibility\.Visible;'
Assert-Match 'Premium errors map to localized friendly text' $source 'PREMIUM_ACCOUNT_REQUIRED[\s\S]{0,360}ChecklistPremiumRequired'
Assert-Match 'Checklist permission error codes are recognized' $source 'CHECKLIST_TASKS_NOT_ALLOWED[\s\S]{0,240}CHAT_ADMIN_REQUIRED[\s\S]{0,180}CHAT_WRITE_FORBIDDEN'
Assert-Match 'Permission errors map to localized friendly text' $source 'ChecklistMarkForbidden'
Assert-Match 'Unexpected failures do not expose raw TDLib or exception text in the message' $source 'ShowError\("Additional\.ChecklistActionFailed"\)' 
if ($source -match 'Text\s*=\s*error\.Message|Text\s*=\s*ex\.Message') { throw 'Checklist UI still renders a raw error string.' }
Assert-Match 'Task controls are re-enabled only when the latest checklist permits marking' $source 'var enabled = latest\.List\.CanMarkTasksAsDone && !_markingUnavailable;\s*SetTaskChecksEnabled\(enabled\);\s*_permissionHint\.Visibility = enabled \? Visibility\.Collapsed : Visibility\.Visible;'

foreach ($locale in @('en', 'ru')) {
    $path = Join-Path $app "Strings/$locale/Additional.resw"
    [xml]$resources = Get-Content -LiteralPath $path -Raw
    foreach ($key in @('ChecklistReadOnly', 'ChecklistPremiumRequired', 'ChecklistMarkForbidden', 'ChecklistActionFailed')) {
        $resource = $resources.SelectSingleNode("/root/data[@name='$key']/value")
        if ($null -eq $resource -or [string]::IsNullOrWhiteSpace($resource.InnerText)) { throw "$locale resource $key is missing." }
    }
}
Write-Output 'PASS: checklist permission and failure resources exist in English and Russian.'
