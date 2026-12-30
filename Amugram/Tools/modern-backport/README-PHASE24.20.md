# Phase24.20 — optimized native Telegram synchronization

Install over Amugram .211. Do not delete the app or clear its database for the first test.

The .211 package was verified to contain the Debug ARM32 Telegram.Td.dll from the TDLib SDK. That native build uses /Od and /Ob0. Managed UI optimizations do not optimize TDLib or its generated native-to-managed object conversion.

The ARM SDK reference now explicitly selects Retail, including optimized TDLib, OpenSSL and zlib. The SDK's WinMD reference is shared by Debug and Retail, so the managed Telegram API stays identical. RLottie uses the same compatible zlib1.dll rather than packaging another copy. Debug call/native binaries and their runtime dependency remain unchanged.

Evidence from the supplied fresh-login .211 log: the first LoadChats request remained pending for roughly 50 seconds, while accumulated managed update processing was about 1.4 seconds. These counters do not measure work inside TDLib or native object conversion before OnResult. The log therefore does not prove a network problem. Selecting an optimized native build addresses a concrete packaging defect; phone measurements are still needed to establish its effect on the two-minute delay and heating.

Validation: ARM32 build, package signature and block maps; packaged TDLib and dependencies match SDK Retail exactly; unchanged WinMD API and call/WebRTC DLL hashes; zlib exports required by RLottie; framework runtime dependencies; shared chat loader and 10000-event UI batching tests.

Device checklist (no Premium or purchases):
1. Update the existing installation. Open it and record time until the first chats appear and until a normal chat shows messages. Check both the main list and your folders.
2. Let synchronization finish, close/reopen twice, and compare time and heating. Do not reinstall between these runs.
3. Check avatars, photos and animated stickers (the zlib dependency also serves RLottie).
4. Check a normal voice/video call and camera toggle.
5. If the list still stalls, send PortStartup.txt from this build and say whether it was the first run after login or an ordinary restart. Startup sampling now covers the first five minutes, retaining the existing 64 KiB file limit, so delays that start after two minutes remain visible.

Calls, ARM32 WebRTC and H264 PT104/105 are preserved. Stories.ShowOnMainPage still affects only the main feed. Saved Messages topics remain removed. No claim of complete current-client parity or measured device speedup is made.

Backup of the changed project configuration and startup logger: _chat_archives/phase24.20-before.zip. Rollback uses the prior SDK selection; no database format or account identity change was introduced.
