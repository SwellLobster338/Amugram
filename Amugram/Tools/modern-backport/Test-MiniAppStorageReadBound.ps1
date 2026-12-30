#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Common/MiniAppDeviceStorage.cs') -Raw
$read = $s.Substring($s.IndexOf('private static async Task<JsonObject> ReadAsync'))
if ($read.IndexOf('GetBasicPropertiesAsync') -lt 0 -or
    $read.IndexOf('properties.Size > MaximumScopeBytes + 3UL') -lt 0 -or
    $read.IndexOf('properties.Size > MaximumScopeBytes + 3UL') -gt $read.IndexOf('FileIO.ReadTextAsync')) { throw 'Read must bound the file before allocating text.' }
$get = $s.Substring($s.IndexOf('public static async Task<string> GetAsync'))
$get = $get.Substring(0, $get.IndexOf('public static async Task<bool> ClearAsync'))
if (!$get.Contains('catch (IOException)') -or !$get.Contains('finally { Gate.Release(); }')) { throw 'Storage read failure must release gate and return no value.' }
Write-Output 'PASS: Mini App storage bounds local reads and handles damaged files.'
