> Historical feasibility audit. Current integration and build status are recorded in USER_REQUESTS_REPAIR_QUEUE.md and venetium-miniapp/README.md.

# Venetium W10M integration feasibility

Historical status at the time of this audit: source had not been copied and integration had not started. The user later explicitly authorized Venetium integration. Current source and build progress are tracked in USER_REQUESTS_REPAIR_QUEUE.md, NEXT_ACTIONS.md and BATCH_LOG.md.

## What exists in this checkout

- Amugram is a C# / XAML UWP app targeting Windows 10 SDK `10.0.18362.0`, minimum `10.0.15063.0` (`Amugram/Amugram/Amugram.csproj`). The supported phone target is ARM32.
- The app already uses the platform `Windows.UI.Xaml.Controls.WebView` for games (`Views/GamePage`), payment-provider pages, and embedded Instant View blocks (`Views/InstantPage`). These surfaces are isolated wrappers and do not provide a complete Telegram Mini App host.
- Game pages expose a narrow `TelegramWebviewProxy` via `AddWebAllowedObject` for sharing a score. Payment pages use a separate `TelegramPaymentProxy`. This is not the Mini App JavaScript bridge and should not be expanded into one without a permission/URL policy.
- TDLib recognizes Web App inline button types in message rendering (`MessageBubble.Rich.cs`), but this audit found no first-party Mini App host, `web_app` lifecycle bridge, or Mini App-specific navigation implementation.
- The package manifest has `internetClient`, `microphone`, `webcam`, `location`, and existing VoIP/background capabilities. It does not declare Venetium's restricted executable-memory `codeGeneration` capability. Enabling this is a package identity/signing and device-unlock concern, not a harmless XAML change.

## Venetium facts and fit

The upstream repository describes a Chromium 150 engine embedded in a UWP app as `venetium_engine.dll`, exposed through a C API and rendered into `SwapChainPanel`. It intentionally runs Chromium in one process because W10M does not support Chromium's desktop child-process model. Its README says it runs on Lumia 650 (1 GB RAM, D3D feature level 9_3) and requires Windows 10 Mobile 1703 / build 15063 or later. That makes the OS floor plausibly compatible with Amugram's declared minimum, but it does not demonstrate compatibility with Lumia 640 drivers, Amugram's XAML navigation, or the app's memory budget.

Upstream says its engine needs the restricted `codeGeneration` capability for V8 JIT, an interop-unlocked phone, and a newer toolchain: VS 2022 17.14 / MSVC 14.44 ARM32, SDK 10.0.26100 headers plus 10.0.22621 ARM32 libraries, Python 3.12 and LLVM 22. Its full Chromium build asks for about 45 GB free. Amugram's project is currently pinned to SDK 10.0.18362 and its existing ARM release path has legacy/native dependencies. Directly importing the whole upstream repo is therefore a major toolchain and packaging change, not a small control replacement.

Venetium offers an actual browser engine, but Mini Apps also need Telegram-specific `Telegram.WebApp` bridge behavior: init data, theme/viewport events, safe-area/closing behavior, back button, main button, permissions, and signed init-data validation. Those pieces are not established by simply placing Chromium in a page. Wiki pages and ordinary links are the easier first use case; arbitrary Mini Apps require the bridge and careful origin checks.

## Main risks / blockers

1. **GPL-3.0 integration obligations.** The upstream repository is GPL-3.0. If its engine or derivative code is shipped as part of Amugram, distribution must be reviewed for GPL-3.0 compatibility and corresponding-source obligations. Keep upstream attribution and each Chromium / third-party license. Do not copy upstream code into the public Amugram repo until the distribution model and license notices are reviewed.
2. **Restricted capability and identity.** `codeGeneration` is restricted. It may require interop unlock and a package identity/certificate setup that differs from Amugram's current package. Capability approval and Store acceptance cannot be assumed.
3. **ARM32 build compatibility.** Current SDK/toolchain/native binaries are older than Venetium's stated build inputs. Building its engine may require a separate build pipeline and new native ABI integration. The README's availability of ARM32 support is encouraging, but not a drop-in compatibility guarantee.
4. **Memory/thermal pressure.** Chromium is explicitly single-process and 32-bit. Even with unloading tabs, a Chromium instance embedded in an already substantial Telegram client can pressure Lumia 640's 1 GB RAM, GPU memory, CPU and thermals. The product requirement calls for optimization/thermal measurement at the end; this engine must pass that gate before general rollout.
5. **Security boundary.** Web Apps can access high-value account context through init data and bridge APIs. Require trusted navigation/origin controls, explicit permission prompts, external-link handling, bridge method allowlisting, and tests for untrusted redirects before enabling Mini Apps.
6. **XAML composition and app lifecycle.** `SwapChainPanel` may require navigation, focus, back-key, suspend/resume, keyboard, accessibility and screenshot behavior that differs from current `WebView`. It must coexist with current game/payment/Instant View views without destabilizing them.

## Recommended staged path

1. **Keep the audit boundary.** First preserve existing WebView behavior and define product scope: Mini Apps plus wiki/ordinary web links, expected device coverage, and whether interop unlock is acceptable for users.
2. **Build a separate proof of concept.** Outside the shipping app, build the unmodified upstream app/engine on the current toolchain where possible; record the exact SDK/toolset changes, capability/signing needs, binary size, cold-start and resident memory on Lumia 640. Do not weaken the main app project to make the experiment pass.
3. **Test a native host wrapper.** If the upstream app can be built, isolate its C API behind a small C++/WinRT UWP host control containing `SwapChainPanel`, with explicit create/navigate/stop/dispose and lifecycle ownership. First show a static wiki page and ordinary safe navigation.
4. **Add Mini App bridge only after security design.** Implement only the Telegram bridge subset supported by Amugram's TDLib types and validate behavior against Telegram's published Mini App contract. Enforce HTTPS and allowed-origin rules; never expose tokens or unrestricted app APIs.
5. **Run a device/resource gate.** Exercise 640 and any supported higher-memory device with repeated open/back/suspend/resume, web media, keyboard, camera/microphone prompts, memory pressure, and thermal measurements. If resource regressions are material, keep Venetium opt-in or limit it to a separate browser page rather than embedding by default.
6. **Only then decide shipping integration.** Resolve GPL-3.0 and third-party notice/source obligations, Store capability acceptance, reproducible ARM32 build requirements, and package signing. Keep upstream source in a clearly attributed component/submodule or separate branch if distribution is approved.

## Recommendation

Technically promising for richer web pages on W10M, but not ready to “drop into” Amugram. Treat it as a separate, gated prototype. The best low-risk first milestone is a standalone ARM32 UWP host proof of concept on Lumia 640. Do not promise Mini App support until the Web App bridge and package capability path are implemented and verified.

## Sources

- Upstream README, architecture, build requirements, device claims and license: <https://github.com/Computershik73/venetium-w10m>
- Upstream license file: <https://github.com/Computershik73/venetium-w10m/blob/main/LICENSE>
- Amugram project target SDK: `Amugram/Amugram/Amugram.csproj`
- Amugram existing WebView host examples: `Amugram/Amugram/Views/GamePage.xaml.cs`, `Views/Payments/PaymentFormStep3Page.xaml.cs`, `Views/InstantPage.xaml.cs`
- Amugram package capabilities: `Amugram/Amugram/Package.appxmanifest`

## New evidence from `.6229.29`–`.6229.30` — 2026-12-23

- The Lumia 640 UWP WebView returned `module_no_module=no` and `module_support_api=na` on Alius. A separate local-only WebView in `.30` returned `feature=no marker=not_run` for a fixed inline module script. Alius still contains one module script and its root is `464x0`. This is a strong likely compatibility cause; it does not prove that the module is the only reason Alius fails to mount.
- The current upstream [README](https://github.com/Computershik73/venetium-w10m) explicitly lists Windows 10 Mobile 1703/build 15063 or newer and says the engine runs on a Lumia 650 with 1 GB RAM. This makes the OS/RAM class plausible, but not Lumia 640 driver, Amugram coexistence, or Mini App bridge compatibility.
- The upstream [porting design](https://github.com/Computershik73/venetium-w10m/blob/main/docs/PORTING-W10M.md) describes a separate C++/WinRT XAML shell around `venetium_engine.dll`, presenting through `SwapChainPanel` or copied frames. The exported [C API header](https://raw.githubusercontent.com/Computershik73/venetium-w10m/main/engine/venetium_w10m/capi/venetium_w10m_capi.h) exposes engine lifecycle, resize, frame/input, tab navigation, permissions, dialogs and events. It does not expose `InvokeScript`/JavaScript evaluation, DOM messages, or a Telegram `Telegram.WebApp` bridge. Reusing the binary alone cannot replace Amugram's WebView and provide Telegram Mini Apps; bridge support would need a deliberately implemented engine extension or injection boundary.
- Upstream C API has `jit=0` for jitless mode; the porting notes describe jitless as the first correct but slow milestone. That may avoid `codeGeneration` for a proof of concept. JIT mode needs the restricted capability and an interop-unlocked phone. Amugram does not declare `codeGeneration`; no capability or phone unlock change was made.
- Upstream license is GPL-3.0 and Amugram's repository license is GPL-3.0. Any integration still needs proper attribution and Chromium/third-party notices/source handling.
- Read-only workstation check: C: has about 226 GB free and VS 2022/MSVC 14.44 is present. Installed Windows Kits include 10.0.18362 and 10.0.26100, but the upstream-required 10.0.22621 ARM32 library directory is absent. No SDK/toolchain was installed. Upstream README asks about 45 GB free and its build script fetches Chromium, patches, rt2 and Rust components. This exceeds the existing project's ordinary build pipeline and needs a separate toolchain acquisition/build plan.
- `.30` logged about 133 MB at startup and roughly 170 MB with the Mini App/probe. That is not a thermal or sustained-performance measurement. The temp WebView was removed after the 300 ms marker check.

### Updated feasibility conclusion

At the time of this audit, the engine was only a platform candidate. The user later authorized the separate ARM32 source/build path, and the native host is now integrated in source. A Chromium ARM engine build is underway in its own output tree. The Telegram bridge remains guarded by the C API thread/event model and origin/permission checks. No restricted capability, phone unlock, Store submission or production Mini App readiness has been claimed.

## Published ARM package and Mini App host check — 2026-12-23

- The latest reviewed upstream tag is `v150.7871.222.79`; it publishes a 117 MB ARM32 `.appx` (SHA-256 `fc84fa5b00955cb449fd3fb85ed9967b3c93b7e0fcc638bb417446c180630582`). The asset was not downloaded, installed or modified. Release notes require Windows 10 Mobile 15063+, interop unlock for the restricted `codeGeneration` JIT capability, and trusting the Venetium signing certificate. The author reports Lumia 650, not Lumia 640, testing.
- The release is a standalone browser package, not an embeddable control. The reviewed public C API has no JS execution/injection, general page-to-host message channel or Telegram `initData` field/API. `initial_url` only navigates and does not provide a secure bridge. Current Mini App coverage would require extending Chromium and the C ABI for origin-scoped initData, JS/native events, viewport/theme/safe-area and API lifecycle, then integrating a separate XAML/SwapChainPanel host into Amugram.
- A ready package still does not remove the device and resource gates. User authorization covers the separate engine build and host integration. Keep `codeGeneration`/interop changes gated; validate bridge behavior, memory, thermals and battery on the device before broader use.
- Sources: [v150.7871.222.79 release and requirements](https://github.com/Computershik73/venetium-w10m/releases/tag/v150.7871.222.79), [release assets and published hash](https://github.com/Computershik73/venetium-w10m/releases/expanded_assets/v150.7871.222.79), [upstream C API header](https://raw.githubusercontent.com/Computershik73/venetium-w10m/main/engine/venetium_w10m/capi/venetium_w10m_capi.h).

## `.33` Lumia reproduction and local SDK inventory — 2026-12-23

- Reproduced Alius through its private bot chat using «Подключить устройство». At 15 seconds, the localized recovery panel was visible and the Mini App remained blank. No chat message was sent.
- The `.33` `PortStartup.txt` capture was 62,563 bytes under the 262,144-byte bound. It recorded successful navigation and DOMContentLoaded; the root stayed `DIV 464x0` with no children/text and one module script. The isolated inline module probe again returned `feature=no marker=not_run`. Two matching visual-empty checks produced the recovery panel. This directly confirms that inline modules do not execute in this embedded EdgeHTML WebView and that `.33` kept the diagnostic records; it does not prove Alius depends on that module alone.
- Windows Kits inventory: SDK 10.0.26100.0 is installed for x86/x64/arm64; its `Lib\10.0.26100.0\um\arm` and `ucrt\arm` directories and `bin\10.0.26100.0\arm` are absent. SDK 10.0.22621 ARM32 libraries are also absent. The current Amugram ARM32 build still uses its existing 10.0.18362.0 path. No toolchain or SDK was installed and the project build configuration was not changed.
- This was a historical decision point before user authorization. The separate ARM32 engine build is now underway, while phone capability changes remain gated. Current UWP WebView still lacks WebResourceRequested on build 15063; do not claim Mini App parity until the new engine and bridge run on Lumia.

## `.54` Mini App runtime checkpoint and current API surface — 2026-12-23

- `.54` adds `web_app_toggle_orientation_lock` with the previous UWP auto-rotation preference restored on unlock, navigation and close. Its source contracts, the integrated ARM32 Release, CMS signature, strict block map, device update and startup all passed. On-device orientation behavior remains untested because Alius still does not render.
- Reproduced Alius through «Подключить устройство» on `.54`: `NavigationCompleted success` and `DOMContentLoaded` are recorded, but the root remains `DIV 464x0` with no children or text, one module script, and the recovery panel appears. Frame: `E:\amugram\Logs\device-6229.54-alius-result.png`; trace: `E:\amugram\Logs\device-6229.54-PortStartup.txt`. This confirms the symptom is still present after the `.54` host changes; it does not prove that the module script is the only cause.
- The current official [Mini Apps documentation](https://core.telegram.org/bots/webapps) describes Bot API 10.1; its recent methods include `requestChat`. The official [web event contract](https://core.telegram.org/api/web-events) specifies `web_app_request_chat`. A first literal-name search missed the existing TDLib abstraction: the active ARM `Telegram.Td.winmd` exposes `GetPreparedKeyboardButton`, `KeyboardButtonTypeRequestChat`, `ShareChatWithBot` and `KeyboardButtonSourceWebApp`; `upstream/td_api.tl` defines `getPreparedKeyboardButton`, `shareChatWithBot` and the matching button/source types. No schema update or data migration appears necessary. Remaining work is implementing a constraint-aware chat picker, sharing the selected chat with the bot, and validating success/failure events on the existing TDLib runtime.
- No SDK, external Chromium engine, package capability, signing identity or phone unlock was changed. Continue current-WebView safe work while approval is pending. The Venetium no-JIT prototype still requires acquiring missing ARM32 SDK 10.0.22621 libraries and tools; JIT capability remains out of scope.
