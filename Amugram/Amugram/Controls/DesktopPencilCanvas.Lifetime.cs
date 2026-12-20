// Mobile lifetime adapter for Unigram 2738a528 PencilCanvas.
using Windows.UI.Xaml;

namespace Amugram.Controls.DesktopMedia
{
    public partial class PencilCanvas
    {
        private void InitializeMobileLifetime()
        {
            Unloaded += (s, e) =>
            {
                StopAnimations(); StopRecognition(); CancelPick(); _fillTimer?.Stop(); _recognitionTimer?.Stop(); Canvas?.ReleasePointerCaptures();
                _builders?.Clear(); _touches.Clear(); DisposeBlur(); _renderTarget?.Dispose(); _renderTarget = null;
                _needToCreateSizeDependentResources = true;
            };
            Loaded += (s, e) => { _needToCreateSizeDependentResources = true; Canvas?.Invalidate(); };
        }
    }
}
