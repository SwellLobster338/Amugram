using System;
using System.Diagnostics;
using Windows.Media.Playback;

namespace Amugram.Common
{
    // Arguments are limited to fixed stages and numeric platform metadata.
    // Never pass paths, URLs, exception messages or story/user identifiers.
    internal static class StoryPlaybackTrace
    {
        internal enum Stage
        {
            PlatformOpened, PlatformFailed, PlatformTimeout,
            DirectStart, DirectOpened, DirectInvalidDimensions, DirectFailed,
            DirectTimeout, DirectException, DirectUnavailable,
            SoftwareStart, SoftwareFirstFrame, SoftwareFailed
        }

        [Conditional("DEBUG"), Conditional("AMUGRAM_DIAGNOSTICS")]
        internal static void Record(Stage stage, MediaPlayer player = null,
            MediaPlayerFailedEventArgs failure = null, Exception exception = null)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            uint width = 0, height = 0;
            string state = "unknown";
            try
            {
                if (player != null)
                {
                    var session = player.PlaybackSession;
                    width = session.NaturalVideoWidth;
                    height = session.NaturalVideoHeight;
                    state = session.PlaybackState.ToString();
                }
            }
            catch (Exception) { }
            var error = failure == null ? 0 : (int)failure.Error;
            var hr = failure?.ExtendedErrorCode?.HResult ?? exception?.HResult ?? 0;
            MediaTrace.Write("stories.playback." + stage,
                "width=" + width + ",height=" + height + ",state=" + state +
                ",error=" + error + ",hr=0x" + hr.ToString("X8"));
#endif
        }
    }
}
