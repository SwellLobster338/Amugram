$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs') -Raw
foreach ($token in @('ForgetReplacedPhotoFiles(_chatsMap', 'ForgetReplacedPhotoFiles(_usersMap', 'file.Id == newSmall?.Id', 'file.Id == newBig?.Id', 'Remove(new KeyValuePair<int, long>(file.Id, owner))')) { if (-not $source.Contains($token)) { throw "Missing $token" } }
'Replaced avatar mapping contract passed'