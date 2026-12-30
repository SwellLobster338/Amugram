using System;
using System.Collections.Generic;
using Telegram.Native.Calls;
using Telegram.Td.Api;

namespace TelegramCallsExample
{
    /// <summary>
    /// Call protocol and TDLib/native conversions for the ARM32 tgcalls engine.
    /// The protocol is always taken from the native engine that will actually
    /// consume CallStateReady.
    /// </summary>
    public static class CallProtocolFactory
    {
        public static CallProtocol CreateModern()
        {
            var protocol = VoipManager.Protocol;
            var versions = new List<string>();

            if (protocol != null && protocol.LibraryVersions != null)
            {
                foreach (var version in protocol.LibraryVersions)
                {
                    if (!string.IsNullOrEmpty(version))
                    {
                        versions.Add(version);
                    }
                }
            }

            return new CallProtocol(
                protocol.UdpP2p,
                protocol.UdpReflector,
                protocol.MinLayer,
                protocol.MaxLayer,
                versions.ToArray());
        }

        public static string GetPreferredLibraryVersion()
        {
            var protocol = VoipManager.Protocol;
            if (protocol != null && protocol.LibraryVersions != null)
            {
                foreach (var version in protocol.LibraryVersions)
                {
                    if (!string.IsNullOrEmpty(version))
                    {
                        return version;
                    }
                }
            }

            return string.Empty;
        }

        public static IList<VoipCallServer> CreateServers(IEnumerable<CallServer> servers)
        {
            var result = new List<VoipCallServer>();
            if (servers == null)
            {
                return result;
            }

            foreach (var server in servers)
            {
                VoipCallServerType type = null;

                var reflector = server.Type as CallServerTypeTelegramReflector;
                if (reflector != null)
                {
                    type = new VoipCallServerTypeTelegramReflector(ToHex(reflector.PeerTag), reflector.IsTcp);
                }
                else
                {
                    var webrtc = server.Type as CallServerTypeWebrtc;
                    if (webrtc != null)
                    {
                        type = new VoipCallServerTypeWebrtc(
                            webrtc.Username ?? string.Empty,
                            webrtc.Password ?? string.Empty,
                            webrtc.SupportsTurn,
                            webrtc.SupportsStun);
                    }
                }

                if (type == null)
                {
                    continue;
                }

                result.Add(new VoipCallServer(
                    server.Id,
                    server.IpAddress ?? string.Empty,
                    server.Ipv6Address ?? string.Empty,
                    server.Port,
                    type));
            }

            return result;
        }

        private static string ToHex(IList<byte> bytes)
        {
            if (bytes == null || bytes.Count == 0)
            {
                return string.Empty;
            }

            const string hex = "0123456789ABCDEF";
            var chars = new char[bytes.Count * 2];

            for (int i = 0; i < bytes.Count; i++)
            {
                var value = bytes[i];
                chars[i * 2] = hex[value >> 4];
                chars[i * 2 + 1] = hex[value & 0x0F];
            }

            return new string(chars);
        }
    }
}
