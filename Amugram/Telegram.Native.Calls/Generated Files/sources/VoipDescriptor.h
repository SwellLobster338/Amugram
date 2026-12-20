#pragma once
#include "VoipDescriptor.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipDescriptor : VoipDescriptorT<VoipDescriptor>
    {
        VoipDescriptor() = default;

        hstring Version();
        void Version(hstring value);
        hstring CustomParameters();
        void CustomParameters(hstring value);
        double InitializationTimeout();
        void InitializationTimeout(double value);
        double ReceiveTimeout();
        void ReceiveTimeout(double value);
        Windows::Foundation::Collections::IVector<uint8_t> PersistentState();
        void PersistentState(Windows::Foundation::Collections::IVector<uint8_t> value);
        Windows::Foundation::Collections::IVector<Telegram::Native::Calls::VoipCallServer> Servers();
        void Servers(Windows::Foundation::Collections::IVector<Telegram::Native::Calls::VoipCallServer> value);
        Windows::Foundation::Collections::IVector<uint8_t> EncryptionKey();
        void EncryptionKey(Windows::Foundation::Collections::IVector<uint8_t> value);
        bool IsOutgoing();
        void IsOutgoing(bool value);
        bool EnableP2p();
        void EnableP2p(bool value);
        hstring AudioInputId();
        void AudioInputId(hstring value);
        hstring AudioOutputId();
        void AudioOutputId(hstring value);
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipDescriptor : VoipDescriptorT<VoipDescriptor, implementation::VoipDescriptor>
    {
    };
}
