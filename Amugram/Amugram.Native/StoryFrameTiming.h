#pragma once

namespace amugram_story {
enum class FrameDecision { Wait, Skip, Present };

// A small tolerance avoids delaying frames on timer rounding. Obsolete frames
// are decoded without conversion until the media clock is close again.
constexpr FrameDecision DecideFrame(double dueMs, double positionMs) {
    return dueMs > positionMs + 1.0 ? FrameDecision::Wait :
        dueMs + 100.0 < positionMs ? FrameDecision::Skip : FrameDecision::Present;
}
constexpr double LoopDuration(double containerMs, double lastFrameMs, double frameDurationMs) {
    return containerMs > lastFrameMs + frameDurationMs ? containerMs : lastFrameMs + frameDurationMs;
}
}
