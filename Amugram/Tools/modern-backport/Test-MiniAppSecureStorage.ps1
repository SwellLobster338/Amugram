$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Common/MiniAppSecureStorage.cs') -Raw
$project = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj') -Raw
$winmd = 'C:/Program Files (x86)/Windows Kits/10/UnionMetadata/10.0.18362.0/Windows.winmd'
if (!(Test-Path -LiteralPath $winmd)) { throw 'Windows SDK 10.0.18362.0 union WinMD is missing.' }
$bytes = [IO.File]::ReadAllBytes($winmd)
$metadata = [Text.Encoding]::Unicode.GetString($bytes) + [Text.Encoding]::ASCII.GetString($bytes)
if (!$metadata.Contains('DataProtectionProvider') -or !$metadata.Contains('Windows.Security.Cryptography.DataProtection')) { throw 'Windows SDK 18362 WinMD lacks DataProtectionProvider.' }
foreach ($token in @('DataProtectionProvider("LOCAL=user")', 'ProtectAsync(clearBuffer)', 'UnprotectAsync(protectedBuffer)', 'SaveAsync(long userId, long botId, string key, string value)', 'GetAsync(long userId, long botId, string key)', 'ClearAsync(long userId, long botId)', 'MaximumItemsPerBot = 10', 'store.Remove(key)', 'if (value == null)', 'store.Count >= MaximumItemsPerBot', 'store.Count > MaximumItemsPerBot', 'private static readonly SemaphoreSlim Gate', 'await Gate.WaitAsync()', 'finally { Gate.Release(); }', 'MoveAndReplaceAsync(destination)', 'RenameAsync(destinationName, NameCollisionOption.FailIfExists)', 'CryptographicBuffer.EncodeToBase64String(protectedBuffer)', 'ApplicationData.Current.LocalFolder')) {
    if (!$source.Contains($token)) { throw "Missing encrypted Mini App storage contract: $token" }
}
if (!$project.Contains('<Compile Include="Common\MiniAppSecureStorage.cs" />')) { throw 'Encrypted Mini App storage helper is not included in the UWP project.' }
if ($source.Contains('FileIO.WriteTextAsync(temporary, jsonText')) { throw 'Secure storage must never write plaintext JSON.' }
if ($source.Contains('Trace') -or $source.Contains('Logger')) { throw 'Secure storage must not log keys or values.' }
$readStart = $source.IndexOf('private static async Task<JsonObject> ReadProtectedAsync(')
$readEnd = $source.IndexOf('private static async Task WriteProtectedAtomicallyAsync(', $readStart)
if ($readStart -lt 0 -or $readEnd -lt 0) { throw 'Encrypted Mini App storage read boundary is missing.' }
$readBody = $source.Substring($readStart, $readEnd - $readStart)
if (!$readBody.Contains('await provider.UnprotectAsync(protectedBuffer)') -or $readBody.Contains('catch (Exception)')) { throw 'Secure storage must surface profile-key/decryption failure instead of reporting an empty value.' }
if ($source.Contains('can_restore') -or $source.Contains('restore_key')) { throw 'LOCAL=user storage cannot claim key restore support.' }
if (!$source.Contains('user profile is reset or the device') -or !$source.Contains('Unprotect failures propagate')) { throw 'LOCAL=user restore limitations must remain explicit.' }
Write-Output 'PASS: Mini App secure storage encryption, item limit, scope and atomic persistence source contracts. Runtime recovery remains unverified.'
