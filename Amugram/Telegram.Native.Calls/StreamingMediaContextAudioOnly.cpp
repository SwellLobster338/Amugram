#include "../Libraries/tgcalls/tgcalls/group/StreamingMediaContext.h"

#include <cstring>

namespace tgcalls
{
    StreamingMediaContext::StreamingMediaContext(StreamingMediaContextArguments&& arguments)
    {
        // Phase22 W10M ARM32: broadcast/media-segment streaming is intentionally
        // disabled. Normal RTC voice chats never instantiate this class.
        (void)arguments;
    }

    StreamingMediaContext::~StreamingMediaContext() = default;

    void StreamingMediaContext::setActiveVideoChannels(
        std::vector<VideoChannel> const& videoChannels)
    {
        (void)videoChannels;
    }

    void StreamingMediaContext::setVolume(uint32_t ssrc, double volume)
    {
        (void)ssrc;
        (void)volume;
    }

    void StreamingMediaContext::addVideoSink(
        std::string const& endpointId,
        std::weak_ptr<rtc::VideoSinkInterface<webrtc::VideoFrame>> sink)
    {
        (void)endpointId;
        (void)sink;
    }

    void StreamingMediaContext::getAudio(
        int16_t* audio_samples,
        const size_t num_samples,
        const size_t num_channels,
        const uint32_t samples_per_sec)
    {
        (void)samples_per_sec;

        if (audio_samples != nullptr)
        {
            std::memset(
                audio_samples,
                0,
                num_samples * num_channels * sizeof(int16_t));
        }
    }
}
