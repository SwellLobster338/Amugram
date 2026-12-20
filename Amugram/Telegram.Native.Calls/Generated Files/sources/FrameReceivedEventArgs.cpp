#include "pch.h"
#include "FrameReceivedEventArgs.h"
#include "FrameReceivedEventArgs.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    int32_t FrameReceivedEventArgs::PixelWidth()
    {
        throw hresult_not_implemented();
    }
    int32_t FrameReceivedEventArgs::PixelHeight()
    {
        throw hresult_not_implemented();
    }
}
