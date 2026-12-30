$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs'
$source = [IO.File]::ReadAllText([IO.Path]::GetFullPath($path))
$start = $source.IndexOf('private async void InitializeReady()', [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'InitializeReady not found.' }
$open = $source.IndexOf('{', $start)
$depth = 1
$end = $open + 1
while ($depth -gt 0 -and $end -lt $source.Length) {
    if ($source[$end] -eq '{') { $depth++ }
    elseif ($source[$end] -eq '}') { $depth-- }
    $end++
}
if ($depth -ne 0) { throw 'InitializeReady braces are unbalanced.' }
$method = $source.Substring($start, $end - $start)
$markers = @(
    '_ = GetChatListAsync(new ChatListMain(), 0, 20);',
    'var me = await SendAsync(new GetMe()) as User;',
    'TDLib.Ready.bootstrap.myId.applied:',
    'TDLib.Ready.bootstrap.user.applied:',
    'TDLib.Ready.bootstrap.complete:'
)
$position = -1
foreach ($marker in $markers) {
    $next = $method.IndexOf($marker, [StringComparison]::Ordinal)
    if ($next -le $position) { throw "Startup timing marker missing or out of order: $marker" }
    $position = $next
}
if (!$method.Contains('OnResult(new UpdateOption("my_id", new OptionValueInteger(me.Id)));') -or !$method.Contains('OnResult(new UpdateUser(me));') -or !$method.Contains('UpdateVersion();')) { throw 'Ready bootstrap behavior was changed.' }
'PASS: Ready still starts cached chat loading before GetMe and retains account updates/version; bounded diagnostic stages bracket the bootstrap operations.'
