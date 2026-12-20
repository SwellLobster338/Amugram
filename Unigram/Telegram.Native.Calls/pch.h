#pragma once

// abseil is using some C++ features that were deprecated in C++17.
// Since we build with warning as errors. The following preprocessor
// variables make STL to not emit the warnings.
#define _SILENCE_CXX17_OLD_ALLOCATOR_MEMBERS_DEPRECATION_WARNING
#define _SILENCE_ALL_CXX17_DEPRECATION_WARNINGS

#include <unknwn.h>

#include <winrt/base.h>

#if defined(_M_ARM) && defined(TGCALLS_W10M_AUDIO_ONLY)
// Windows SDK / C++/WinRT 2.0.190620.2 has a known circular declaration bug:
// Windows.Foundation.0.h calls impl::wait_for before Windows.Foundation.h
// provides its definition. Forward-declare it before any Foundation projection.
namespace winrt::impl
{
    template <typename Async>
    auto wait_for(Async const& async, Windows::Foundation::TimeSpan const& timeout);
}
#endif

#include <winrt/Windows.ApplicationModel.DataTransfer.h>
#include <winrt/Windows.Data.Json.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Graphics.h>
#include <winrt/Windows.Media.h>
#include <winrt/Windows.Networking.Sockets.h>
#include <winrt/Windows.Security.Cryptography.h>
#include <winrt/Windows.Storage.Streams.h>
#include <winrt/Windows.UI.Core.h>
#include <winrt/Windows.UI.Xaml.Controls.Primitives.h>
#include <winrt/Windows.UI.Xaml.Controls.h>
#include <winrt/Windows.UI.Xaml.Interop.h>
#include <winrt/Windows.UI.Xaml.Markup.h>
#include <winrt/Windows.UI.Xaml.h>
#include <winrt/Windows.Web.Http.Headers.h>
#include <winrt/Windows.Web.Http.h>

#include <winrt/Windows.ApplicationModel.Core.h>
#include <winrt/Windows.ApplicationModel.h>

#undef small

#include "winrt/Telegram.Native.Calls.h"

template<typename R, typename T>
inline std::vector<R> vector_to_unmanaged(winrt::Windows::Foundation::Collections::IVector<T> source)
{
    return std::vector<R>(begin(source), end(source));
};

template<typename R, typename T>
inline std::vector<R> vector_to_unmanaged(winrt::Windows::Foundation::Collections::IVectorView<T> source)
{
    return std::vector<R>(begin(source), end(source));
};
