#include "../../Amugram.Native.Venetium/MiniMemoryGuard.h"

using venetium_w10m::diagnostics::ShouldStopMiniApp;
using venetium_w10m::diagnostics::MustEmergencyStopMiniApp;
using venetium_w10m::diagnostics::IsMiniAppEmergencySample;
using venetium_w10m::diagnostics::ForecastCrossesMiniAppEmergency;
using venetium_w10m::diagnostics::HasMiniAppRecovered;
using venetium_w10m::diagnostics::EvaluateMiniAppGuard;
using venetium_w10m::diagnostics::MiniAppGuardAction;
constexpr uint64_t MiB = 1024ULL * 1024;
using venetium_w10m::diagnostics::MiniAppPressureLevel;
using venetium_w10m::diagnostics::MiniAppNeedsUrgentCollection;
static_assert(MiniAppPressureLevel(266, 400) == 0, "below moderate threshold");
static_assert(MiniAppPressureLevel(267, 400) == 1, "moderate at about 67 percent");
static_assert(MiniAppPressureLevel(359, 400) == 1, "below critical threshold");
static_assert(MiniAppPressureLevel(360, 400) == 2, "critical at 90 percent");
static_assert(!MiniAppNeedsUrgentCollection(332, 400), "urgent below the early collection edge");
static_assert(MiniAppNeedsUrgentCollection(334, 400), "collect before critical pressure on small quotas");
static_assert(MiniAppPressureLevel(1, 0) == 0, "unknown quota");
static_assert(MiniAppPressureLevel(700 * MiB, 1024 * MiB) == 0, "large quota keeps previous policy");

static_assert(!ShouldStopMiniApp(0, 0, 0), "unknown quota");
static_assert(!ShouldStopMiniApp(490 * MiB, 1024 * MiB, 0), "large quota");
static_assert(!ShouldStopMiniApp(330 * MiB, 390 * MiB, 0), "first sample has no growth estimate");
static_assert(!ShouldStopMiniApp(342 * MiB, 390 * MiB, 0), "old one-eighth quota threshold is gone");
static_assert(!ShouldStopMiniApp(365 * MiB, 390 * MiB, 0), "25 MiB remains above fixed reserve");
static_assert(ShouldStopMiniApp(366 * MiB, 390 * MiB, 0), "24 MiB fixed reserve requests recovery");
static_assert(ShouldStopMiniApp(367 * MiB, 390 * MiB, 0), "below reserve keeps pressure active");
static_assert(!ShouldStopMiniApp(335 * MiB, 390 * MiB, 56 * MiB), "growth beyond 250 ms is not forecast");
static_assert(!ShouldStopMiniApp(355 * MiB, 390 * MiB, 40 * MiB), "one MiB beyond forecast is allowed");
static_assert(ShouldStopMiniApp(356 * MiB, 390 * MiB, 40 * MiB), "reserve plus 250 ms forecast is inclusive");
static_assert(ShouldStopMiniApp(365 * MiB, 390 * MiB, 4 * MiB), "one MiB forecast reaches reserve");
static_assert(!ShouldStopMiniApp(365 * MiB, 390 * MiB, -4.0 * MiB), "negative growth cannot widen guard");
static_assert(ShouldStopMiniApp(400 * MiB, 390 * MiB, 0), "over quota");
static_assert(ShouldStopMiniApp(20 * MiB, 40 * MiB, 0), "minimum reserve");
static_assert(!MustEmergencyStopMiniApp(365 * MiB, 390 * MiB), "24 MiB triggers recovery, not hard stop");
static_assert(!MustEmergencyStopMiniApp(381 * MiB, 390 * MiB), "9 MiB remains above emergency floor");
static_assert(IsMiniAppEmergencySample(386 * MiB, 390 * MiB), "4 MiB emergency sample is inclusive");
static_assert(!MustEmergencyStopMiniApp(386 * MiB, 390 * MiB), "first low sample gets confirmation");
static_assert(MustEmergencyStopMiniApp(386 * MiB, 390 * MiB, true), "consecutive low samples stop");
static_assert(!MustEmergencyStopMiniApp(385 * MiB, 390 * MiB, true), "recovery clears low sample");
static_assert(MustEmergencyStopMiniApp(388 * MiB, 390 * MiB), "2 MiB immediate floor is inclusive");
static_assert(MustEmergencyStopMiniApp(390 * MiB, 390 * MiB), "over quota is emergency");
static_assert(!MustEmergencyStopMiniApp(390 * MiB, 1024 * MiB), "large quota has no phone guard");
static_assert(!ForecastCrossesMiniAppEmergency(383541248ULL, 408944640ULL, 1851793.0),
    "Alius growth forecasts only the reserve, not the emergency floor");
static_assert(!ForecastCrossesMiniAppEmergency(381 * MiB, 390 * MiB, 3 * MiB),
    "9 MiB headroom survives growth below four MiB per second");
static_assert(ForecastCrossesMiniAppEmergency(381 * MiB, 390 * MiB, 20 * MiB),
    "9 MiB headroom forecasts the emergency floor at twenty MiB per second");
static_assert(!HasMiniAppRecovered(359 * MiB, 390 * MiB, 0), "31 MiB is below recovery hysteresis");
static_assert(HasMiniAppRecovered(358 * MiB, 390 * MiB, 0), "32 MiB clears recovery");
static_assert(!HasMiniAppRecovered(358 * MiB, 390 * MiB, 40 * MiB), "rapid growth cannot clear recovery");
static_assert(EvaluateMiniAppGuard(366 * MiB, 390 * MiB, 0, false, 0) ==
    MiniAppGuardAction::StartRecovery, "24 MiB begins recovery");
static_assert(EvaluateMiniAppGuard(366 * MiB, 390 * MiB, 0, true, 1.99) ==
    MiniAppGuardAction::None, "pressure before two seconds is tolerated");
static_assert(EvaluateMiniAppGuard(366 * MiB, 390 * MiB, 0, true, 2.0) ==
    MiniAppGuardAction::None, "sustained reserve pressure remains under observation");
static_assert(EvaluateMiniAppGuard(367 * MiB, 390 * MiB, 0, true, 2.0) ==
    MiniAppGuardAction::None, "below reserve is not terminal above the emergency floor");
static_assert(EvaluateMiniAppGuard(381 * MiB, 390 * MiB, 0, true, 120.0) ==
    MiniAppGuardAction::None, "steady pressure does not restart urgent recovery or force close");
static_assert(EvaluateMiniAppGuard(355 * MiB, 390 * MiB, 44 * MiB, true, 2.0) ==
    MiniAppGuardAction::None, "forecast to reserve alone cannot stop");
static_assert(EvaluateMiniAppGuard(381 * MiB, 390 * MiB, 4 * MiB, true, 1.99) ==
    MiniAppGuardAction::None, "forecast gets the bounded recovery window");
static_assert(EvaluateMiniAppGuard(381 * MiB, 390 * MiB, 4 * MiB, true, 2.0) ==
    MiniAppGuardAction::None, "forecast alone cannot close an active page");
static_assert(EvaluateMiniAppGuard(383541248ULL, 408944640ULL, 1851793.0, true, 2.153) ==
    MiniAppGuardAction::None, "Alius pressure at 25.4 MB headroom stays active");
static_assert(EvaluateMiniAppGuard(360 * MiB, 390 * MiB, 0, true, 2.0) ==
    MiniAppGuardAction::Recovered, "stable headroom above reserve clears at deadline");
static_assert(EvaluateMiniAppGuard(378507264ULL, 408944640ULL, 0, true, 2.13) ==
    MiniAppGuardAction::Recovered, "Alius stable 30.4 MB headroom must not time out");
static_assert(EvaluateMiniAppGuard(390 * MiB - (24 * MiB + 1), 390 * MiB, 0, true, 2.0) ==
    MiniAppGuardAction::Recovered, "one byte above reserve clears at deadline");
static_assert(EvaluateMiniAppGuard(390 * MiB - 24 * MiB, 390 * MiB, 0, true, 2.0) ==
    MiniAppGuardAction::None, "reserve boundary continues monitoring after recovery window");
static_assert(EvaluateMiniAppGuard(360 * MiB, 390 * MiB, 24 * MiB, true, 2.0) ==
    MiniAppGuardAction::None, "ongoing forecast only to reserve is not terminal");
static_assert(EvaluateMiniAppGuard(358 * MiB, 390 * MiB, 0, true, 1.0) ==
    MiniAppGuardAction::Recovered, "hysteresis clears recovery");
static_assert(EvaluateMiniAppGuard(402010112ULL, 408944640ULL, 24509214, true, 9.302) ==
    MiniAppGuardAction::None, "single observed low sample after oscillation is tolerated");
static_assert(EvaluateMiniAppGuard(386 * MiB, 390 * MiB, 0, true, 0.1, true) ==
    MiniAppGuardAction::StopEmergency, "confirmed low floor cannot wait");
static_assert(EvaluateMiniAppGuard(386 * MiB, 390 * MiB, 0, false, 0) ==
    MiniAppGuardAction::StartRecovery, "first low sample starts recovery");
static_assert(EvaluateMiniAppGuard(388 * MiB, 390 * MiB, 0, false, 0) ==
    MiniAppGuardAction::StopEmergency, "immediate floor stops without confirmation");
int main() { return 0; }
