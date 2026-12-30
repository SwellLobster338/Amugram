# Phase24.10c — .175 startup staging

## Findings
The supplied .174 startup traces stop during MainPage.InitializeComponent.
Both traces show a roughly 12-second gap between the App constructor finishing
and window initialization. Background heartbeats continue while the UI has not
produced its first recorded pulse. Opus registration takes only 30–50 ms.
The last recorded memory use is about 59 MiB of a 390 MiB limit.
No managed unhandled exception or native fatal error was captured.
The report that the application eventually started on the tenth attempt confirms
intermittent reproduction, but does not establish the exact cause of termination.

## Change
Foreground startup now activates the lightweight loading view and awaits its
CompositionTarget.Rendering event, with asynchronous continuations and an idle
dispatcher yield, before creating and configuring the service locator.
Background activation still configures services before handling notifications.
The gate removes its rendering subscription on both success and activation failure.
Child ChatsPage and SettingsPage constructors now have additional XAML markers.
Process-entry logging, independent heartbeats and early TDLib logs remain enabled.

This is a startup mitigation and diagnostic build. A successful build does not
prove the phone crash is resolved. If rendering never arrives, the trace will
identify that boundary.

## Validation
- Test-FirstStartupFrame.ps1 passed: real frame-gate source, rendering wait,
  subscription cleanup, asynchronous continuation and once-only service setup.
- Test-StartupActivation.ps1 passed: delayed codec registration and repeated activation.
- Test-StartupDiagnostics.ps1 passed: startup journal, background heartbeat,
  concurrent locale cache and native logging order.
- ARM Debug build succeeded: 0 errors, 69 warnings.
- Actual bundle manifest version: 26.10.6012.175.
- All 151 dependency DLL hashes match .174, including native call components.
  Existing ARM32 WebRTC/native binaries were reused; no H264 PT changes were made.

Build evidence: _chat_archives/phase24.10c-build.log,
phase24.10c-native-check.txt and phase24.10c-all-dll-check.txt.

## Device checklist (no Premium or purchases)
1. Install .175 over the existing build without deleting application data.
2. Fully close the application and open it again 3–5 times.
3. Reboot the phone and repeat a cold launch.
4. Check chat list, one private chat and notification opening.
5. If it terminates again, copy PortStartup.txt, PortStartupPrevious.txt and
   tdlib_log.txt immediately after the failed launch. PortLastUnhandled.txt is
   optional: its absence means no exception was captured by that handler.

Package:
Amugram/AppPackages/Unigram_26.10.6012.175_Debug_Test/Unigram_26.10.6012.175_arm_Debug.appxbundle

