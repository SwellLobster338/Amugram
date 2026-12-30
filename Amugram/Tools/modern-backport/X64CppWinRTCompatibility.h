#pragma once
#if defined(_M_X64)
#include <unknwn.h>
#include <winrt/base.h>
// Match the forward declaration used by the ARM build for C++/WinRT 2.0.190620.2.
namespace winrt::impl
{
    template <typename Async>
    auto wait_for(Async const& async, Windows::Foundation::TimeSpan const& timeout);
}
#endif