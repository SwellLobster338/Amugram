#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'
$root = Join-Path ([IO.Path]::GetTempPath()) ('AmugramRecoveryTest-' + [guid]::NewGuid().ToString('N'))
$repo = Join-Path $root 'repo'
$backup = Join-Path $root 'backup'
$paths = @(
    'Amugram/Amugram/Controls/Messages/MessageBubble.Rich.cs',
    'Amugram/Amugram/Views/Popups/ForwardTopicPicker.cs',
    'Amugram/Amugram/Views/Popups/GiftMarketPopup.cs',
    'Amugram/Amugram/Views/Popups/CreateStoryPopup.cs',
    'Amugram/Amugram/Views/ForumTopicsPage.xaml.cs',
    'Amugram/Amugram/ViewModels/Communities/CommunityViewModel.cs',
    'Amugram/Amugram/Controls/Cells/ChatCell.xaml.cs',
    'Amugram/Amugram/ViewModels/DialogViewModel.Messages.cs'
)
function Get-TestHash([byte[]]$bytes) { [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) }
$original = [Text.Encoding]::UTF8.GetBytes('original')
$temporary = [Text.Encoding]::UTF8.GetBytes('temporary')
try {
    [IO.Directory]::CreateDirectory($backup) | Out-Null
    $entries = @()
    for ($i = 0; $i -lt $paths.Count; $i++) {
        $path = Join-Path $repo $paths[$i]
        [IO.Directory]::CreateDirectory((Split-Path $path -Parent)) | Out-Null
        [IO.File]::WriteAllBytes($path, $temporary)
        [IO.File]::WriteAllBytes((Join-Path $backup "$i.bak"), $original)
        $entries += @{ Index = $i; Path = $paths[$i]; OriginalHash = Get-TestHash $original; BuildHash = Get-TestHash $temporary }
    }
    @{ RepositoryRoot = (Resolve-Path $repo).Path; Files = $entries } | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $backup 'manifest.json')
    & $build -RepositoryRoot $repo -RestoreBackup $backup
    foreach ($path in $paths) {
        if ([IO.File]::ReadAllText((Join-Path $repo $path)) -ne 'original') { throw 'Restoration failed.' }
    }
    [IO.File]::WriteAllText((Join-Path $repo $paths[0]), 'user edit')
    $refused = $false
    try { & $build -RepositoryRoot $repo -RestoreBackup $backup }
    catch { $refused = $true }
    if (-not $refused -or [IO.File]::ReadAllText((Join-Path $repo $paths[0])) -ne 'user edit') { throw 'Changed source was not protected.' }
    # A corrupt backup must be rejected before any source is written.
    [IO.File]::WriteAllText((Join-Path $repo $paths[0]), 'temporary')
    [IO.File]::WriteAllText((Join-Path $backup '7.bak'), 'corrupt')
    $refused = $false
    try { & $build -RepositoryRoot $repo -RestoreBackup $backup }
    catch { $refused = $true }
    if (-not $refused) { throw 'Corrupt backup was accepted.' }
    foreach ($path in $paths) {
        $expected = if ($path -eq $paths[0]) { 'temporary' } else { 'original' }
        if ([IO.File]::ReadAllText((Join-Path $repo $path)) -ne $expected) { throw 'Rejected restore changed a source.' }
    }
    Write-Output 'ARM build recovery checks passed.'
}
finally {
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    $fullRoot = [IO.Path]::GetFullPath($root)
    if ($fullRoot.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $fullRoot)) {
        [IO.Directory]::Delete($fullRoot, $true)
    }
}
