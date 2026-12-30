#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RepositoryRoot,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$PreviousRevision,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$CurrentRevision
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $RepositoryRoot).Path
& git -c "safe.directory=$root" -C $root merge-base --is-ancestor $PreviousRevision $CurrentRevision
if ($LASTEXITCODE -ne 0) { throw 'Previous revision must be an ancestor of the current revision.' }
$changes = @(& git -c "safe.directory=$root" -C $root diff --name-only --no-renames $PreviousRevision $CurrentRevision --)
if ($LASTEXITCODE -ne 0) { throw 'Cannot compare source revisions.' }
foreach ($path in $changes) {
    # Only managed application code and documentation can reuse native outputs.
    # Project files, scripts, native sources, resources and dependencies remain excluded.
    $managed = $path -cmatch '^Amugram/Amugram/(Views|ViewModels|Controls|Services|Common|Navigation|Converters|Collections|Entities|Selectors|Triggers)/[A-Za-z0-9_./ -]+\.(cs|xaml)$'
    $documentation = $path -cmatch '^(README\.md|Amugram/Tools/modern-backport/[A-Za-z0-9_ -]+\.md)$'
    if ((!$managed -and !$documentation) -or $path.Contains('..')) {
        throw "Native output reuse requires rebuilding after change: $path"
    }
}
"PASS: $($changes.Count) compatible source changes."
