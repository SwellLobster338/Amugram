using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Amugram.Common
{
    // Uses the already shipped FFmpeg 58/56 libraries. No call/native DLL changes.
    internal sealed class ManagedWebMDecoder : IDisposable
    {
        internal sealed class Packet { public int Offset, Length; }
        internal static List<Packet> ReadPackets(byte[] data)
        {
            var packets = new List<Packet>();
            bool vp9 = false;
            ReadElements(data, 0, data.Length, packets, ref vp9, 0);
            if (!vp9 || packets.Count == 0) throw new NotSupportedException("WebM VP9 packets unavailable");
            return packets;
        }

        private static ulong ReadInteger(byte[] data, ref int offset, int end, bool id)
        {
            if (offset >= end) throw new InvalidDataException("Truncated WebM element");
            int first = data[offset++], marker = 128, length = 1;
            while (length <= 8 && (first & marker) == 0) { marker >>= 1; length++; }
            if (length > 8 || offset + length - 1 > end) throw new InvalidDataException("Invalid WebM integer");
            ulong value = (ulong)(id ? first : first & (marker - 1));
            for (int i = 1; i < length; i++) value = (value << 8) | data[offset++];
            return value;
        }

        private static void ReadElements(byte[] data, int offset, int end, List<Packet> packets, ref bool vp9, int depth)
        {
            if (depth > 12) throw new InvalidDataException("WebM nesting limit");
            while (offset < end)
            {
                var id = ReadInteger(data, ref offset, end, true);
                var size = ReadInteger(data, ref offset, end, false);
                int next = offset + (int)Math.Min(size, (ulong)(end - offset));
                if (id == 0x18538067 || id == 0x1654AE6B || id == 0xAE || id == 0x1F43B675 || id == 0xA0)
                    ReadElements(data, offset, next, packets, ref vp9, depth + 1);
                else if (id == 0x86)
                {
                    if (System.Text.Encoding.UTF8.GetString(data, offset, next - offset) != "V_VP9") throw new NotSupportedException("Fallback requires VP9-only WebM");
                    vp9 = true;
                }
                else if (id == 0xA3 || id == 0xA1)
                {
                    int payload = offset;
                    ReadInteger(data, ref payload, next, false); // track number
                    if (payload + 3 > next) throw new InvalidDataException("Truncated WebM block");
                    if ((data[payload + 2] & 6) != 0) throw new NotSupportedException("Laced WebM block");
                    payload += 3;
                    packets.Add(new Packet { Offset = payload, Length = next - payload });
                }
                if (next <= offset) { offset = next; continue; }
                offset = next;
            }
        }

        private readonly object _gate = new object();
        private readonly byte[] _data, _output;
        private readonly List<Packet> _packets;
        private readonly int _width, _height;
        private readonly IntPtr[] _scaleOutput;
        private readonly int[] _scaleLines;
        private int _index;
        private IntPtr _codec, _packet, _frame, _scale, _pixels;
        private bool _disposed;

        public ManagedWebMDecoder(string path, int width, int height, CancellationToken cancellationToken = default(CancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (new FileInfo(path).Length > 4 * 1024 * 1024) throw new NotSupportedException("Sticker exceeds fallback size limit");
            _data = File.ReadAllBytes(path);
            cancellationToken.ThrowIfCancellationRequested();
            _packets = ReadPackets(_data);
            _width = width; _height = height;
            _output = new byte[width * height * 4];
            _scaleOutput = new IntPtr[4];
            _scaleLines = new[] { width * 4, 0, 0, 0 };
            try
            {
                var decoder = avcodec_find_decoder_by_name("vp9");
                if (decoder == IntPtr.Zero) throw new NotSupportedException("VP9 decoder unavailable");
                _codec = avcodec_alloc_context3(decoder);
                Check(avcodec_open2(_codec, decoder, IntPtr.Zero));
                _packet = av_packet_alloc(); _frame = av_frame_alloc();
                _pixels = Marshal.AllocHGlobal(_output.Length);
                _scaleOutput[0] = _pixels;
                if (_packet == IntPtr.Zero || _frame == IntPtr.Zero) throw new OutOfMemoryException();
            }
            catch { Dispose(); throw; }
        }

        public byte[] Next(bool loop, CancellationToken cancellationToken = default(CancellationToken))
        {
            lock (_gate)
            {
                if (_disposed) return null;
                for (int attempts = 0; attempts < 4; attempts++)
                {
                    if (cancellationToken.IsCancellationRequested) return null;
                    if (_index == _packets.Count)
                    {
                        if (!loop) return null;
                        _index = 0; avcodec_flush_buffers(_codec);
                    }
                    var packet = _packets[_index++];
                    av_packet_unref(_packet);
                    Check(av_new_packet(_packet, packet.Length));
                    // AVPacket's data follows buf + aligned int64 pts/dts.
                    var payload = Marshal.ReadIntPtr(_packet, 24);
                    Marshal.Copy(_data, packet.Offset, payload, packet.Length);
                    if (cancellationToken.IsCancellationRequested) return null;
                    Check(avcodec_send_packet(_codec, _packet));
                    if (cancellationToken.IsCancellationRequested) return null;
                    var result = avcodec_receive_frame(_codec, _frame);
                    if (result == -11) continue; // EAGAIN, another packet required
                    Check(result);
                    // Stable leading AVFrame fields from the shipped FFmpeg headers.
                    int dimensions = 9 * IntPtr.Size + 32;
                    int width = Marshal.ReadInt32(_frame, dimensions), height = Marshal.ReadInt32(_frame, dimensions + 4);
                    int format = Marshal.ReadInt32(_frame, dimensions + 12);
                    if (width <= 0 || height <= 0 || width > 4096 || height > 4096) throw new InvalidDataException("Invalid VP9 dimensions");
                    _scale = sws_getCachedContext(_scale, width, height, format, _width, _height, 28, 2, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (_scale == IntPtr.Zero) throw new NotSupportedException("VP9 pixel conversion unavailable");
                    int rows = sws_scale(_scale, _frame, IntPtr.Add(_frame, 8 * IntPtr.Size), 0, height,
                        _scaleOutput, _scaleLines);
                    av_frame_unref(_frame);
                    if (rows <= 0) throw new InvalidDataException("VP9 pixel conversion failed");
                    Marshal.Copy(_pixels, _output, 0, _output.Length);
                    return _output;
                }
                return null;
            }
        }

        private static void Check(int result) { if (result < 0) throw new InvalidDataException("FFmpeg error " + result); }
        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return; _disposed = true;
                if (_scale != IntPtr.Zero) sws_freeContext(_scale);
                if (_pixels != IntPtr.Zero) Marshal.FreeHGlobal(_pixels);
                if (_frame != IntPtr.Zero) av_frame_free(ref _frame);
                if (_packet != IntPtr.Zero) av_packet_free(ref _packet);
                if (_codec != IntPtr.Zero) avcodec_free_context(ref _codec);
            }
        }

        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr avcodec_find_decoder_by_name([MarshalAs(UnmanagedType.LPStr)] string name);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr avcodec_alloc_context3(IntPtr codec);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int avcodec_open2(IntPtr context, IntPtr codec, IntPtr options);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void avcodec_free_context(ref IntPtr context);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void avcodec_flush_buffers(IntPtr context);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int avcodec_send_packet(IntPtr context, IntPtr packet);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int avcodec_receive_frame(IntPtr context, IntPtr frame);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr av_packet_alloc();
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int av_new_packet(IntPtr packet, int size);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void av_packet_unref(IntPtr packet);
        [DllImport("avcodec-58.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void av_packet_free(ref IntPtr packet);
        [DllImport("avutil-56.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr av_frame_alloc();
        [DllImport("avutil-56.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void av_frame_unref(IntPtr frame);
        [DllImport("avutil-56.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void av_frame_free(ref IntPtr frame);
        [DllImport("swscale-5.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr sws_getCachedContext(IntPtr context, int iw, int ih, int format, int ow, int oh, int output, int flags, IntPtr sourceFilter, IntPtr targetFilter, IntPtr parameters);
        [DllImport("swscale-5.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int sws_scale(IntPtr context, IntPtr data, IntPtr lines, int y, int height, [In] IntPtr[] output, [In] int[] outputLines);
        [DllImport("swscale-5.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void sws_freeContext(IntPtr context);
    }
}
