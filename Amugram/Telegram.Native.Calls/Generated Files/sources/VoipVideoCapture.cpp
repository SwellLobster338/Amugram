#include "pch.h"
#include "VoipVideoCapture.h"
#include "VoipVideoCapture.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipVideoCapture::VoipVideoCapture(hstring const& id)
    {
        throw hresult_not_implemented();
    }
    void VoipVideoCapture::SwitchToDevice(hstring const& deviceId)
    {
        throw hresult_not_implemented();
    }
    void VoipVideoCapture::SetPreferredAspectRatio(float aspectRatio)
    {
        throw hresult_not_implemented();
    }
    void VoipVideoCapture::SetRotation(int32_t degrees)
    {
        throw hresult_not_implemented();
    }
    void VoipVideoCapture::SetOutput(Telegram::Native::Calls::VoipVideoOutputSink const& sink)
    {
        throw hresult_not_implemented();
    }
    bool VoipVideoCapture::FocusAt(float normalizedX, float normalizedY)
    {
        throw hresult_not_implemented();
    }
    int32_t VoipVideoCapture::CapturedFrameCount()
    {
        throw hresult_not_implemented();
    }
    int32_t VoipVideoCapture::CapturedWidth()
    {
        throw hresult_not_implemented();
    }
    int32_t VoipVideoCapture::CapturedHeight()
    {
        throw hresult_not_implemented();
    }
}
