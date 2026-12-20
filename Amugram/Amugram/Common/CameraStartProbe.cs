using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Amugram.Common
{
    internal static class CameraStartProbe
    {
        public static async Task<bool> WaitAsync(Func<int> frames, Func<bool> current, TimeSpan timeout)
        {
            var elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < timeout)
            {
                if (!current()) return false;
                if (frames() > 0) return current();
                await Task.Delay(100);
            }
            return current() && frames() > 0;
        }
    }
}

