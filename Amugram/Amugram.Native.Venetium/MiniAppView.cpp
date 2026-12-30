
#include "MiniAppView.h"
#include "MiniHost.h"
#include <windows.h>
#include <cwchar>


using namespace Amugram::Venetium;
namespace {
void NativeFailureCallback(void*) {
    auto self = MiniAppView::current_;
    if (self) self->DeliverFailure();
}
void DeliverEvent(void* context, const wchar_t* origin, const wchar_t* type, const wchar_t* json) {
    auto self = MiniAppView::current_;
    if (self) self->Deliver(ref new Platform::String(origin), ref new Platform::String(type), ref new Platform::String(json));
}
}
MiniAppView^ MiniAppView::current_ = nullptr;
void MiniAppView::SetApplicationSuspended(bool suspended) {
    MiniSetApplicationSuspended(suspended);
}
MiniAppView::MiniAppView() {

    void* root = nullptr;
    handle_ = reinterpret_cast<uint64_t>(MiniCreate(&root, &DeliverEvent, &NativeFailureCallback, nullptr));
    if (!root || !handle_) {
        wchar_t message[80]{};
        swprintf_s(message, L"Venetium stage %d HRESULT 0x%08lX", MiniFailureStage(), static_cast<unsigned long>(MiniFailureResult()));
        throw Platform::Exception::CreateException(MiniFailureResult(), ref new Platform::String(message));
    }
    current_ = this;
    if (root) {
        root_ = reinterpret_cast<Windows::UI::Xaml::UIElement^>(root);
        static_cast<IUnknown*>(root)->Release();
    }
}
Windows::UI::Xaml::UIElement^ MiniAppView::Root::get() { return root_; }
bool MiniAppView::MemoryPressureFailure::get() { return memoryPressureFailure_; }
void MiniAppView::Navigate(Platform::String^ url, Platform::String^ origin) {
    if (url && origin) MiniNavigate(reinterpret_cast<void*>(handle_), url->Data(), origin->Data());
}
void MiniAppView::SendEvent(Platform::String^ type, Platform::String^ json) {
    if (type && json) MiniSend(reinterpret_cast<void*>(handle_), type->Data(), json->Data());
}
void MiniAppView::PermissionReply(int id, bool granted) {
    MiniPermissionReply(reinterpret_cast<void*>(handle_), id, granted);
}
void MiniAppView::Close() {
    MiniClose(reinterpret_cast<void*>(handle_));
    handle_ = 0;
    if (current_ == this) current_ = nullptr;
    root_ = nullptr;
}
void MiniAppView::Deliver(Platform::String^ origin, Platform::String^ type, Platform::String^ json) {
    WebEvent(origin, type, json);
}

void MiniAppView::DeliverFailure() {
    // Capture the reason before managed handlers close the native handle.
    memoryPressureFailure_ = MiniIsMemoryPressureFailure(reinterpret_cast<void*>(handle_));
    StartupFailed();
}
