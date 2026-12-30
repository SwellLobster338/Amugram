$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$source = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\TgWsProxyService.cs")
$start = $source.IndexOf('namespace Amugram.Services')
$end = $source.IndexOf('        private sealed class BridgeConnection')
$source = $source.Substring($start,$end-$start) + @'
        private sealed class BridgeConnection : IDisposable
        {
            private readonly System.Net.Sockets.TcpClient socket;
            private readonly TaskCompletionSource<bool> ended = new TaskCompletionSource<bool>();
            public BridgeConnection(System.Net.Sockets.TcpClient s,byte[] secret){socket=s;}
            public Task RunAsync(){return ended.Task;}
            public void Dispose(){socket.Dispose();ended.TrySetResult(true);}
        }
    }
}
'@
$stubs = [IO.File]::ReadAllText("$PSScriptRoot\LifecycleStubs.cs.txt")
Add-Type -TypeDefinition ('using System.Net; using System.Net.Sockets; using Telegram.Td.Api; using Amugram.Common; using Windows.Networking; using Windows.Networking.Sockets; using Windows.Security.Cryptography; using Windows.Storage;' + $stubs + $source)
[WsLifecycleTests]::Run()

