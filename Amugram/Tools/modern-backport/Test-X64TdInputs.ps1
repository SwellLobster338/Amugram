#requires -Version 7.2
[CmdletBinding()]
param([string]$InputDirectory,[switch]$Create,[switch]$CheckAssetsOnly,[string]$ManifestPath)
$ErrorActionPreference = 'Stop'
$assets = Join-Path $PSScriptRoot 'td-x64-producer'
$assetHashes = [ordered]@{
  'td-x64.patch'='27EC102F7955F87B47920590C91BFAD21E63D461B7300964715FFC938EBA9038'
  'mime/extension_to_mime_type.cpp'='B56A87C9408B9E714793DADD2DBC1B0DB8F67D770C94A1B0807EA31643DC81FA'
  'mime/mime_type_to_extension.cpp'='6A177C9036285CFEB2DA156F79F874B069A37B397F967A7F81C593651FD5F0A5'
  'patches/EnableUWPSupport.patch'='781F050555BBCCD79D54CF7C67DE241F9C78E4BC56158CCAE0B486C36629D45D'
  'patches/0001-Prevent-invalid-inclusions-when-HAVE_-is-set-to-0.patch'='750B9542CB55E6328CCA01D3CA997F1373B9530AFA95E04213168676936E7BFA'
  'patches/0002-android-build-mingw.patch'='86C1191E94C4E12759608517FAFB3257C2E1BD27FC8D32042526CEE64B4B2C56'
  'patches/add_debug_postfix_on_mingw.patch'='7AFEB9E6755857BC3256A072D6B091AB9330D926460127CF67B733ACB2C228BB'
  'patches/cmake_dont_build_more_than_needed.patch'='A51534A0A26593B305B209C87CCFC5BA38D3D35370DEEDA10DCFC407F12CA3AF'
}
foreach($entry in $assetHashes.GetEnumerator()) {
  $path = Join-Path $assets $entry.Key
  if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.Value) { throw "TD build asset mismatch: $($entry.Key)" }
}
if ($CheckAssetsOnly) { "PASS: pinned TD build assets."; return }
if (!$InputDirectory) { throw "InputDirectory required." }
$dir = (Resolve-Path -LiteralPath $InputDirectory).Path
$files = [ordered]@{}
foreach($name in 'Telegram.Td.dll','Telegram.Td.winmd','Telegram.Td.pri','libcrypto-1_1-x64.dll','libssl-1_1-x64.dll','zlib1.dll') {
  $path = Join-Path $dir $name
  if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing TD output: $name" }
  if ($name.EndsWith('.dll')) {
    $stream = [IO.File]::OpenRead($path)
    $reader = [IO.BinaryReader]::new($stream)
    try {
      if ($reader.ReadUInt16() -ne 0x5a4d) { throw "Invalid PE: $name" }
      $stream.Position = 0x3c
      $pe = $reader.ReadInt32()
      if ($pe -lt 0x40 -or $pe -gt $stream.Length - 96) { throw "Invalid PE offset: $name" }
      $stream.Position = $pe
      if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) { throw "Not x64: $name" }
      $stream.Position = $pe + 24
      if ($reader.ReadUInt16() -ne 0x20b) { throw "Not PE32+: $name" }
      $stream.Position = $pe + 24 + 70
      if (($reader.ReadUInt16() -band 0x1000) -eq 0) { throw "Not AppContainer: $name" }
    } finally { $reader.Dispose() }
  }
  $files[$name] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
}
$expected = [ordered]@{
  Schema=1; Architecture='x64'; WindowsSdkVersion='10.0.18362.0'
  TdRevision='bc9c263e2bfee06aaab41e82db51a103376030bc'
  VcpkgPatchRevision='5ddd7f02689b7c5aab78711d77f61db5d2e5e79c'
  Assets=$assetHashes; Files=$files
}
$manifest = if ($ManifestPath) { $ManifestPath } else { Join-Path $dir 'td-inputs-x64.json' }
if ($Create) {
  if (Test-Path -LiteralPath $manifest) { throw 'TD manifest already exists.' }
  $expected | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifest -Encoding utf8
} else {
  $actual = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json -AsHashtable
  if ($actual.Count -ne $expected.Count -or $actual.Schema -ne 1 -or $actual.Architecture -ne 'x64' -or
      $actual.WindowsSdkVersion -ne $expected.WindowsSdkVersion -or $actual.TdRevision -ne $expected.TdRevision -or
      $actual.VcpkgPatchRevision -ne $expected.VcpkgPatchRevision) { throw 'TD provenance mismatch.' }
  foreach($group in 'Assets','Files') {
    if ($actual[$group].Count -ne $expected[$group].Count) { throw "TD manifest count mismatch: $group" }
    foreach($key in $expected[$group].Keys) {
      if ($actual[$group][$key] -ne $expected[$group][$key]) { throw "TD manifest hash mismatch: $key" }
    }
  }
}
'PASS: x64 TD input hashes and AppContainer architecture.'
