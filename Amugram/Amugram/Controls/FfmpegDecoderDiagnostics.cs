using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Amugram.Controls
{
    public static class FfmpegDecoderDiagnostics
    {
        private const int MaxConfigurationBytes = 192;
        private const int MaxStatusLength = 320;

        public static string ProbeHevcDecoder()
        {
            try
            {
                var decoder = avcodec_find_decoder_by_name("hevc");
                var configuration = ReadConfiguration(avcodec_configuration());
                var status = decoder == IntPtr.Zero ? "HEVC decoder missing" : "HEVC decoder found";
                if (!string.IsNullOrEmpty(configuration))
                {
                    status += "; libavcodec " + configuration;
                }

                return Limit(status, MaxStatusLength);
            }
            catch (Exception ex)
            {
                return Limit("HEVC probe failed: " + ex.GetType().Name, MaxStatusLength);
            }
        }

        private static string ReadConfiguration(IntPtr configuration)
        {
            if (configuration == IntPtr.Zero) return string.Empty;

            var bytes = new byte[MaxConfigurationBytes];
            var length = 0;
            while (length < bytes.Length)
            {
                var value = Marshal.ReadByte(configuration, length);
                if (value == 0) break;
                bytes[length++] = value;
            }

            var decoded = Encoding.UTF8.GetString(bytes, 0, length);
            var safe = new StringBuilder(decoded.Length);
            var previousWasSpace = false;
            foreach (var character in decoded)
            {
                var value = char.IsControl(character) ? ' ' : character;
                if (char.IsWhiteSpace(value)) value = ' ';
                if (value == ' ' && previousWasSpace) continue;
                safe.Append(value);
                previousWasSpace = value == ' ';
            }

            return safe.ToString().Trim();
        }

        private static string Limit(string value, int maximumLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maximumLength) return value ?? string.Empty;
            return value.Substring(0, maximumLength);
        }

        [DllImport("avcodec-58.dll", EntryPoint = "avcodec_find_decoder_by_name", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr avcodec_find_decoder_by_name([MarshalAs(UnmanagedType.LPStr)] string name);

        [DllImport("avcodec-58.dll", EntryPoint = "avcodec_configuration", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr avcodec_configuration();
    }
}
