using System.Numerics;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Common
{
    public static class DropShadowEx
    {
        public static Visual Attach(UIElement element, float radius, float opacity, CompositionClip clip = null)
        {
            // W10M/ARM performance mode:
            // keep a harmless child Visual so existing call sites can still set Size/
            // RelativeSizeAdjustment, but don't allocate a blurred DropShadow at all.
            var elementVisual = ElementCompositionPreview.GetElementVisual(element);
            var visual = elementVisual.Compositor.CreateSpriteVisual();
            visual.Size = Vector2.Zero;
            visual.Offset = Vector3.Zero;
            visual.Clip = clip;

            ElementCompositionPreview.SetElementChildVisual(element, visual);
            return visual;
        }
    }
}
