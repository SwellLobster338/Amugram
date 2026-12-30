#pragma once
#include <cstdint>

namespace venetium_w10m::diagnostics {
constexpr uint64_t kMiniAppGuardReserveBytes = 24ULL * 1024 * 1024;
constexpr uint64_t kMiniAppGuardEmergencyFloorBytes = 4ULL * 1024 * 1024;
constexpr uint64_t kMiniAppGuardImmediateFloorBytes = 2ULL * 1024 * 1024;
constexpr uint64_t kMiniAppGuardRecoveryHeadroomBytes = 32ULL * 1024 * 1024;
constexpr double kMiniAppGuardPredictionSeconds = 0.25;
constexpr double kMiniAppGuardRecoverySeconds = 2.0;
constexpr uint64_t MiniAppHeadroom(uint64_t usage, uint64_t limit) {
    return usage < limit ? limit - usage : 0;
}
// Begin reclaiming caches before a rapid page allocation can exhaust the phone quota.
constexpr int MiniAppPressureLevel(uint64_t usage, uint64_t limit) {
    if (!limit) return 0;
    if (limit > 512ULL * 1024 * 1024)
        return usage >= limit - limit / 16 ? 2 : usage >= limit - limit / 4 ? 1 : 0;
    return usage >= limit - limit / 10 ? 2 :
           usage >= limit - (limit / 3) ? 1 : 0;
}
constexpr bool MiniAppNeedsUrgentCollection(uint64_t usage, uint64_t limit) {
    // On small phones a frame burst can consume the last 20 MiB between
    // samples. Request collection before the 90% critical-pressure edge.
    return limit && usage >= limit - limit / (limit <= 512ULL * 1024 * 1024 ? 6 : 16);
}
constexpr bool HasMiniAppQuota(uint64_t limit) {
    return limit > 0 && limit <= 512ULL * 1024 * 1024;
}
// Legacy name: this threshold requests pressure/recovery, not a terminal stop.
// Used only with a known quota. A zero growth estimate covers the first sample.
constexpr bool ShouldStopMiniApp(uint64_t usage, uint64_t limit, double growthPerSecond) {
    if (!HasMiniAppQuota(limit)) return false;
    const uint64_t headroom = MiniAppHeadroom(usage, limit);
    // Keep room for the shell and teardown. This is a bounded diagnostic
    // experiment: forecast only the next quarter-second at observed growth.
    if (headroom <= kMiniAppGuardReserveBytes) return true;
    return growthPerSecond > 0 &&
        static_cast<double>(headroom - kMiniAppGuardReserveBytes) <=
            growthPerSecond * kMiniAppGuardPredictionSeconds;
}
constexpr bool IsMiniAppEmergencySample(uint64_t usage, uint64_t limit) {
    return HasMiniAppQuota(limit) &&
        MiniAppHeadroom(usage, limit) <= kMiniAppGuardEmergencyFloorBytes;
}
// A single low sample may be a transient compositor allocation. At the
// immediate floor or over quota there is no confirmation delay.
constexpr bool MustEmergencyStopMiniApp(uint64_t usage, uint64_t limit,
        bool previousEmergencySample = false) {
    return HasMiniAppQuota(limit) &&
        (MiniAppHeadroom(usage, limit) <= kMiniAppGuardImmediateFloorBytes ||
         (previousEmergencySample && IsMiniAppEmergencySample(usage, limit)));
}
constexpr bool ForecastCrossesMiniAppEmergency(uint64_t usage, uint64_t limit,
        double growthPerSecond) {
    if (!HasMiniAppQuota(limit) || growthPerSecond <= 0) return false;
    const uint64_t headroom = MiniAppHeadroom(usage, limit);
    return headroom > kMiniAppGuardEmergencyFloorBytes &&
        static_cast<double>(headroom - kMiniAppGuardEmergencyFloorBytes) <=
            growthPerSecond * kMiniAppGuardPredictionSeconds;
}
constexpr bool HasMiniAppRecovered(uint64_t usage, uint64_t limit, double growthPerSecond) {
    return HasMiniAppQuota(limit) &&
        MiniAppHeadroom(usage, limit) >= kMiniAppGuardRecoveryHeadroomBytes &&
        !ShouldStopMiniApp(usage, limit, growthPerSecond);
}
enum class MiniAppGuardAction {
    None, StartRecovery, Recovered, StopGrowth, StopEmergency
};
constexpr MiniAppGuardAction EvaluateMiniAppGuard(uint64_t usage, uint64_t limit,
        double growthPerSecond, bool recoveryActive, double recoverySeconds,
        bool previousEmergencySample = false) {
    if (!HasMiniAppQuota(limit)) return MiniAppGuardAction::None;
    if (MustEmergencyStopMiniApp(usage, limit, previousEmergencySample))
        return MiniAppGuardAction::StopEmergency;
    if (recoveryActive) {
        if (HasMiniAppRecovered(usage, limit, growthPerSecond))
            return MiniAppGuardAction::Recovered;
        // A short allocation burst can finish and release its buffers. Keep
        // recovery active until the actual emergency floor is reached.
        if (recoverySeconds >= kMiniAppGuardRecoverySeconds &&
            !ShouldStopMiniApp(usage, limit, growthPerSecond))
            return MiniAppGuardAction::Recovered;
        return MiniAppGuardAction::None;
    }
    return ShouldStopMiniApp(usage, limit, growthPerSecond)
        ? MiniAppGuardAction::StartRecovery : MiniAppGuardAction::None;
}
}
