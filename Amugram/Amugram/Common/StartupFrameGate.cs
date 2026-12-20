using System;
using System.Threading.Tasks;
using Windows.UI.Xaml.Media;

namespace Amugram.Common
{
    internal static class StartupFrameGate
    {
        public static async Task ShowAsync(Action activate)
        {
            // Never resume heavy startup inside the Rendering callback itself.
            var rendered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<object> handler = (sender, args) =>
            {
                StartupDiagnostics.Trace("Startup.firstFrame");
                StartupDiagnostics.UiPulse();
                rendered.TrySetResult(true);
            };
            CompositionTarget.Rendering += handler;
            try
            {
                activate();
                await rendered.Task;
            }
            finally
            {
                CompositionTarget.Rendering -= handler;
            }
        }
    }
}
