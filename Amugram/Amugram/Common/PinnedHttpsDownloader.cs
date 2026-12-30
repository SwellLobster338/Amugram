using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Networking;
using Windows.Networking.Sockets;

namespace Amugram.Common
{
    // The caller owns the destination and must delete partial output on failure
    // and validate media.
    internal static class PinnedHttpsDownloader
    {
        internal static async Task<string> DownloadAsync(Uri uri, Stream destination, CancellationToken token)
        {
            if (uri == null || !uri.IsAbsoluteUri || uri.Scheme != "https" || uri.Port != 443 ||
                uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 || !destination.CanWrite ||
                !PinnedHttpRules.IsDnsName(uri.DnsSafeHost)) throw new InvalidDataException();
            var host = uri.DnsSafeHost;
            var target = uri.PathAndQuery;
            if (target.Length > 4096 || !target.StartsWith("/", StringComparison.Ordinal)) throw new InvalidDataException();
            foreach (char c in target) if (c < 33 || c > 126) throw new InvalidDataException();

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                var ct = timeout.Token;
                var pairs = await DatagramSocket.GetEndpointPairsAsync(new HostName(host), "443").AsTask(ct);
                string address = null;
                foreach (var pair in pairs)
                {
                    var candidate = pair.RemoteHostName?.CanonicalName;
                    // Ignore IPv6 entirely; never connect to an unvalidated address.
                    if (pair.RemoteHostName?.Type == HostNameType.Ipv6) continue;
                    if (!PinnedHttpRules.IsPublicIPv4(candidate)) throw new InvalidDataException();
                    if (address == null) address = candidate;
                }
                if (address == null) throw new InvalidDataException();

                using (var socket = new StreamSocket())
                using (ct.Register(() => socket.Dispose()))
                {
                    // Connect only to the numeric address. Upgrade before writing
                    // anything. No certificate errors are ignored.
                    await socket.ConnectAsync(new HostName(address), "443", SocketProtectionLevel.PlainSocket).AsTask(ct);
                    await socket.UpgradeToSslAsync(SocketProtectionLevel.Tls12, new HostName(host)).AsTask(ct);
                    var request = Encoding.ASCII.GetBytes("GET " + target + " HTTP/1.1\r\nHost: " + host +
                        "\r\nAccept: image/jpeg, image/png, video/mp4\r\nAccept-Encoding: identity\r\nConnection: close\r\n\r\n");
                    using (var output = socket.OutputStream.AsStreamForWrite())
                    {
                        await output.WriteAsync(request, 0, request.Length, ct);
                        await output.FlushAsync(ct);
                        using (var input = socket.InputStream.AsStreamForRead())
                        {
                            var header = new StringBuilder();
                            int state = 0;
                            var buffer = new byte[65536];
                            int extraOffset = 0, extraCount = 0;
                            while (state < 4)
                            {
                                int n = await input.ReadAsync(buffer, 0, 4096, ct);
                                if (n == 0) throw new EndOfStreamException();
                                int i = 0;
                                for (; i < n && state < 4; i++)
                                {
                                    if (header.Length >= PinnedHttpRules.MaxHeaderBytes) throw new InvalidDataException();
                                    char c = (char)buffer[i];
                                    if (c > 126 || c == 0) throw new InvalidDataException();
                                    header.Append(c);
                                    state = state == 0 ? (c == '\r' ? 1 : 0) :
                                        state == 1 ? (c == '\n' ? 2 : 0) :
                                        state == 2 ? (c == '\r' ? 3 : 0) : (c == '\n' ? 4 : 0);
                                }
                                if (state == 4) { extraOffset = i; extraCount = n - i; }
                            }
                            int remaining = PinnedHttpRules.ParseLength(header.ToString(), out var mime);
                            if (extraCount > remaining) throw new InvalidDataException();
                            if (extraCount > 0) await destination.WriteAsync(buffer, extraOffset, extraCount, ct);
                            remaining -= extraCount;
                            while (remaining > 0)
                            {
                                int read = await input.ReadAsync(buffer, 0, Math.Min(buffer.Length, remaining), ct);
                                if (read == 0) throw new EndOfStreamException();
                                await destination.WriteAsync(buffer, 0, read, ct);
                                remaining -= read;
                            }
                            return mime;
                        }
                    }
                }
            }
        }
    }
}
