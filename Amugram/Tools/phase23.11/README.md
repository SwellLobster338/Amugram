# Phase23.11 — chat-preview emoji spacing and download settings

Includes the reported inline overlap fix in the next combined update.
No call, WebRTC ARM32 or H264 source changes.

## Chat-list preview

Use a dedicated inline holder with a fixed 19-pixel slot for a 15-pixel emoji,
2 pixels of padding on each side and a clip on the holder itself. The actual
sticker keeps its original 15-pixel size. Both empty and loaded states reserve
the same width, preventing adjacent text from using the emoji's visual space.
Ordinary fallback glyphs remain hidden.
This needs visual verification on the phone against the reported screenshot.

## Continued settings audit: automatic media download

- Saving a category on the existing Wi-Fi settings page preserves its cellular
  flags. Previously the save rebuilt the mode from zero and dropped them.
- All four immutable category updates retain the global disabled flag.
- Refresh the parent page's settings/enable bindings on navigation back, and
  notify the settings binding when toggling global automatic download.

Validation script `verify-auto-download.ps1` compiles the real immutable update
methods and the real save logic with a test-only constructor. All four categories
passed cellular-flag, disabled-state, unrelated-category and size-limit checks.
Run the script with PowerShell 7.

Build log: `_chat_archives/phase23.11-inline-auto-download-arm32.log`.
Debug|ARM compilation and packaging succeeded (exit code 0).
Output: `Amugram/AppPackages/Unigram_26.10.6012.110_Debug_Test/Unigram_26.10.6012.110_arm_Debug.appxbundle`.

## Device checks

1. Check the custom emoji in the reported photo-caption preview: no text overlap
   before or after loading. Also check adjacent custom emoji and mixed text.
2. Change the Wi-Fi auto-download category/size limit and return to Data and
   Storage; check the summary updates immediately.
3. Check that saving Wi-Fi categories leaves cellular preferences intact.

## Audit progress

Main profile/settings: Phase23.10. Automatic download: this phase.
Privacy/security and notification pages have been read at the navigation level;
their detailed behavior and device interaction remain to be checked.
