#pragma once
namespace Amugram { namespace Venetium {
public delegate void WebEventHandler(Platform::String^ origin, Platform::String^ type, Platform::String^ json);
public delegate void StartupFailedHandler();
public ref class MiniAppView sealed {
public:
    MiniAppView();
    static void SetApplicationSuspended(bool suspended);
    property Windows::UI::Xaml::UIElement^ Root { Windows::UI::Xaml::UIElement^ get(); }
    property bool MemoryPressureFailure { bool get(); }
    void Navigate(Platform::String^ url, Platform::String^ origin);
    void SendEvent(Platform::String^ type, Platform::String^ json);
    void PermissionReply(int id, bool granted);
    void Close();
    event WebEventHandler^ WebEvent;
    event StartupFailedHandler^ StartupFailed;
internal:
    static MiniAppView^ current_;
    void Deliver(Platform::String^ origin, Platform::String^ type, Platform::String^ json);
    void DeliverFailure();
private:
    unsigned long long handle_;
    bool memoryPressureFailure_;
    Windows::UI::Xaml::UIElement^ root_;
};
} }
