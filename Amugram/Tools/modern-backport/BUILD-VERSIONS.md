# Package revisions

Every newly delivered package with changed application code must have a new
revision. The user explicitly requested this on 2026-10-31. Do not repeatedly
overwrite a delivered revision during the GUI port.

The manifest and the matching `BuildNNN.targets` must pin the same revision;
build with `AppxAutoIncrementPackageRevision=false` so Debug/Release compilation
does not silently change it. Check the identity inside the resulting bundle.

- .281: earlier GUI-port checkpoint. Device log `PortLastUnhandled (13).txt`
  reports a null-reference failure while materializing Settings. Superseded by
  the .282 fix; do not offer .281 as the current test package.
- .282: explicit lazy Settings host and null-safe navigation attachment. ARM
  Debug/Release compilation and lifecycle regression tests passed. Signed Release
  package, content hashes and retained ARM libraries are verified. Confirmation
  on the affected phone is still required.
- .284: story photo export now uses TDLib's 1080x1920 dimensions; story video export
  targets 720x1280 and keeps its aspect ratio. ARM Debug appxbundle generation
  completed, but that artifact is unsigned and story publishing has not yet been
  confirmed on the Lumia.
- .285: story video editing now uses a touch trim timeline with five small,
  one-time-decoded thumbnails and a selectable cover frame. ARM Debug appxbundle
  generated and its inner manifest confirms .285. It is unsigned; trimming,
  export and publishing still need device validation. Build log:
  `E:\amugram\Logs\build285-arm-debug-story-trim.log`.

Next changed package after .286 must use .287 or higher.

- .286: adds story forwarding from the story viewer through TDLib, and applies
  lazy, batched custom-emoji loading plus debounced emoji search for ARM devices.
  ARM Debug appxbundle built and installed over USB on Lumia 640 LTE Dual SIM
  (RM-1075), updating .270 without removing app data. The app launched and the
  emoji/sticker picker opened; the Hot Cherry pack loaded. At idle, one Device
  Portal sample showed Amugram.exe at 0% CPU and about 36 MB working set. There
  were no active stories on the account, so story forwarding could not be
  exercised without publishing or sending one. The package uses a workstation-
  local test certificate; its public `.cer` is in the `.286_Debug_Test` folder.

- .287: added a compact mobile playback bar and kept the existing playback
  service as the sole owner of media state. The ARM app was installed on the
  Lumia and basic audio playback was confirmed.
- .288: added a full-screen mobile player page, opened from the compact bar.
  Initial device use found the compact bar duplicated on top of the player;
  the queue-row and seek-release behavior also needed follow-up fixes.
- .289: fixed seek commits when the slider releases pointer capture before the
  PointerReleased event. Lumia testing confirmed tapping the seek bar changes
  position. Queue selection of the active track still exposed a TDLib/MediaPlayer
  source-reset bug.
- .290: hides the compact bar while the full player page is active, localizes its
  title, and avoids assigning the active message to MediaPlayer.Source again when
  its own queue row is tapped. ARM Debug bundle built and installed over USB on
  Lumia 640 LTE Dual SIM (RM-1075). Device checks confirmed full-player opening,
  single-row queue selection without losing playback, seek, pause/resume, 1x/2x
  rate, repeat, and returning to the chat with playback retained. The test queue
  contained one track, so next/previous across multiple tracks was not exercised.
  Build log: `E:\amugram\Logs\build290-arm-debug-playback-final.log`
  Follow-up: after restarting the ended track from its queue row, the audio bubble
  was absent in one immediate chat frame but returned after reopening the chat.
  A plain full-player open/back retest kept it visible. No server-message loss was
  observed; intermittent row redraw after end/restart remains on the media watchlist.
- .291: first chat-list phase pass. Lumia scroll testing exposed a regression where
  stale phase-2 work could erase a recycled row's text; superseded by .292.
- .292: fixed stale chat-row callbacks by assigning the container's chat tag only
  during phase 0 and checking it before phase 2. ARM Debug package built, installed
  and launched on Lumia 640. Repeated scrolls, open-chat and return kept row text
  intact. Chat-list phase, batching, avatar and lazy-list regression scripts passed.
- .293: chat-list previews now follow Unigram v13.4's rich-block summary behavior,
  including heading/list structure, media labels, rich drafts and bounded custom-
  emoji entity offsets. ARM Debug package built and installed on Lumia 640; launch,
  chat open/back and repeated scroll passed. Automated rich-text, preview, phase,
  row-batching and avatar checks passed. No rich post was available in the tested
  list for a live preview check. Build log: `E:\amugram\Logs\build293-arm-debug-rich-preview.log`.
  Package: `Amugram\AppPackages\Amugram_26.10.6012.293_Debug_Test\Amugram_26.10.6012.293_arm_Debug.appxbundle`.- .294: hardens bounded rich chat previews for empty blocks so separators do not
  drift when a structured post begins with a textless block. ARM Debug built and
  installed on Lumia 640; the app launched, the list scrolled, a chat opened and
  returned without losing rows. Rich preview clipping/empty-block, rich-draft,
  recycling, batching and avatar tests passed. A live rich post was unavailable
  for visual confirmation on the phone. Build log: `E:\amugram\Logs\build294-arm-debug-rich-preview.log`.
  Package: `Amugram\AppPackages\Amugram_26.10.6012.294_Debug_Test\Amugram_26.10.6012.294_arm_Debug.appxbundle`.
- .295: initial poll-option photo attachment build following Unigram v13.4's
  poll-media flow. ARM32 Debug bundle installed and launched on Lumia 640; chat
  navigation rendered. The poll editor and photo attachment path were not reached,
  so server upload behavior was not verified. Build log:
  `E:\amugram\Logs\build295-arm-debug-poll-media.log`.
  Package: `Amugram\AppPackages\Amugram_26.10.6012.295_Debug_Test\Amugram_26.10.6012.295_arm_Debug.appxbundle`.
- .296: refines the same feature with inline validation, avoiding a nested modal
  when a photo answer has no text, and restricts photo selection to JPEG/PNG.
  ARM32 Debug package installed and launched on Lumia 640; chat navigation rendered.
  The poll editor, photo picker and upload were not exercised on-device. Build log:
  `E:\amugram\Logs\build296-arm-debug-poll-media.log`.
  Package: `Amugram\AppPackages\Amugram_26.10.6012.296_Debug_Test\Amugram_26.10.6012.296_arm_Debug.appxbundle`.
- .321: adds the first Communities UI slice on TDLib 1.8.67: create from a
  supergroup/channel, show associated chats, open a chat, and rename when
  permitted. ARM32 Debug bundle built with `Build321.targets` and installed as
  an update on Lumia 640 LTE Dual SIM (RM-1075); Device Portal confirmed the
  Amugram process launched. WpMirror returned `Cannot open the device (error 5)`,
  so community screens, account operations and server round-trips are not device
  verified. TDLib 1.8.67 lacks the management operations needed for membership,
  administrator changes and community deletion. Build log:
  `E:\amugram\Logs\build321-arm-debug-community-final.log`.
  Package: `Amugram\Amugram\AppPackages\Amugram_26.10.6012.321_Debug_Test\Amugram_26.10.6012.321_arm_Debug.appxbundle`.
- .322: exposes the message-type search filter button and adds the TDLib filters
  for photo/video, voice/video-note, chat-photo, mention and unread mention.
  ARM Debug package built and installed on Lumia 640. The first UI pass did not
  establish that the type list rendered correctly; superseded by .323. Build
  log: `E:\amugram\Logs\build322-arm-debug-search-final.log`.
  Package: `Amugram\Amugram\AppPackages\Amugram_26.10.6012.322_Debug_Test\Amugram_26.10.6012.322_arm_Debug.appxbundle`.
- .323: adds the dedicated autocomplete template and container guards for search
  media filters, plus accessibility text for the filter button. ARM Debug bundle
  built with `Build323.targets`, installed over USB on Lumia 640, and its launch
  and list navigation were confirmed through `LumiaControl.ps1`. Device UI
  confirmed opening the filter list and selecting photo/video, voice/video-note
  and chat-photo filters without running a search. Search results and mention
  filters in a group remain unchecked. Manifest identity/version/ARM/OS range
  were inspected in the bundle. Build log:
  `E:\amugram\Logs\build323-arm-debug-search-final.log`.
  Package: `Amugram\Amugram\AppPackages\Amugram_26.10.6012.323_Debug_Test\Amugram_26.10.6012.323_arm_Debug.appxbundle`.
- .324–.329: iterative search-field UI refinements. `.324–.325` separate the
  media-filter state and correct its placeholder/chip; `.326` handles the
  keyboard Search key; `.327–.329` refine the search button and route it through
  the view model. These revisions were built and installed during device checks;
  their packages are retained under their own versioned directories.
- .330: moves the search button into a dedicated right-hand column so it remains
  visible beside the query field. ARM32 Debug bundle built with `Build330.targets`,
  manifest inspected (identity `SwellLobster338.Amugram`, version
  `26.10.6012.330`, architecture `arm`, Windows `10.0.15063.0`–`10.0.18362.0`),
  and installed over USB on Lumia 640 LTE Dual SIM (RM-1075). On-device checks
  confirmed app launch, filter-list scrolling to the combined photo/video and
  voice/video-note options, and a correctly rendered photo/video chip without
  the erroneous `от:` prefix. The search button was visible and pressed, but the
  server result change and keyboard dismissal were not conclusively confirmed.
  Mention filters in a group and chat-photo filtering remain to be checked.
  Build log: `E:\amugram\Logs\build330-arm-debug-search-final.log`.
  Package: `Amugram\Amugram\AppPackages\Amugram_26.10.6012.330_Debug_Test\Amugram_26.10.6012.330_arm_Debug.appxbundle`.
- .331: makes the search button focusable and moves focus to it after dispatching
  a query so the Lumia soft keyboard closes. ARM32 Debug bundle built with
  `Build331.targets` and installed as an in-place update on Lumia 640. Device
  test entered a unique repeated-character query, pressed Search, and confirmed
  the field lost focus, the keyboard closed, and the app remained active. Search
  result state was not evaluated. Build log:
  `E:\amugram\Logs\build331-arm-debug-search-final.log`.
  Package: `Amugram\Amugram\AppPackages\Amugram_26.10.6012.331_Debug_Test\Amugram_26.10.6012.331_arm_Debug.appxbundle`.
