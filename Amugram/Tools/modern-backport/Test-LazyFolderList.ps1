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

$folderMatch = [regex]::Match($xaml, '<local:ChatsPage\s+x:Name="FolderList"(?<attributes>[\s\S]*?)/>')
Assert-That $folderMatch.Success 'The folder chats page must remain declared in XAML.'
Assert-That ($folderMatch.Groups['attributes'].Value -match 'x:Load="\{x:Bind IsFolderListLoaded, Mode=OneWay\}"') 'The folder chats page must start unloaded and use the explicit load flag.'
Assert-That ($code -match 'private bool _folderListLoaded;') 'The load flag must default false.'
Assert-That ($code -match 'public bool IsFolderListLoaded => _folderListLoaded;') 'The load flag must be exposed to compiled XAML bindings.'
Assert-That ($code -match 'private void EnsureFolderListView\(\)[\s\S]{0,280}_folderListLoaded = true;[\s\S]{0,140}NotifyPropertyChanged\(nameof\(IsFolderListLoaded\)\);[\s\S]{0,140}FolderPanel\.UpdateLayout\(\);') 'Explicit initialization must notify only the x:Load binding before layout accesses the materialized child.'
Assert-That ($code -match 'if \(show\)[\s\S]{0,100}EnsureFolderListView\(\);') 'Opening archives and chat folders must initialize the child before animation.'
$setFolder = [regex]::Match($code, 'private void SetFolder\(ChatList chatList\)(?<body>[\s\S]*?)public void ArchivedChats_Click').Groups['body'].Value
Assert-That ($setFolder -match 'else if \(!_folderListLoaded\)[\s\S]*?return;') 'Closing a folder before first use must not force its construction.'
Assert-That ($code -match 'if \(_folderListLoaded\) RefreshVisibleAvatarRows\(FolderList, file\);') 'File updates must skip the absent hidden list safely.'
Assert-That ($code -match 'return _folderListLoaded \? FolderList : null;') 'Background chat updates must not materialize the hidden list.'
Assert-That ($code -match 'if \(_folderListLoaded && folder\.SelectionMode != ListViewSelectionMode\.Multiple\)[\s\S]{0,80}FolderList\.SelectedItem2 = dialog;') 'Selection synchronization must touch the child only after it exists.'
Assert-That ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The app must retain the Windows 10 Mobile 15063 minimum.'

Write-Output "PASS: $script:checks lazy folder-list source checks; archive/folder access initializes it, and inactive update/selection paths are guarded. Source check only; no build or device run was performed."
