// Protocol port of Flowseal/tg-ws-proxy, revision a232472c (MIT; see Assets/TgWsProxy/LICENSE.txt).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Amugram.Services
{
    internal sealed class TgWsCtr
    {
        private readonly Func<byte[], byte[]> _encrypt;
        private readonly byte[] _counter;
        private byte[] _block;
        private int _position = 16;
        public TgWsCtr(byte[] iv, Func<byte[], byte[]> encrypt) { _counter = (byte[])iv.Clone(); _encrypt = encrypt; }
        public byte[] Transform(byte[] input)
        {
            var output = new byte[input.Length];
            int offset = 0;
            while (_position < 16 && offset < input.Length)
                output[offset] = (byte)(input[offset++] ^ _block[_position++]);
            if (offset < input.Length)
            {
                int remaining = input.Length - offset;
                var counters = new byte[((remaining + 15) / 16) * 16];
                for (int i = 0; i < counters.Length; i += 16)
                {
                    Buffer.BlockCopy(_counter, 0, counters, i, 16);
                    for (int j = 15; j >= 0 && ++_counter[j] == 0; j--) { }
                }
                var stream = _encrypt(counters);
                for (int i = 0; i < remaining; i++) output[offset + i] = (byte)(input[offset + i] ^ stream[i]);
                _block = TgWsProtocol.Slice(stream, stream.Length - 16, 16);
                _position = (remaining - 1) % 16 + 1;
            }
            return output;
        }
    }

    internal sealed class TgWsProtocol
    {
        public const int MaxPacket = 4 * 1024 * 1024;
        public int Dc { get; private set; }
        public bool Media { get; private set; }
        public bool Test { get; private set; }
        public uint Tag { get; private set; }
        public byte[] RelayInit { get; private set; }
        private TgWsCtr _clientIn, _clientOut, _serverIn, _serverOut;
        public static byte[] Slice(byte[] input, int start, int length)
        { var b = new byte[length]; Buffer.BlockCopy(input, start, b, 0, length); return b; }
        private static uint UInt(byte[] data, int index)
        { return (uint)(data[index] | data[index + 1] << 8 | data[index + 2] << 16 | data[index + 3] << 24); }
        public TgWsProtocol(byte[] init, byte[] secret, Func<byte[], byte[]> hash,
            Func<byte[], Func<byte[], byte[]>> aes, Func<int, byte[]> random)
        {
            if (init.Length != 64 || secret.Length != 16) throw new InvalidDataException("Invalid MTProto init");
            var prekey = Slice(init, 8, 48);
            _clientIn = new TgWsCtr(Slice(prekey, 32, 16), aes(hash(Slice(prekey, 0, 32).Concat(secret).ToArray())));
            var reversed = prekey.Reverse().ToArray();
            _clientOut = new TgWsCtr(Slice(reversed, 32, 16), aes(hash(Slice(reversed, 0, 32).Concat(secret).ToArray())));
            var plain = _clientIn.Transform(init);
            Tag = UInt(plain, 56);
            if (Tag != 0xefefefef && Tag != 0xeeeeeeee && Tag != 0xdddddddd)
                throw new InvalidDataException("Unsupported MTProto transport or secret");
            int index = (short)(plain[60] | plain[61] << 8);
            Dc = Math.Abs(index); Media = index < 0; Test = Dc >= 10000;
            if (Test) Dc -= 10000;
            if (!(Dc >= 1 && Dc <= 5 || Dc == 203) || Test && Dc > 3)
                throw new InvalidDataException("Unsupported Telegram DC");
            byte[] relay;
            do { relay = random(64); }
            while (relay[0] == 0xef || UInt(relay, 0) == 0x44414548 || UInt(relay, 0) == 0x54534f50
                || UInt(relay, 0) == 0x20544547 || UInt(relay, 0) == 0xeeeeeeee
                || UInt(relay, 0) == 0xdddddddd || UInt(relay, 0) == 0x02010316 || UInt(relay, 4) == 0);
            _serverOut = new TgWsCtr(Slice(relay, 40, 16), aes(Slice(relay, 8, 32)));
            var reverseRelay = Slice(relay, 8, 48).Reverse().ToArray();
            _serverIn = new TgWsCtr(Slice(reverseRelay, 32, 16), aes(Slice(reverseRelay, 0, 32)));
            // Advance server stream over the entire init; only bytes 56..63 are replaced.
            Buffer.BlockCopy(plain, 56, relay, 56, 8);
            var encoded = _serverOut.Transform(relay);
            Buffer.BlockCopy(encoded, 56, relay, 56, 8);
            RelayInit = relay;
        }
        public string[] Domains()
        {
            var dc = Dc == 203 ? 2 : Dc;
            return Media ? new[] { "kws" + dc + "-1.web.telegram.org", "kws" + dc + ".web.telegram.org" }
                : new[] { "kws" + dc + ".web.telegram.org" };
        }
        public byte[] DecryptClient(byte[] data) => _clientIn.Transform(data);
        public byte[] EncryptServer(byte[] data) => _serverOut.Transform(data);
        public byte[] ReturnToClient(byte[] data) => _clientOut.Transform(_serverIn.Transform(data));

        public int PacketLength(byte[] data, int offset, int available)
        {
            int header, payload;
            if (Tag == 0xefefefef)
            {
                if (available < 1) return 0;
                int first = data[offset];
                if (first == 0x7f || first == 0xff)
                {
                    if (available < 4) return 0;
                    payload = (data[offset + 1] | data[offset + 2] << 8 | data[offset + 3] << 16) * 4;
                    header = 4;
                }
                else { payload = (first & 0x7f) * 4; header = 1; }
            }
            else
            {
                if (available < 4) return 0;
                payload = (int)(UInt(data, offset) & 0x7fffffff); header = 4;
            }
            if (payload <= 0 || payload > MaxPacket - header) throw new InvalidDataException("Invalid MTProto packet size");
            return available < payload + header ? 0 : payload + header;
        }
    }
}

