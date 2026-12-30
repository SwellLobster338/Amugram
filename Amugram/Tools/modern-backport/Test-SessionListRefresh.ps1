$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/LifetimeService.cs') -Raw
foreach ($token in @('var sessions = TLContainer.Current.GetSessions().ToArray()', 'ReferenceEquals(Items[i], sessions[i])', 'if (unchanged) return;', 'Items.ReplaceWith(sessions)', 'ActiveItem = session')) { if (-not $source.Contains($token)) { throw "Missing $token" } }
if ([regex]::Matches($source, 'RefreshSessionList\(\);').Count -ne 2) { throw 'Both update paths must preserve unchanged session lists' }
'Session list refresh contract passed'