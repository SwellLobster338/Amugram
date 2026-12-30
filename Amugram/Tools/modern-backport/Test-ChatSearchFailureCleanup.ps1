$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSearchViewModel.cs') -Raw
if ($source -notmatch 'collection\.Dispose\(\);\s+Items = null;\s+SelectedItem = null;') {
    throw 'Failed search must clear the disposed collection.'
}
Write-Output 'PASS: failed search clears disposed collection'

if ($source -notmatch 'catch \(Exception error\)\s*\{\s*StartupDiagnostics\.Trace\("chat\.search\.pagination\.error') {
    throw 'Search pagination must handle request failures.'
}
Write-Output 'PASS: search pagination handles request failures'
