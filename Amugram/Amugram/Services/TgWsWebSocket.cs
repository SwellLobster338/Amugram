// RFC6455 binary transport for the Flowseal direct-IP route. No event subscriptions.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Amugram.Services
{
    internal sealed class TgWsWebSocket : IDisposable
    {
        private readonly TgWsTlsTransport _transport = new TgWsTlsTransport();
        private readonly SemaphoreSlim _sendGate = new SemaphoreSlim(1);
        private readonly byte[] _readBuffer = new byte[8192];
        private int _readOffset, _readCount, _disposed;
        private int _remaining, _messageBytes;
        private bool _frameFinal, _fragmented;
        internal sealed class Result { public int Count; public bool EndOfMessage, Closed; }
        internal static string[] Hosts(int dc, bool test, string domain)
        {
            dc = dc == 203 ? 2 : dc;
            if (!test && (dc == 2 || dc == 4))
                return new[] { "149.154.167.220", domain };
            return new[] { domain };
        }
        public async Task ConnectAsync(string host, string domain, string path, CancellationToken cancel)
        {
            await _transport.ConnectAsync(host, domain, cancel);
            var keyBytes = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(keyBytes);
            var key = Convert.ToBase64String(keyBytes);
            var request = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.1\r\nHost: " + domain +
                "\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nOrigin: https://web.telegram.org\r\nSec-WebSocket-Key: " + key +
                "\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Protocol: binary\r\n\r\n");
            Amugram.Common.StartupDiagnostics.Stage("TG WS Proxy: WebSocket upgrading " + domain);
            await _transport.Output.WriteAsync(request, 0, request.Length, cancel);
            await _transport.Output.FlushAsync(cancel);
            var header = new List<byte>();
            while (true)
            {
                header.Add(await ByteAsync(cancel));
                if (header.Count > 16384) throw new InvalidDataException("WebSocket HTTP header limit");
                int n = header.Count;
                if (n >= 4 && header[n-4] == 13 && header[n-3] == 10 && header[n-2] == 13 && header[n-1] == 10) break;
            }
            var lines = Encoding.ASCII.GetString(header.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            var status = lines[0].Split(' ');
            if (status.Length < 2 || status[1] != "101") throw new IOException("WebSocket upgrade: " + lines[0]);
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines.Skip(1))
            {
                int colon = line.IndexOf(':');
                if (colon > 0) headers[line.Substring(0, colon).Trim()] = line.Substring(colon + 1).Trim();
            }
            string accept;
            using (var sha = SHA1.Create())
                accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            if (!headers.TryGetValue("Sec-WebSocket-Accept", out var actual) || actual != accept ||
                !headers.TryGetValue("Upgrade", out var upgrade) || !upgrade.Equals("websocket", StringComparison.OrdinalIgnoreCase) ||
                !headers.TryGetValue("Connection", out var connection) || !connection.Split(',').Any(x => x.Trim().Equals("Upgrade", StringComparison.OrdinalIgnoreCase)) ||
                !headers.TryGetValue("Sec-WebSocket-Protocol", out var protocol) || protocol != "binary" ||
                headers.ContainsKey("Sec-WebSocket-Extensions"))
                throw new InvalidDataException("Invalid WebSocket upgrade response");
        }
        private async Task<byte> ByteAsync(CancellationToken cancel)
        {
            if (_readOffset == _readCount)
            {
                _readCount = await _transport.Input.ReadAsync(_readBuffer, 0, _readBuffer.Length, cancel);
                _readOffset = 0;
                if (_readCount == 0) throw new EndOfStreamException("WebSocket EOF");
            }
            return _readBuffer[_readOffset++];
        }
        private async Task<int> ReadAsync(byte[] target, int offset, int count, CancellationToken cancel)
        {
            if (_readOffset < _readCount)
            {
                int take = Math.Min(count, _readCount - _readOffset);
                Buffer.BlockCopy(_readBuffer, _readOffset, target, offset, take); _readOffset += take; return take;
            }
            int n = await _transport.Input.ReadAsync(target, offset, count, cancel);
            if (n == 0) throw new EndOfStreamException("WebSocket EOF");
            return n;
        }
        public Task SendAsync(byte[] data, CancellationToken cancel) => SendFrameAsync(2, data, cancel);
        private async Task SendFrameAsync(int opcode, byte[] data, CancellationToken cancel)
        {
            if (data.Length > TgWsProtocol.MaxPacket) throw new InvalidDataException("WebSocket send limit");
            await _sendGate.WaitAsync(cancel);
            try
            {
                var mask = new byte[4]; using (var random = RandomNumberGenerator.Create()) random.GetBytes(mask);
                int header = data.Length < 126 ? 2 : data.Length <= 65535 ? 4 : 10;
                var frame = new byte[header + 4 + data.Length];
                frame[0] = (byte)(0x80 | opcode);
                if (header == 2) frame[1] = (byte)(0x80 | data.Length);
                else if (header == 4) { frame[1] = 0xfe; frame[2] = (byte)(data.Length >> 8); frame[3] = (byte)data.Length; }
                else { frame[1] = 0xff; for (int i = 0; i < 8; i++) frame[2+i] = (byte)((ulong)data.Length >> (56-i*8)); }
                Buffer.BlockCopy(mask, 0, frame, header, 4);
                for (int i = 0; i < data.Length; i++) frame[header+4+i] = (byte)(data[i] ^ mask[i%4]);
                await _transport.Output.WriteAsync(frame, 0, frame.Length, cancel);
                await _transport.Output.FlushAsync(cancel);
            }
            finally { _sendGate.Release(); }
        }
        public async Task<Result> ReceiveAsync(byte[] buffer, CancellationToken cancel)
        {
            if (buffer.Length == 0) throw new ArgumentException("Empty receive buffer");
            while (true)
            {
                if (_remaining != 0)
                {
                    int n = await ReadAsync(buffer, 0, Math.Min(buffer.Length, _remaining), cancel);
                    _remaining -= n;
                    bool end = _remaining == 0 && _frameFinal;
                    if (end) { _fragmented = false; _messageBytes = 0; }
                    return new Result { Count = n, EndOfMessage = end };
                }
                byte first = await ByteAsync(cancel), second = await ByteAsync(cancel);
                bool fin = (first & 0x80) != 0; int opcode = first & 15;
                if ((first & 0x70) != 0 || (second & 0x80) != 0) throw new InvalidDataException("Invalid server WebSocket frame");
                ulong size = (ulong)(second & 127);
                if (size == 126) { size = (ulong)(await ByteAsync(cancel)) << 8 | await ByteAsync(cancel); if (size < 126) throw new InvalidDataException("Noncanonical WebSocket length"); }
                else if (size == 127)
                {
                    size = 0; for (int i = 0; i < 8; i++) size = (size << 8) | await ByteAsync(cancel);
                    if (size < 65536 || size > TgWsProtocol.MaxPacket) throw new InvalidDataException("WebSocket frame limit");
                }
                if (size > TgWsProtocol.MaxPacket) throw new InvalidDataException("WebSocket frame limit");
                if (opcode >= 8)
                {
                    if (!fin || size > 125 || (opcode != 8 && opcode != 9 && opcode != 10) || opcode == 8 && size == 1)
                        throw new InvalidDataException("Invalid WebSocket control frame");
                    var payload = new byte[(int)size];
                    for (int i = 0; i < payload.Length; i++) payload[i] = await ByteAsync(cancel);
                    if (opcode == 8) { await SendFrameAsync(8, payload, cancel); return new Result { Closed = true }; }
                    if (opcode == 9) await SendFrameAsync(10, payload, cancel);
                    continue;
                }
                if (opcode == 2 && !_fragmented) _messageBytes = 0;
                else if (opcode != 0 || !_fragmented) throw new InvalidDataException("Unexpected WebSocket continuation/type");
                _messageBytes += (int)size;
                if (_messageBytes > TgWsProtocol.MaxPacket) throw new InvalidDataException("WebSocket message limit");
                _remaining = (int)size; _frameFinal = fin; _fragmented = !fin;
                if (_remaining == 0)
                {
                    if (fin) { _fragmented = false; _messageBytes = 0; }
                    return new Result { EndOfMessage = fin };
                }
            }
        }
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0) _transport.Dispose();
        }
    }
}
