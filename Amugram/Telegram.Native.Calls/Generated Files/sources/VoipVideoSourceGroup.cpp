#include "pch.h"
#include "VoipVideoSourceGroup.h"
#include "VoipVideoSourceGroup.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipVideoSourceGroup::VoipVideoSourceGroup(hstring const& semantics, Windows::Foundation::Collections::IVectorView<int32_t> const& sourceIds)
    {
        throw hresult_not_implemented();
    }
    hstring VoipVideoSourceGroup::Semantics()
    {
        throw hresult_not_implemented();
    }
    void VoipVideoSourceGroup::Semantics(hstring value)
    {
        throw hresult_not_implemented();
    }
    Windows::Foundation::Collections::IVectorView<int32_t> VoipVideoSourceGroup::SourceIds()
    {
        throw hresult_not_implemented();
    }
    void VoipVideoSourceGroup::SourceIds(Windows::Foundation::Collections::IVectorView<int32_t> value)
    {
        throw hresult_not_implemented();
    }
}
