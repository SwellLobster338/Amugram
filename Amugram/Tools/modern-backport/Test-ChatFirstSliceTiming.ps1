$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.cs') -Raw
foreach ($token in @('firstSliceStart', 'responseAt', 'chat.firstSlice totalMs=', '_slowFirstSliceSamples')) { if (-not $source.Contains($token)) { throw "Missing $token" } }
'First slice timing contract passed'