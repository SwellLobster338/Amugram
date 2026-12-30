using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Amugram.Common
{
    internal static class PinnedHttpRules
    {
        internal const int MaxHeaderBytes = 16384;
        internal const int MaxBodyBytes = 32 * 1024 * 1024;

        // IPv4 only. Reject special-use ranges. IPv6 is deliberately unsupported.
        internal static bool IsPublicIPv4(string address)
        {
            if (!IPAddress.TryParse(address, out var ip) ||
                ip.AddressFamily != AddressFamily.InterNetwork || ip.ToString() != address) return false;
            var b = ip.GetAddressBytes();
            return b[0] > 0 && b[0] < 224 && b[0] != 10 && b[0] != 127 &&
                !(b[0] == 100 && b[1] >= 64 && b[1] <= 127) &&
                !(b[0] == 169 && b[1] == 254) &&
                !(b[0] == 172 && b[1] >= 16 && b[1] <= 31) &&
                !(b[0] == 192 && (b[1] == 0 || b[1] == 168 || (b[1] == 88 && b[2] == 99))) &&
                !(b[0] == 198 && (b[1] == 18 || b[1] == 19 || (b[1] == 51 && b[2] == 100))) &&
                !(b[0] == 203 && b[1] == 0 && b[2] == 113);
        }

        internal static bool IsDnsName(string host)
        {
            if (string.IsNullOrEmpty(host) || host.Length > 253 ||
                IPAddress.TryParse(host, out _) || host.IndexOf('.') < 0 ||
                host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var label in host.Split('.'))
                if (!Regex.IsMatch(label, @"\A[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\z",
                    RegexOptions.CultureInvariant)) return false;
            return true;
        }

        // Accept only a single explicit Content-Length and identity body.
        // Transfer-Encoding (including chunked) is rejected to avoid ambiguous framing.
        internal static int ParseLength(string header, out string mime)
        {
            mime = null;
            if (header == null || header.Length > MaxHeaderBytes ||
                !header.EndsWith("\r\n\r\n", StringComparison.Ordinal)) throw new InvalidDataException();
            var lines = header.Substring(0, header.Length - 4).Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length < 2 || (lines[0] != "HTTP/1.1 200 OK" && lines[0] != "HTTP/1.0 200 OK"))
                throw new InvalidDataException();
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                var line = lines[i];
                int colon = line.IndexOf(':');
                if (colon < 1 || !Regex.IsMatch(line.Substring(0, colon), @"\A[A-Za-z0-9!#$%&'*+.^_|~-]+\z") ||
                    line.IndexOfAny(new[] { '\r', '\n' }) >= 0) throw new InvalidDataException();
                var value = line.Substring(colon + 1).Trim(' ', '\t');
                foreach (char c in value) if (c < 32 || c > 126) throw new InvalidDataException();
                var name = line.Substring(0, colon);
                if (headers.ContainsKey(name)) throw new InvalidDataException();
                headers.Add(name, value);
            }
            if (headers.ContainsKey("Transfer-Encoding") || headers.ContainsKey("Content-Encoding") ||
                !headers.TryGetValue("Content-Length", out var length) ||
                !Regex.IsMatch(length, @"\A[0-9]{1,9}\z") ||
                !int.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ||
                count <= 0 || count > MaxBodyBytes || !headers.TryGetValue("Content-Type", out var contentType))
                throw new InvalidDataException();
            mime = contentType.Split(';')[0].Trim().ToLowerInvariant();
            if (mime != "image/jpeg" && mime != "image/png" && mime != "video/mp4") throw new InvalidDataException();
            return count;
        }
    }
}