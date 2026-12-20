// Camera Lab COM sink. The parent supplies WebRTC/libyuv/frame logging adapters.
#pragma once
#include <windows.media.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mferror.h>
#include <wrl.h>
#include <mutex>
#include "LabNV12Layout.h"
using Microsoft::WRL::ComPtr;
using Microsoft::WRL::RuntimeClass;
using Microsoft::WRL::RuntimeClassFlags;
using Microsoft::WRL::ClassicCom;
using Microsoft::WRL::WinRtClassicComMix;
namespace {
class LabSink;
class LabStream final : public RuntimeClass<RuntimeClassFlags<ClassicCom>,
    Microsoft::WRL::ChainInterfaces<IMFStreamSink, IMFMediaEventGenerator>, IMFMediaTypeHandler, Microsoft::WRL::FtmBase> {
public:
    ComPtr<IMFMediaEventQueue> events;
    ComPtr<IMFMediaType> type;
    LabSink* owner = nullptr;
    std::recursive_mutex guard;
    bool closed = false;
    bool firstFrame = true;
    UINT32 width = 640, height = 480;
    std::function<void(const webrtc::VideoFrame&)> frame;
    HRESULT Init() { return MFCreateEventQueue(&events); }
    void Detach() { std::lock_guard<std::recursive_mutex> lock(guard); frame = nullptr; }
    HRESULT Shutdown() {
        std::lock_guard<std::recursive_mutex> lock(guard);
        if (closed) return S_OK;
        closed = true; frame = nullptr; owner = nullptr; type.Reset();
        return events ? events->Shutdown() : S_OK;
    }
    HRESULT Request() { return QueueEvent(MEStreamSinkRequestSample, GUID_NULL, S_OK, nullptr); }
    STDMETHODIMP GetEvent(DWORD f, IMFMediaEvent** e) override {
        ComPtr<IMFMediaEventQueue> q;
        { std::lock_guard<std::recursive_mutex> lock(guard); if(closed) return MF_E_SHUTDOWN; q=events; }
        return q->GetEvent(f,e);
    }
    STDMETHODIMP BeginGetEvent(IMFAsyncCallback* c,IUnknown* s) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        if(firstFrame) RTC_LOG(LS_INFO) << "CameraLab stream BeginGetEvent";
        return closed ? MF_E_SHUTDOWN : events->BeginGetEvent(c,s);
    }
    STDMETHODIMP EndGetEvent(IMFAsyncResult* r,IMFMediaEvent** e) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        return closed ? MF_E_SHUTDOWN : events->EndGetEvent(r,e);
    }
    STDMETHODIMP QueueEvent(MediaEventType t,REFGUID g,HRESULT h,const PROPVARIANT* v) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        auto hr=closed ? MF_E_SHUTDOWN : events->QueueEventParamVar(t,g,h,v);
        if(FAILED(hr)) RTC_LOG(LS_ERROR) << "CameraLab QueueEvent failed HRESULT=" << static_cast<uint32_t>(hr);
        return hr;
    }
    STDMETHODIMP GetMediaSink(IMFMediaSink** s) override;
    STDMETHODIMP GetIdentifier(DWORD* id) override { if(!id) return E_POINTER; *id=0; return S_OK; }
    STDMETHODIMP GetMediaTypeHandler(IMFMediaTypeHandler** h) override { return QueryInterface(IID_PPV_ARGS(h)); }
    STDMETHODIMP ProcessSample(IMFSample* sample) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        if(closed) return MF_E_SHUTDOWN;
        if(firstFrame) RTC_LOG(LS_INFO) << "CameraLab ProcessSample received";
        if(!sample) return E_POINTER;
        if(!frame) return S_OK;
        ComPtr<IMFMediaBuffer> buffer;
        HRESULT hr=sample->ConvertToContiguousBuffer(&buffer);
        if(FAILED(hr)) return hr;
        BYTE* data=nullptr; DWORD length=0, capacity=0;
        LONG pitch=width;
        ComPtr<IMF2DBuffer2> two;
        bool locked2=false;
        BYTE* allocation=nullptr; DWORD allocationLength=0;
        if(SUCCEEDED(buffer.As(&two))) {
            hr=two->Lock2DSize(MF2DBuffer_LockFlags_Read,&data,&pitch,&allocation,&allocationLength);
            locked2=SUCCEEDED(hr);
        }
        if(!locked2) {
            hr=buffer->Lock(&data,&capacity,&length);
            allocation=data; allocationLength=length;
            UINT32 stride=0;
            if(type && SUCCEEDED(type->GetUINT32(MF_MT_DEFAULT_STRIDE,&stride))) pitch=static_cast<LONG>(stride);
        }
        if(FAILED(hr)) return hr;
        // Reject unsupported/negative stride and truncated samples before reading UV.
        const auto address=reinterpret_cast<uintptr_t>(data);
        const auto base=reinterpret_cast<uintptr_t>(allocation);
        const bool valid=address>=base && LabValidNV12Layout(width,height,pitch,address-base,allocationLength);
        if(valid) {
            auto output=webrtc::I420Buffer::Create(width,height);
            int result=libyuv::NV12ToI420(data,pitch,data+static_cast<size_t>(pitch)*height,pitch,
                output->MutableDataY(),output->StrideY(),output->MutableDataU(),output->StrideU(),
                output->MutableDataV(),output->StrideV(),width,height);
            if(result==0) {
                if(firstFrame) { firstFrame=false; RTC_LOG(LS_INFO) << "CameraLab first legacy frame " << width << "x" << height << " pitch=" << pitch; }
                frame(webrtc::VideoFrame::Builder().set_video_frame_buffer(output)
                    .set_rotation(webrtc::kVideoRotation_0).set_timestamp_us(rtc::TimeMicros()).build());
            }
        }
        if(locked2) two->Unlock2D(); else buffer->Unlock();
        if(!valid) RTC_LOG(LS_ERROR) << "CameraLab rejected invalid NV12 sample pitch=" << pitch;
        return Request();
    }
    STDMETHODIMP PlaceMarker(MFSTREAMSINK_MARKER_TYPE,const PROPVARIANT*,const PROPVARIANT* context) override {
        return QueueEvent(MEStreamSinkMarker,GUID_NULL,S_OK,context);
    }
    STDMETHODIMP Flush() override { return S_OK; }
    STDMETHODIMP IsMediaTypeSupported(IMFMediaType* t,IMFMediaType** nearest) override {
        if(nearest) *nearest=nullptr;
        if(!t) return E_POINTER;
        GUID major={},sub={}; UINT32 w=0,h=0;
        if(FAILED(t->GetGUID(MF_MT_MAJOR_TYPE,&major)) || major!=MFMediaType_Video ||
            FAILED(t->GetGUID(MF_MT_SUBTYPE,&sub)) || sub!=MFVideoFormat_NV12 ||
            FAILED(MFGetAttributeSize(t,MF_MT_FRAME_SIZE,&w,&h)) ||
            w==0 || h==0 || w>1920 || h>1080 || (w%2) || (h%2)) return MF_E_INVALIDMEDIATYPE;
        return S_OK;
    }
    STDMETHODIMP GetMediaTypeCount(DWORD* count) override { if(!count) return E_POINTER; *count=1; return S_OK; }
    STDMETHODIMP GetMediaTypeByIndex(DWORD i,IMFMediaType** t) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        return i ? MF_E_NO_MORE_TYPES : (type ? type.CopyTo(t) : MF_E_NOT_INITIALIZED);
    }
    STDMETHODIMP SetCurrentMediaType(IMFMediaType* t) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        if(closed) return MF_E_SHUTDOWN;
        HRESULT hr=IsMediaTypeSupported(t,nullptr); if(FAILED(hr)) return hr;
        type=t; auto hrSize=MFGetAttributeSize(t,MF_MT_FRAME_SIZE,&width,&height);
        RTC_LOG(LS_INFO) << "CameraLab media type " << width << "x" << height << " HRESULT=" << static_cast<uint32_t>(hrSize);
        return hrSize;
    }
    STDMETHODIMP GetCurrentMediaType(IMFMediaType** t) override { return GetMediaTypeByIndex(0,t); }
    STDMETHODIMP GetMajorType(GUID* t) override { if(!t) return E_POINTER; *t=MFMediaType_Video; return S_OK; }
};
class LabSink final : public RuntimeClass<RuntimeClassFlags<WinRtClassicComMix>,
    ABI::Windows::Media::IMediaExtension, IMFMediaSink, IMFClockStateSink, Microsoft::WRL::FtmBase> {
public:
    ComPtr<LabStream> stream;
    ComPtr<IMFPresentationClock> clock;
    std::recursive_mutex guard;
    bool closed=false;
    HRESULT Init(std::function<void(const webrtc::VideoFrame&)> callback) {
        stream=Microsoft::WRL::Make<LabStream>();
        if(!stream) return E_OUTOFMEMORY;
        stream->owner=this; stream->frame=std::move(callback);
        HRESULT hr=stream->Init(); if(FAILED(hr)) return hr;
        ComPtr<IMFMediaType> type; hr=MFCreateMediaType(&type); if(FAILED(hr)) return hr;
        type->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video);
        type->SetGUID(MF_MT_SUBTYPE,MFVideoFormat_NV12);
        MFSetAttributeSize(type.Get(),MF_MT_FRAME_SIZE,640,480);
        MFSetAttributeRatio(type.Get(),MF_MT_FRAME_RATE,30,1);
        return stream->SetCurrentMediaType(type.Get());
    }
    STDMETHODIMP SetProperties(ABI::Windows::Foundation::Collections::IPropertySet*) override { return S_OK; }
    STDMETHODIMP GetCharacteristics(DWORD* c) override { if(!c) return E_POINTER; *c=MEDIASINK_FIXED_STREAMS | MEDIASINK_RATELESS; return S_OK; }
    STDMETHODIMP AddStreamSink(DWORD,IMFMediaType*,IMFStreamSink**) override { return MF_E_STREAMSINKS_FIXED; }
    STDMETHODIMP RemoveStreamSink(DWORD) override { return MF_E_STREAMSINKS_FIXED; }
    STDMETHODIMP GetStreamSinkCount(DWORD* c) override { if(!c) return E_POINTER; *c=1; return S_OK; }
    STDMETHODIMP GetStreamSinkByIndex(DWORD i,IMFStreamSink** s) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        if(closed) return MF_E_SHUTDOWN;
        return i ? MF_E_INVALIDINDEX : stream.CopyTo(s);
    }
    STDMETHODIMP GetStreamSinkById(DWORD i,IMFStreamSink** s) override { return GetStreamSinkByIndex(i,s); }
    STDMETHODIMP SetPresentationClock(IMFPresentationClock* c) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        if(closed) return MF_E_SHUTDOWN;
        if(clock) clock->RemoveClockStateSink(this);
        clock=c; auto hr=clock ? clock->AddClockStateSink(this) : S_OK;
        RTC_LOG(LS_INFO) << "CameraLab set clock HRESULT=" << static_cast<uint32_t>(hr);
        return hr;
    }
    STDMETHODIMP GetPresentationClock(IMFPresentationClock** c) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        return clock ? clock.CopyTo(c) : MF_E_NO_CLOCK;
    }
    STDMETHODIMP Shutdown() override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        if(closed) return S_OK;
        closed=true;
        if(clock) { clock->RemoveClockStateSink(this); clock.Reset(); }
        if(stream) stream->Shutdown();
        return S_OK;
    }
    STDMETHODIMP OnClockStart(MFTIME,LONGLONG) override {
        RTC_LOG(LS_INFO) << "CameraLab sink clock start";
        auto hr=stream->QueueEvent(MEStreamSinkStarted,GUID_NULL,S_OK,nullptr);
        return FAILED(hr) ? hr : stream->Request();
    }
    STDMETHODIMP OnClockStop(MFTIME) override { return stream->QueueEvent(MEStreamSinkStopped,GUID_NULL,S_OK,nullptr); }
    STDMETHODIMP OnClockPause(MFTIME) override { return stream->QueueEvent(MEStreamSinkPaused,GUID_NULL,S_OK,nullptr); }
    STDMETHODIMP OnClockRestart(MFTIME t) override { return OnClockStart(t,0); }
    STDMETHODIMP OnClockSetRate(MFTIME,float) override { return S_OK; }
};
HRESULT LabStream::GetMediaSink(IMFMediaSink** s) {
    std::lock_guard<std::recursive_mutex> lock(guard);
    return owner ? owner->QueryInterface(IID_PPV_ARGS(s)) : MF_E_SHUTDOWN;
}

}
