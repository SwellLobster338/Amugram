#pragma once
#include "VoipVideoSourceGroup.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipVideoSourceGroup : VoipVideoSourceGroupT<VoipVideoSourceGroup>
    {
        VoipVideoSourceGroup() = default;

        VoipVideoSourceGroup(hstring const& semantics, Windows::Foundation::Collections::IVectorView<int32_t> const& sourceIds);
        hstring Semantics();
        void Semantics(hstring value);
        Windows::Foundation::Collections::IVectorView<int32_t> SourceIds();
        void SourceIds(Windows::Foundation::Collections::IVectorView<int32_t> value);
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipVideoSourceGroup : VoipVideoSourceGroupT<VoipVideoSourceGroup, implementation::VoipVideoSourceGroup>
    {
    };
}
