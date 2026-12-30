# Phase24.21 — avatar updates and download priority

Install over .213 without removing Amugram or clearing its account/database.

The supplied .213 log shows chat data arriving soon after authorization, then an EventAggregator error in MainPage's UpdateFile subscriber. The prior optimization read MainPage.ViewModel (the XAML DataContext property) from the TDLib receive thread before dispatching. UWP forbids that cross-thread XAML access. MainPage now captures its ProtoService in a readonly field during UI construction, uses that field to resolve owners before mappings are cleaned, and only accesses controls inside the UI callback.

Completed avatar updates now locate the currently displayed main/folder list rather than always targeting the main list. Requests for visible small chat/user/invite avatars use priority 32; custom emoji use 16. Initials remain visible while downloads are pending; completed cached images appear immediately. Active downloads are not repeatedly requested.

Subscriber errors now record the exception detail and HRESULT in PortStartup.txt, limited to five reports. The five-minute/64 KiB startup log remains bounded. Optimized Retail ARM32 TDLib/OpenSSL/zlib from .213 and all other native/call binaries remain unchanged.

Validation: actual extracted UpdateFile handler tested with background DataContext access explicitly rejected, file owner mapping removal before UI callback, contacts and an active folder; 10000-event batching tests; actual avatar helper tests for priority, cached photos, placeholders, active-download suppression and Saved Messages; ARM32 package, signature and dependency checks. No purchases or Premium used.

Device checklist:
1. Update over .213. Check when avatars appear in the main list without scrolling away and back.
2. Switch to a chat folder and check avatars there; scroll some additional rows into view.
3. Close/reopen twice. Cached avatars should appear quickly. Check normal chat/message loading remains fast.
4. If avatars still take about a minute, wait three minutes and send PortStartup.txt before restarting. The UI error is addressed, but the actual network transfer time has not been measured on a device.

All earlier constraints remain: Windows 10 Mobile 15063, ARM32, original call/WebRTC binaries and H264 PT104/105, story switch affecting only the main feed, no Saved Messages topics.

Backup: _chat_archives/phase24.21-before.zip.
