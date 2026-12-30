#include "pch.h"

// DEFINE_GUID reserves storage for CLSID_YUV420Effect only in the translation unit that
// includes initguid.h ahead of it; every other one just gets the declaration. This is
// that translation unit — it used to be whichever one happened to reach the initguid.h
// that LoopbackCapture.h dragged in.
#include <initguid.h>

#include "VoipVideoOutputSink.h"
#if defined(_M_ARM) || defined(_M_X64)
#include <d3d11.h>
#include <dxgi.h>
#include <d2d1_3.h>
#include <windows.ui.composition.interop.h>
#endif
#if __has_include("VoipVideoOutputSink.g.cpp")
#include "VoipVideoOutputSink.g.cpp"
#endif

namespace winrt::Telegram::Native::Calls::implementation
{
#if defined(_M_ARM) || defined(_M_X64)
    static CompositionGraphicsDevice CreateW10mCompositionGraphicsDevice(Compositor const& compositor)
    {
        UINT flags = D3D11_CREATE_DEVICE_BGRA_SUPPORT;
        winrt::com_ptr<ID3D11Device> d3dDevice;
        winrt::com_ptr<ID3D11DeviceContext> d3dContext;
        D3D_FEATURE_LEVEL featureLevel{};

        HRESULT hr = D3D11CreateDevice(
            nullptr,
            D3D_DRIVER_TYPE_HARDWARE,
            nullptr,
            flags,
            nullptr,
            0,
            D3D11_SDK_VERSION,
            d3dDevice.put(),
            &featureLevel,
            d3dContext.put());

        if (FAILED(hr))
        {
            d3dDevice = nullptr;
            d3dContext = nullptr;
            winrt::check_hresult(D3D11CreateDevice(
                nullptr,
                D3D_DRIVER_TYPE_WARP,
                nullptr,
                flags,
                nullptr,
                0,
                D3D11_SDK_VERSION,
                d3dDevice.put(),
                &featureLevel,
                d3dContext.put()));
        }

        auto dxgiDevice = d3dDevice.as<IDXGIDevice>();

        winrt::com_ptr<ID2D1Factory1> d2dFactory;
        D2D1_FACTORY_OPTIONS options{};
        winrt::check_hresult(D2D1CreateFactory(
            D2D1_FACTORY_TYPE_MULTI_THREADED,
            __uuidof(ID2D1Factory1),
            &options,
            d2dFactory.put_void()));

        winrt::com_ptr<ID2D1Device> d2dDevice;
        winrt::check_hresult(d2dFactory->CreateDevice(dxgiDevice.get(), d2dDevice.put()));

        auto compositorInterop =
            compositor.as<ABI::Windows::UI::Composition::ICompositorInterop>();
        winrt::com_ptr<ABI::Windows::UI::Composition::ICompositionGraphicsDevice> deviceInterop;
        winrt::check_hresult(
            compositorInterop->CreateGraphicsDevice(d2dDevice.get(), deviceInterop.put()));

        return deviceInterop.as<CompositionGraphicsDevice>();
    }

    VoipVideoOutputSink::VoipVideoOutputSink(
        Compositor const& compositor,
        SpriteVisual const& visual,
        bool mirrored,
        bool uniformToFill)
        : m_sink(std::make_shared<VoipVideoOutput>(
            CreateW10mCompositionGraphicsDevice(compositor),
            visual,
            mirrored,
            uniformToFill))
    {
    }
#else
    VoipVideoOutputSink::VoipVideoOutputSink(CompositionGraphicsDevice const& device, SpriteVisual const& visual, bool mirrored, bool uniformToFill)
        : m_sink(std::make_shared<VoipVideoOutput>(device, visual, mirrored, uniformToFill))
    {
    }
#endif

    void VoipVideoOutputSink::Stop()
    {
        m_sink.reset();
        m_sink = nullptr;
    }

    bool VoipVideoOutputSink::IsMirrored()
    {
        return m_sink ? m_sink->m_mirrored.load() : false;
    }

    void VoipVideoOutputSink::IsMirrored(bool value)
    {
        if (m_sink)
        {
            m_sink->m_mirrored = value;
        }
    }

    int32_t VoipVideoOutputSink::PixelWidth()
    {
        return m_sink ? m_sink->m_pixelWidth.load() : 0;
    }

    int32_t VoipVideoOutputSink::PixelHeight()
    {
        return m_sink ? m_sink->m_pixelHeight.load() : 0;
    }

    std::shared_ptr<VoipVideoOutput> VoipVideoOutputSink::Sink()
    {
        return m_sink;
    }

    winrt::event_token VoipVideoOutputSink::FrameReceived(Windows::Foundation::TypedEventHandler<
        winrt::Telegram::Native::Calls::VoipVideoOutputSink,
        winrt::Telegram::Native::Calls::FrameReceivedEventArgs> const& value)
    {
        return m_sink ? m_sink->m_frameReceivedEventSource.add(value) : winrt::event_token{};
    }

    void VoipVideoOutputSink::FrameReceived(winrt::event_token const& token)
    {
        if (m_sink)
        {
            m_sink->m_frameReceivedEventSource.remove(token);
        }
    }
}
