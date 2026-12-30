$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Common/MiniAppDeviceStorage.cs') -Raw
$project = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj') -Raw
foreach ($token in @('MaximumScopeBytes = 5 * 1024 * 1024', 'SaveAsync(long userId, long botId, Uri origin', 'GetAsync(long userId, long botId, Uri origin', 'ClearAsync(long userId, long botId, Uri origin', 'userId.ToString', 'botId.ToString', 'SHA256.Create()', 'private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1)', 'await Gate.WaitAsync()', 'finally { Gate.Release(); }', 'IsValidKey(key)', 'MaximumKeyLength = 1024', 'char.IsControl', 'if (value == null)', 'store.Remove(key)', 'Encoding.UTF8.GetByteCount(serialized)', 'value != null && Encoding.UTF8.GetByteCount(value) > MaximumScopeBytes', 'MoveAndReplaceAsync(destination)', 'RenameAsync(destinationName, NameCollisionOption.FailIfExists)', 'DeleteScopeFileAsync(scope)', 'ApplicationData.Current.LocalFolder', 'Windows.Storage.Streams.UnicodeEncoding.Utf8', 'JsonObject.TryParse')) {
    if (!$source.Contains($token)) { throw "Missing Mini App device storage contract: $token" }
}
if (!$project.Contains('<Compile Include="Common\MiniAppDeviceStorage.cs" />')) { throw 'Mini App device storage helper is not included in the UWP project.' }
if ($source.Contains('PasswordVault') -or $source.Contains('CredentialLocker')) { throw 'Mini App device storage must not be described or implemented as secure storage.' }
if ($source.Contains('ConcurrentDictionary') -or $source.Contains('origin.GetComponents')) { throw 'Mini App device storage quota and locking must not expand per origin.' }
$largeValue = 'x' * (1024 * 1024 + 1)
if ([Text.Encoding]::UTF8.GetByteCount($largeValue) -le 1024 * 1024 -or [Text.Encoding]::UTF8.GetByteCount($largeValue) -ge 5 * 1024 * 1024) { throw 'The >1 MiB value fixture must remain within the 5 MiB scope quota.' }
$getStart = $source.IndexOf('public static async Task<string> GetAsync(')
$getEnd = $source.IndexOf('public static async Task<bool> ClearAsync(', $getStart)
if ($getStart -lt 0 -or $getEnd -lt 0) { throw 'Mini App device storage get boundary is missing.' }
$getBody = $source.Substring($getStart, $getEnd - $getStart)
if ($getBody.Contains('catch (Exception)')) { throw 'GetAsync must propagate read/storage errors after releasing the global gate.' }
Write-Output 'PASS: Mini App device storage scope, validation, size limit and atomic persistence source contracts. Runtime behavior remains unverified.'
