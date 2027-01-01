#include "../../Amugram.Native/StoryFrameTiming.h"
using amugram_story::DecideFrame;
using amugram_story::FrameDecision;
using amugram_story::LoopDuration;
static_assert(DecideFrame(33, 0) == FrameDecision::Wait, "retain future frame");
static_assert(DecideFrame(33, 32) == FrameDecision::Present, "timer tolerance");
static_assert(DecideFrame(33, 80) == FrameDecision::Present, "present current frame");
static_assert(DecideFrame(33, 134) == FrameDecision::Skip, "catch up after stalls");
static_assert(LoopDuration(1000, 966, 33) == 1000, "container duration");
static_assert(LoopDuration(0, 966, 33) == 999, "missing duration");
static_assert(LoopDuration(900, 966, 33) == 999, "last frame remains visible");
