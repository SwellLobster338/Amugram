$ErrorActionPreference = 'Stop'

$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$protoPath = Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs'
$app = [IO.File]::ReadAllText([IO.Path]::GetFullPath($appPath))
$proto = [IO.File]::ReadAllText([IO.Path]::GetFullPath($protoPath))

$start = $app.IndexOf('public override async Task OnInitializeAsync(IActivatedEventArgs args)', [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'OnInitializeAsync is missing.' }
$open = $app.IndexOf('{', $start)
$depth = 1
for ($end = $open + 1; $depth -gt 0 -and $end -lt $app.Length; $end++) {
    if ($app[$end] -eq '{') { $depth++ }
    elseif ($app[$end] -eq '}') { $depth-- }
}
if ($depth -ne 0) { throw 'OnInitializeAsync has unbalanced braces.' }
$method = $app.Substring($start, $end - $start)

$required = @(
    'var lifetime = TLContainer.Current.Lifetime;',
    'var activeSession = lifetime.ActiveItem;',
    'var requestedSessionId = Toast.GetSession(args);',
    'lifetime.Items.FirstOrDefault(x => x.Id == requestedSessionId.Value) ?? activeSession',
    'var activeProtoService = activeSession?.ProtoService as ProtoService;',
    'activeProtoService?.InitializationTask ?? Task.CompletedTask',
    'await clientInitialization;',
    'Startup.tdlib.initialize.wait:session=',
    'Startup.tdlib.initialize.ready:session=')
foreach ($token in $required) {
    if (!$method.Contains($token)) { throw "Active-account startup gate missing: $token" }
}

if ($method.Contains('Task.WhenAll(TLContainer.Current.Lifetime.Items')) {
    throw 'Inactive session initialization still gates first navigation.'
}
if (!$proto.Contains('InitializationTask = Task.Run(() => InitializeCore(online));')) {
    throw 'Non-active ProtoService initialization is no longer independently started on a worker.'
}
if ($method.IndexOf('await clientInitialization;', [StringComparison]::Ordinal) -gt
    $method.IndexOf('await base.OnInitializeAsync(args);', [StringComparison]::Ordinal)) {
    throw 'The selected account must be ready before root navigation is created.'
}

Write-Output 'Startup waits for the activation-selected account only; inactive clients continue independent initialization.'
