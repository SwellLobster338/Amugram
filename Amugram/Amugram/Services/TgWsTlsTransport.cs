// TLS adapter for Windows 10 Mobile; certificate validation remains enabled.
using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Networking;
using Windows.Networking.Sockets;

namespace Amugram.Services
{
    internal sealed class TgWsTlsTransport : IDisposable
    {
        private readonly StreamSocket _socket = new StreamSocket();
        internal Stream Input, Output;
        public async Task ConnectAsync(string host, string domain, CancellationToken cancel)
        {
            _socket.Control.NoDelay = true;
            using (cancel.Register(() => Dispose()))
            {
                StartupDiagnosticsStage("TCP connecting " + host);
                await _socket.ConnectAsync(new HostName(host), "443", SocketProtectionLevel.PlainSocket).AsTask(cancel);
                StartupDiagnosticsStage("TCP connected " + host + "; TLS authenticating " + domain);
                await _socket.UpgradeToSslAsync(SocketProtectionLevel.Tls12, new HostName(domain)).AsTask(cancel);
                StartupDiagnosticsStage("TLS authenticated " + domain);
                cancel.ThrowIfCancellationRequested();
                Input = _socket.InputStream.AsStreamForRead();
                Output = _socket.OutputStream.AsStreamForWrite();
            }
        }
        private static void StartupDiagnosticsStage(string stage) => Amugram.Common.StartupDiagnostics.Stage("TG WS Proxy: " + stage);
        public void Dispose() { _socket.Dispose(); }
    }
}
