// Embedded MTProto-to-WebSocket bridge; no desktop process, no warm connection pool.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Windows.Networking;
using Windows.Networking.Sockets;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Core;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Amugram.Services
{
    internal sealed class TgWsProxyService
    {
        private const string SecretKey = "TgWsProxy.Secret";
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1);
        private readonly object _sync = new object();
        private readonly HashSet<BridgeConnection> _connections = new HashSet<BridgeConnection>();
        private TcpListener _listener;
        private int _listenPort;
        private int _generation;
        private static string Secret
        {
            get
            {
                lock (typeof(TgWsProxyService))
                {
                    var values = ApplicationData.Current.LocalSettings.Values;
                    if (!(values[SecretKey] is string secret) || secret.Length != 32)
                    {
                        secret = CryptographicBuffer.EncodeToHexString(CryptographicBuffer.GenerateRandom(16));
                        values[SecretKey] = secret;
                    }
                    return secret;
                }
            }
        }
        public static bool IsBuiltIn(Proxy proxy) => proxy != null && proxy.Server == "127.0.0.1"
            && proxy.Port >= 24000 && proxy.Port < 44000 && proxy.Type is ProxyTypeMtproto mt
            && string.Equals(mt.Secret, "dd" + Secret, StringComparison.OrdinalIgnoreCase);
        private static readonly SemaphoreSlim EntryGate = new SemaphoreSlim(1);
        public static async Task EnsureEntryAsync(IProtoService proto)
        {
            await EntryGate.WaitAsync();
            try
            {
            var result = await proto.SendAsync(new GetProxies());
            if (!(result is AddedProxies list)) return;
            var embedded = list.Proxies.Where(p => IsBuiltIn(p.Proxy)).OrderByDescending(p => p.IsEnabled).ToArray();
            if (embedded.Length > 0)
            {
                foreach (var duplicate in embedded.Skip(1)) await proto.SendAsync(new RemoveProxy(duplicate.Id));
                return;
            }
            var response = await proto.SendAsync(new AddProxy(CreateEntry(proto.SessionId), false, string.Empty));
            if (response is Error error) throw new InvalidOperationException(error.Message);
            }
            finally { EntryGate.Release(); }
        }
        internal static Proxy CreateEntry(int sessionId)
        {
            string portKey = "TgWsProxy.Port." + sessionId;
            var values = ApplicationData.Current.LocalSettings.Values;
            int port = values[portKey] is int saved ? saved : 24000 + BitConverter.ToUInt16(CryptographicBuffer.GenerateRandom(2).ToArray(), 0) % 20000;
            values[portKey] = port;
            return new Proxy("127.0.0.1", port, new ProxyTypeMtproto("dd" + Secret));
        }
        // Query TDLib's committed enabled state. Switching away closes every socket.
        public async Task SynchronizeAsync(AddedProxies proxies, bool restart = false)
        {
            using (await LockAsync())
            {
                var active = proxies.Proxies.FirstOrDefault(p => p.IsEnabled && IsBuiltIn(p.Proxy));
                if (active == null) { Stop(); return; }
                if (!restart && _listener != null && _listenPort == active.Proxy.Port) return;
                Stop();
                int generation;
                lock (_sync) generation = _generation;
                var listener = new TcpListener(IPAddress.Loopback, active.Proxy.Port);
                try
                {
                    StartupDiagnostics.Stage("TG WS Proxy: binding loopback TCP");
                    listener.Start(12);
                    lock (_sync)
                    {
                        if (generation != _generation) throw new OperationCanceledException("Proxy stopped during bind");
                        _listener = listener;
                        _listenPort = active.Proxy.Port;
                    }
                    // Every accept and connection task observes its errors; Stop interrupts Accept.
                    // Socket continuations and AES must never inherit the XAML
                    // synchronization context from selecting a proxy in settings.
                    _ = Task.Run(() => AcceptLoopAsync(listener));
                    StartupDiagnostics.Stage("TG WS Proxy selected: listener started");
                }
                catch (Exception ex)
                {
                    listener.Stop();
                    throw new InvalidOperationException("Local TCP listener: " + ex.Message, ex);
                }
            }
        }
        private async Task<IDisposable> LockAsync()
        { await _gate.WaitAsync(); return new Release(_gate); }
        private sealed class Release : IDisposable
        { private readonly SemaphoreSlim _gate; public Release(SemaphoreSlim gate) { _gate = gate; } public void Dispose() { _gate.Release(); } }
        public void Stop()
        {
            BridgeConnection[] connections;
            TcpListener listener;
            lock (_sync)
            {
                ++_generation;
                listener = _listener; _listener = null; _listenPort = 0;
                connections = _connections.ToArray(); _connections.Clear();
            }
            if (listener != null) listener.Stop();
            foreach (var connection in connections) connection.Dispose();
        }
        private async Task AcceptLoopAsync(TcpListener listener)
        {
            try
            {
                while (true)
                {
                    var client = await listener.AcceptTcpClientAsync();
                    BridgeConnection connection;
                    lock (_sync)
                    {
                        if (listener != _listener || _connections.Count >= 24)
                        { client.Dispose(); continue; }
                        connection = new BridgeConnection(client, CryptographicBuffer.DecodeFromHexString(Secret).ToArray());
                        _connections.Add(connection);
                    }
                    _ = RunConnectionAsync(connection);
                }
            }
            catch (Exception ex)
            {
                lock (_sync)
                {
                    if (listener == _listener)
                    {
                        StartupDiagnostics.Failure(ex, "TG WS Proxy local accept");
                        _listener = null; _listenPort = 0;
                        listener.Stop();
                    }
                }
            }
        }
        private async Task RunConnectionAsync(BridgeConnection connection)
        {
            try { await connection.RunAsync(); }
            catch (Exception ex)
            {
                // Never log the init, secret or MTProto packet contents.
                StartupDiagnostics.Stage("TG WS Proxy connection ended: " + ex.GetType().Name + " HRESULT=" + ex.HResult);
            }
            finally { connection.Dispose(); lock (_sync) _connections.Remove(connection); }
        }

        private sealed class BridgeConnection : IDisposable
        {
            private readonly TcpClient _client;
            private readonly NetworkStream _stream;
            private readonly CancellationTokenRegistration _closeRegistration;
            private readonly byte[] _secret;
            private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
            private readonly object _wsGuard = new object();
            private TgWsWebSocket _ws;
            private TgWsProtocol _protocol;
            private int _disposed;
            private bool _receivedServerData;
            private readonly TaskCompletionSource<bool> _firstResponse = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private TgWsRoute _selectedRoute;
            private readonly System.Diagnostics.Stopwatch _elapsed = System.Diagnostics.Stopwatch.StartNew();
            private long _sentBytes, _receivedBytes;
            public BridgeConnection(TcpClient client, byte[] secret)
            {
                _client = client; _client.NoDelay = true; _secret = secret; _stream = client.GetStream();
                _closeRegistration = _cancel.Token.Register(() => client.Dispose());
            }
            private static Func<byte[], byte[]> Aes(byte[] key)
            {
                var provider = SymmetricKeyAlgorithmProvider.OpenAlgorithm(SymmetricAlgorithmNames.AesEcb);
                var cryptoKey = provider.CreateSymmetricKey(key.AsBuffer());
                return input => CryptographicEngine.Encrypt(cryptoKey, input.AsBuffer(), null).ToArray();
            }
            private static byte[] Hash(byte[] input) => HashAlgorithmProvider.OpenAlgorithm(HashAlgorithmNames.Sha256).HashData(input.AsBuffer()).ToArray();
            private async Task<byte[]> ReadExactAsync(int size)
            {
                var output = new byte[size]; int offset = 0;
                while (offset < size)
                {
                    var count = await _stream.ReadAsync(output, offset, size - offset, _cancel.Token);
                    if (count == 0) throw new EndOfStreamException();
                    offset += count;
                }
                return output;
            }
            public async Task RunAsync()
            {
                _cancel.CancelAfter(TimeSpan.FromSeconds(15));
                var init = await ReadExactAsync(64);
                StartupDiagnostics.Stage("TG WS Proxy: local MTProto init received");
                _protocol = new TgWsProtocol(init, _secret, Hash, Aes, count => CryptographicBuffer.GenerateRandom((uint)count).ToArray());
                _cancel.CancelAfter(Timeout.Infinite);
                _cancel.CancelAfter(TimeSpan.FromSeconds(60));
                var result = await ConnectRoutesAsync();
                var connected = result.Item2;
                var selectedRoute = result.Item1;
                _selectedRoute = selectedRoute;
                lock (_wsGuard)
                {
                    if (_disposed != 0) { connected.Dispose(); throw new OperationCanceledException(); }
                    _ws = connected;
                }
                _cancel.CancelAfter(Timeout.Infinite);
                try { await connected.SendAsync(_protocol.RelayInit, _cancel.Token); }
                catch
                {
                    if (!_cancel.IsCancellationRequested) TgWsRoutes.Rejected(_protocol, selectedRoute);
                    throw;
                }
                var outgoing = SendClientAsync(connected);
                var incoming = ReceiveServerAsync(connected);
                try
                {
                    using (var deadlineCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancel.Token))
                    {
                        var deadline = Task.Delay(TimeSpan.FromSeconds(15), deadlineCancellation.Token);
                        var first = await Task.WhenAny(_firstResponse.Task, outgoing, incoming, deadline);
                        deadlineCancellation.Cancel();
                        if (first == deadline && !_receivedServerData && !_cancel.IsCancellationRequested)
                        {
                            TgWsRoutes.Rejected(_protocol, selectedRoute);
                            throw new TimeoutException("WebSocket connected but MTProto server did not reply");
                        }
                    }
                    var completed = await Task.WhenAny(outgoing, incoming);
                    if (ReferenceEquals(completed, incoming) && !_receivedServerData && !_cancel.IsCancellationRequested)
                        TgWsRoutes.Rejected(_protocol, selectedRoute);
                    await completed; // Preserve the first read/write error instead of masking it with cleanup.
                }
                finally
                {
                    Dispose();
                    try { await Task.WhenAll(outgoing, incoming); }
                    catch (Exception) { /* Both loops are observed; the first failure is propagated above. */ }
                }
            }
            private async Task<Tuple<TgWsRoute, TgWsWebSocket, Exception>> TryRouteAsync(TgWsRoute route, CancellationToken cancel)
            {
                var candidate = new TgWsWebSocket();
                try
                {
                    using (var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                    {
                        attempt.CancelAfter(TimeSpan.FromSeconds(route.TimeoutSeconds));
                        using (attempt.Token.Register(() => candidate.Dispose()))
                        {
                        StartupDiagnostics.Stage("TG WS Proxy: WSS connecting " + route.Domain + " DC=" + _protocol.Dc + ",media=" + _protocol.Media);
                        await candidate.ConnectAsync(route.Host, route.Domain, _protocol.Test ? "/apiws_test" : "/apiws", attempt.Token);
                        }
                    }
                    return Tuple.Create<TgWsRoute, TgWsWebSocket, Exception>(route, candidate, null);
                }
                catch (Exception error)
                {
                    candidate.Dispose();
                    // Losing a race isn't evidence that the endpoint is unavailable.
                    if (!cancel.IsCancellationRequested)
                    {
                        TgWsRoutes.Rejected(_protocol, route);
                        StartupDiagnostics.Stage("TG WS Proxy route failed " + route.Domain + ": " + error.Message);
                    }
                    return Tuple.Create<TgWsRoute, TgWsWebSocket, Exception>(route, null, error);
                }
            }
            private async Task<Tuple<TgWsRoute, TgWsWebSocket, Exception>> ConnectRoutesAsync()
            {
                using (var race = CancellationTokenSource.CreateLinkedTokenSource(_cancel.Token))
                using (var routes = TgWsRoutes.For(_protocol).GetEnumerator())
                {
                    var pending = new List<Task<Tuple<TgWsRoute, TgWsWebSocket, Exception>>>();
                    Exception last = null;
                    try
                    {
                        while (true)
                        {
                            _cancel.Token.ThrowIfCancellationRequested();
                            while (pending.Count < 2 && routes.MoveNext()) pending.Add(TryRouteAsync(routes.Current, race.Token));
                            if (pending.Count == 0) throw last ?? new IOException("No Telegram WebSocket endpoint");
                            var completed = await Task.WhenAny(pending);
                            pending.Remove(completed);
                            var result = await completed;
                            if (result.Item2 != null) return result;
                            last = result.Item3;
                        }
                    }
                    finally
                    {
                        race.Cancel();
                        // Observe and close every losing connection, including one that
                        // finished successfully at the same time as the selected route.
                        foreach (var task in pending) _ = CloseLosingRouteAsync(task);
                    }
                }
            }
            private static async Task CloseLosingRouteAsync(Task<Tuple<TgWsRoute, TgWsWebSocket, Exception>> task)
            {
                try { var result = await task; CloseSocket(result.Item2); }
                catch (Exception error) { StartupDiagnostics.Stage("TG WS Proxy losing route: " + error.GetType().Name); }
            }

            private async Task SendClientAsync(TgWsWebSocket ws)
            {
                var pending = new byte[65536]; int used = 0;
                var readBuffer = new byte[32768];
                while (!_cancel.IsCancellationRequested)
                {
                    var count = await _stream.ReadAsync(readBuffer, 0, readBuffer.Length, _cancel.Token);
                    if (count == 0) return;
                    var plain = _protocol.DecryptClient(TgWsProtocol.Slice(readBuffer, 0, count));
                    if (used + plain.Length > TgWsProtocol.MaxPacket) throw new InvalidDataException("MTProto buffer limit");
                    if (used + plain.Length > pending.Length)
                        Array.Resize(ref pending, Math.Min(TgWsProtocol.MaxPacket, Math.Max(pending.Length * 2, used + plain.Length)));
                    System.Buffer.BlockCopy(plain, 0, pending, used, plain.Length); used += plain.Length;
                    int offset = 0, length;
                    while ((length = _protocol.PacketLength(pending, offset, used - offset)) != 0)
                    {
                        var output = _protocol.EncryptServer(TgWsProtocol.Slice(pending, offset, length));
                        await ws.SendAsync(output, _cancel.Token);
                        _sentBytes += output.Length;
                        offset += length;
                    }
                    if (offset != 0) { System.Buffer.BlockCopy(pending, offset, pending, 0, used - offset); used -= offset; }
                }
            }
            private async Task ReceiveServerAsync(TgWsWebSocket ws)
            {
                var buffer = new byte[32768]; int messageBytes = 0;
                while (!_cancel.IsCancellationRequested)
                {
                    var result = await ws.ReceiveAsync(buffer, _cancel.Token);
                    if (result.Closed) return;
                    messageBytes += result.Count;
                    if (messageBytes > TgWsProtocol.MaxPacket) throw new InvalidDataException("WebSocket message limit");
                    if (result.EndOfMessage) messageBytes = 0;
                    if (result.Count == 0) continue;
                    if (!_receivedServerData)
                    {
                        _receivedServerData = true;
                        _firstResponse.TrySetResult(true);
                        TgWsRoutes.Connected(_protocol, _selectedRoute);
                        StartupDiagnostics.Stage("TG WS Proxy first response: DC=" + _protocol.Dc + ",media=" + _protocol.Media + ",ms=" + _elapsed.ElapsedMilliseconds);
                    }
                    var output = _protocol.ReturnToClient(TgWsProtocol.Slice(buffer, 0, result.Count));
                    await _stream.WriteAsync(output, 0, output.Length, _cancel.Token);
                    _receivedBytes += output.Length;
                }
            }
            private static void CloseSocket(TgWsWebSocket ws)
            {
                if (ws == null) return;
                try { ws.Dispose(); } catch (Exception ex) { StartupDiagnostics.Stage("TG WS Proxy close: " + ex.GetType().Name); }
            }
            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
                if (_protocol != null)
                    StartupDiagnostics.Stage("TG WS Proxy transfer ended: DC=" + _protocol.Dc + ",media=" + _protocol.Media + ",up=" + Interlocked.Read(ref _sentBytes) + ",down=" + Interlocked.Read(ref _receivedBytes) + ",ms=" + _elapsed.ElapsedMilliseconds);
                TgWsWebSocket ws;
                lock (_wsGuard) { ws = _ws; _ws = null; }
                try { _cancel.Cancel(); } catch (Exception ex) { StartupDiagnostics.Stage("TG WS Proxy cancel: " + ex.GetType().Name); }
                CloseSocket(ws);
                try { _client.Dispose(); } catch (Exception ex) { StartupDiagnostics.Stage("TG WS Proxy TCP close: " + ex.GetType().Name); }
                _closeRegistration.Dispose();
            }
        }
    }
}
