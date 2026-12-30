$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Communities/CommunityViewModel.cs'
$source = [System.IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Get-MethodBody([string]$Signature) {
    $start = $source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method signature: $Signature" }

    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing method body: $Signature" }

    $depth = 0
    $state = 'Code'
    $index = $open
    while ($index -lt $source.Length) {
        $character = $source[$index]
        $next = if ($index + 1 -lt $source.Length) { $source[$index + 1] } else { [char]0 }

        switch ($state) {
            'Code' {
                if ($character -eq '/' -and $next -eq '/') {
                    $state = 'LineComment'
                    $index++
                }
                elseif ($character -eq '/' -and $next -eq '*') {
                    $state = 'BlockComment'
                    $index++
                }
                elseif ($character -eq '@' -and $next -eq '"') {
                    $state = 'VerbatimString'
                    $index++
                }
                elseif ($character -eq '"') {
                    $state = 'String'
                }
                elseif ($character -eq "'") {
                    $state = 'Char'
                }
                elseif ($character -eq '{') {
                    $depth++
                }
                elseif ($character -eq '}') {
                    $depth--
                    if ($depth -eq 0) {
                        return $source.Substring($open + 1, $index - $open - 1)
                    }
                }
            }
            'LineComment' {
                if ($character -eq "`n") { $state = 'Code' }
            }
            'BlockComment' {
                if ($character -eq '*' -and $next -eq '/') {
                    $state = 'Code'
                    $index++
                }
            }
            'String' {
                if ($character -eq '\') { $index++ }
                elseif ($character -eq '"') { $state = 'Code' }
            }
            'VerbatimString' {
                if ($character -eq '"' -and $next -eq '"') { $index++ }
                elseif ($character -eq '"') { $state = 'Code' }
            }
            'Char' {
                if ($character -eq '\') { $index++ }
                elseif ($character -eq "'") { $state = 'Code' }
            }
        }

        $index++
    }

    throw "Unbalanced method body: $Signature"
}

function Normalize([string]$Text) {
    return [regex]::Replace($Text, '\s+', ' ')
}

function Require([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function Require-Contains([string]$Text, [string]$Pattern, [string]$Message) {
    Require ([regex]::IsMatch((Normalize $Text), $Pattern)) $Message
}

function Require-Order([string]$Text, [string]$First, [string]$Second, [string]$Message) {
    $normalized = Normalize $Text
    $firstIndex = $normalized.IndexOf($First, [StringComparison]::Ordinal)
    $secondIndex = $normalized.IndexOf($Second, [StringComparison]::Ordinal)
    Require ($firstIndex -ge 0 -and $secondIndex -gt $firstIndex) $Message
}

$navigate = Get-MethodBody 'public override Task OnNavigatedToAsync('
$leave = Get-MethodBody 'public override Task OnNavigatedFromAsync('
$request = Get-MethodBody 'private void RequestFullInfo()'
$loadFailure = Get-MethodBody 'private void HandleFullInfoLoadFailure('
$noAccess = Get-MethodBody 'private void ShowNoAccess()'
$retry = Get-MethodBody 'private void RetryExecute()'
$communityUpdate = Get-MethodBody 'public void Handle(UpdateCommunity update)'
$fullInfoUpdate = Get-MethodBody 'public void Handle(UpdateCommunityFullInfo update)'
$save = Get-MethodBody 'private async void SaveNameExecute()'

# Switching community IDs clears the previous community view before data is loaded.
Require-Contains $navigate 'CommunityId != communityId' 'Navigation must detect a changed community ID.'
Require-Contains $navigate 'CommunityId = communityId' 'Navigation must retain the requested community ID.'
Require-Contains $navigate 'FullInfo = null' 'A new community must not show the previous community full-info rows.'

# Re-entering the same ID can miss an evicted TDLib cache while the view model
# still holds old rows. Clear those rows before starting a request so a late
# failure can publish an error and expose Retry instead of leaving IsLoading set.
$fullInfoLookupIndex = $navigate.IndexOf('var fullInfo = ProtoService.GetCommunityFull(communityId)', [StringComparison]::Ordinal)
Require ($fullInfoLookupIndex -ge 0) 'Navigation must query the current TDLib full-info cache.'
$fullInfoLookup = $navigate.Substring($fullInfoLookupIndex)
Require-Order $fullInfoLookup 'if (fullInfo != null)' 'FullInfo = fullInfo' 'Cached full info must remain the fast path.'
Require-Order $fullInfoLookup 'else' 'FullInfo = null' 'A cache miss must clear retained full-info rows before reloading.'
Require-Order $fullInfoLookup 'FullInfo = null' 'IsLoading = true' 'A cache miss must clear retained rows before showing the loader.'
Require-Order $fullInfoLookup 'IsLoading = true' 'RequestFullInfo()' 'A cache miss must start the guarded request after entering loading state.'

# Page exit and new navigation invalidate in-flight load callbacks.
Require-Contains $leave '_isActive = false' 'Leaving the page must make callbacks stale.'
Require-Contains $leave '_loadGeneration\+\+' 'Leaving the page must invalidate current full-info requests.'
Require-Order $request 'if (!_isActive)' 'ProtoService.Send' 'A request must not be sent after the page becomes inactive.'
Require-Contains $loadFailure '_isActive \|\| id != CommunityId \|\| generation != _loadGeneration' 'Late failures must be rejected when inactive, for another community, or from an older request.'

# Losing access clears sensitive rows and cannot expose a retry action.
Require-Contains $noAccess '_loadGeneration\+\+' 'Access loss must invalidate pending requests.'
Require-Order $noAccess 'FullInfo = null' 'CommunityNoAccess' 'Access loss must clear rows before publishing the access error.'
Require-Contains $communityUpdate '!update.Community.HaveAccess' 'Community updates must detect rights loss.'
Require-Contains $communityUpdate 'ShowNoAccess\(\)' 'Rights loss must clear the full-info state.'
Require-Contains $fullInfoUpdate 'CommunityFullInfo == null' 'A null full-info update must not leave the page in an endless loading state.'
Require-Contains $fullInfoUpdate 'CommunityLoadError' 'An unexpected empty full-info update must expose retryable error state.'

# Retry is available only after a failed load and starts the same guarded request path.
Require-Contains $source 'Community\?\.HaveAccess != false && FullInfo == null && !IsLoading' 'Retry must be unavailable without access, after success, or while loading.'
Require-Contains $retry 'if \(!CanRetry\)' 'Retry must re-check its command predicate at execution time.'
Require-Contains $retry 'RequestFullInfo\(\)' 'Retry must use the guarded full-info request path.'
Require-Order $loadFailure 'Community.HaveAccess' 'CommunityLoadError' 'A late generic error must preserve the no-access error when rights were revoked during loading.'

# Rename responses must be tied to the initiating community and operation.
Require-Contains $save 'var communityId = CommunityId' 'Rename must capture its target community before awaiting TDLib.'
Require-Contains $save 'communityId != CommunityId \|\| generation != _saveGeneration' 'A stale rename response must not overwrite another page operation.'

'PASS: Community lifecycle guards preserve the selected ID, clear retained rows on same-ID cache misses, ignore stale page/request results, clear state on rights loss, keep retry bounded, and reject late generic errors.'
