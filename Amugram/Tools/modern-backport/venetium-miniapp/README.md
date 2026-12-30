# Mini Apps engine build

## Phone build

The [Telegram Mini Apps documentation](https://core.telegram.org/bots/webapps) describes an HTTPS web application using the JavaScript WebApp API, including theme, viewport, buttons, events and bot interactions. Keep the web platform and bridge available for interactive apps and games. The phone build excludes AV1, HEVC, Dolby Vision, HLS and media remoting. Common web video and audio codecs remain enabled. Sites relying on the excluded formats may lose those features. GPU media capture remains enabled because the current Chromium graph references its implementation. Verify Gamee, Alius VPN and Stickers on the phone after changing these options.

The low quota host uses V8 size optimization and disables memory snapshots during normal use. Build flags can change generated headers across many targets and require a substantial rebuild. Runtime memory and responsiveness must be measured on the device.

Chromium 150.0.7871.222 with the Venetium W10M ARM32 patches and toolchain is required. The overlay contains the minimal target, browser/renderer bridge and C API source changes. The engine is compiled separately from Amugram. No Chromium binaries are included.

1. Prepare the Venetium W10M source tree and toolchain as described in the existing engine build notes. Use the same pinned Chromium version.
2. Run Apply-MiniAppEngineOverlay.ps1 with -SourceRoot pointing to the Chromium src directory. Without -Apply it verifies the overlay and reports differences. To apply, specify -Apply and a new -BackupDirectory outside the source tree.
3. Copy args.gn.template to out/w10m-miniapp/args.gn, replacing @TOOLS@ with the forward-slash toolchain directory and @VS@ with the Visual Studio directory. The explicit Visual Studio configuration also requires visual_studio_runtime_dirs to be a string in build/config/win/visual_studio_version.gni. On the current machine its explicit-path branch uses "C:/Windows/System32".
4. With DEPOT_TOOLS_WIN_TOOLCHAIN=0, GYP_MSVS_OVERRIDE_PATH set to the VS directory, and SDK x64/x86 bin and git tools on PATH, generate the graph using GN with --root-pattern=//venetium_w10m:venetium_miniapp_engine and --root-target=//venetium_w10m:venetium_miniapp_engine. Build venetium_miniapp_engine with Ninja. Keep build parallelism low on this machine.
5. Package only after the engine links and required data files are present. Build-AmugramArmRelease.ps1 accepts -VenetiumRuntimeDir. Verify the signed package and install with an in-place update. Test an actual Telegram Mini App and bridge events on Lumia.

The browser bridge binds only the authorized HTTPS origin and current main-frame document. The complete launch URL is sensitive and must not be logged. Source verification alone cannot establish runtime compatibility.
## Additional diagnostic patches
After applying the overlay to the pinned source tree, apply the patches in modern-backport in this order where not already present. The panel scaling changes are included in the overlay.

1. venetium-v8-code-stats.patch
2. venetium-image-cache-diagnostics.patch
3. venetium-software-image-cache-diagnostics.patch

Use git apply --check --ignore-space-change before applying. These samples report bounded logical sizes, not OS resident memory. Missing samples are inconclusive.

The additional venetium-cpp-heap-diagnostics.patch follows the V8 patch and reports brief CppGC counters without forcing collection.

## Phone quota pressure
Apply ../venetium-miniapp-quota-pressure.patch after the base Venetium source is prepared. It changes CommitLevel only for the embedded Mini App mode and quotas up to 512 MiB. Other modes retain upstream thresholds. Verify with git apply --check --ignore-space-change before applying. The ARM32 target can be rebuilt incrementally.

## Explicit process exit diagnostics
The process_win.cc overlay observes Chromium's explicit current-process termination through the existing exception observer. The source before applying this overlay must match SHA256 F2E3F999EC55165FC3F2B1ACE6E372ABB8140319C36875273628467B78B25ED0. The marker cannot detect an operating-system termination or all fail-fast paths. The original exit code's low 24 bits are retained with the E1 prefix.
The embedded host enables --vw-diagnostics on low-quota phones during investigation. It records bounded CPU and renderer/GPU hang metrics in MiniAppMemory.txt. Raw engine messages and network logs are not forwarded.
