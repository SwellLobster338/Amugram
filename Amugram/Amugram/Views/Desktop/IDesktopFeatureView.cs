using Windows.UI.Xaml;

namespace Amugram.Views.Desktop
{
    // HostedPage.Action bridge: retain Desktop's header command placement while
    // using the working Mobile navigation/back stack.
    public interface IDesktopFeatureView
    {
        UIElement HeaderAction { get; }
    }
}
