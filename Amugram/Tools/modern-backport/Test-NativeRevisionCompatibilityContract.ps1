#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$repo = Join-Path $tempRoot ('amugram-provenance-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $repo | Out-Null
function Invoke-TestGit([string[]]$Arguments) {
    & git -c "safe.directory=$repo" -c user.name=ProvenanceTest -c user.email=test@example.invalid -C $repo @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Git failed: $Arguments" }
}
try {
    Invoke-TestGit @('init','--quiet')
    $managed = Join-Path $repo 'Amugram/Amugram/Views/Test.cs'
    New-Item -ItemType Directory -Path (Split-Path $managed) -Force | Out-Null
    Set-Content -LiteralPath $managed -Value 'initial'
    Invoke-TestGit @('add','.')
    Invoke-TestGit @('commit','--quiet','-m','initial')
    $initial = Invoke-TestGit @('rev-parse','HEAD')
    Set-Content -LiteralPath $managed -Value 'managed change'
    Invoke-TestGit @('add','.')
    Invoke-TestGit @('commit','--quiet','-m','managed')
    $managedRevision = Invoke-TestGit @('rev-parse','HEAD')
    & (Join-Path $PSScriptRoot 'Test-NativeRevisionCompatibility.ps1') -RepositoryRoot $repo -PreviousRevision $initial -CurrentRevision $managedRevision | Out-Null
    Set-Content -LiteralPath (Join-Path $repo 'native.cpp') -Value 'native change'
    Invoke-TestGit @('add','.')
    Invoke-TestGit @('commit','--quiet','-m','native')
    $nativeRevision = Invoke-TestGit @('rev-parse','HEAD')
    $rejected = $false
    try { & (Join-Path $PSScriptRoot 'Test-NativeRevisionCompatibility.ps1') -RepositoryRoot $repo -PreviousRevision $managedRevision -CurrentRevision $nativeRevision | Out-Null }
    catch { if ($_.Exception.Message -like 'Native output reuse requires rebuilding*') { $rejected = $true } else { throw } }
    if (!$rejected) { throw 'Native change was incorrectly accepted.' }
    $rejected = $false
    try { & (Join-Path $PSScriptRoot 'Test-NativeRevisionCompatibility.ps1') -RepositoryRoot $repo -PreviousRevision $nativeRevision -CurrentRevision $initial | Out-Null }
    catch { if ($_.Exception.Message -like 'Previous revision must be an ancestor*') { $rejected = $true } else { throw } }
    if (!$rejected) { throw 'Reverse revision was incorrectly accepted.' }
    'PASS: managed changes accepted, native changes and reverse revisions rejected.'
} finally {
    $resolved = (Resolve-Path -LiteralPath $repo).Path
    if ((Split-Path $resolved -Parent) -ine $tempRoot.TrimEnd('\','/') -or (Split-Path $resolved -Leaf) -notmatch '^amugram-provenance-test-[0-9a-f]{32}$') { throw 'Unexpected temporary path.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
