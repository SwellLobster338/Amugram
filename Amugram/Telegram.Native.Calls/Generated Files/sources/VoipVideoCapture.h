#pragma once
#include "VoipVideoCapture.g.h"
#include "VoipCaptureBase.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipVideoCapture : VoipVideoCaptureT<VoipVideoCapture, Telegram::Native::Calls::implementation::VoipCaptureBase>
    {
        VoipVideoCapture() = default;

        VoipVideoCapture(hstring const& id);
        void SwitchToDevice(hstring const& deviceId);
        void SetPreferredAspectRatio(float aspectRatio);
        void SetRotation(int32_t degrees);
        void SetOutput(Telegram::Native::Calls::VoipVideoOutputSink const& sink);
        bool FocusAt(float normalizedX, float normalizedY);
        int32_t CapturedFrameCount();
        int32_t CapturedWidth();
        int32_t CapturedHeight();
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipVideoCapture : VoipVideoCaptureT<VoipVideoCapture, implementation::VoipVideoCapture>
    {
    };
}
