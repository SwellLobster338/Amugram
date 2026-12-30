# Amugram .293 — rich chat-list previews

This build continues the Unigram v13.4 backport and the Lumia 640 chat-list
performance work.

## What changed

- Rich-message rows now use a dedicated short summary modeled on Unigram's
  `PageBlockHelper.GetPreviewText`: headings, lists, quotations, links, audio,
  files, photos, video, maps, tables, collages and slideshows have intentional
  one-line summaries.
- Rich-message drafts now appear in the chat list instead of falling back to the
  last delivered message.
- Text remains bounded to 150 UTF-16 characters / at most 1024 characters if a
  future caller requests a larger preview. Recursive blocks and visited items
  have fixed limits to avoid expensive work on the ARM chat list.
- Formatted spans and custom-emoji IDs keep their offsets through separators and
  clipping. A custom emoji is never cut in half.
- The full message renderer is unchanged; this only changes the list preview.

## Validation

Automated scripts passed: `Test-RichText.ps1`, `Test-ChatPreview.ps1`,
`Test-ChatListPhases.ps1`, `Test-ChatRowBatch.ps1`,
`Test-AvatarRowRefresh.ps1`, `Test-AvatarControl.ps1`, and
`Test-LazyChatLists.ps1`.

The ARM Debug package built and installed over WpMirror on Lumia 640 LTE Dual SIM
(RM-1075). The app launched, a chat opened and returned, and list rows retained
text while scrolling. The account used for this device pass had no formatted-post
preview available in the visible chat list, so that exact visual case still needs
checking with a channel containing a rich formatted post.

- Package: `Amugram_26.10.6012.293_arm_Debug.appxbundle`
- Build log: `E:\amugram\Logs\build293-arm-debug-rich-preview.log`
- Device screenshots: `E:\amugram\Logs\lumia-startup-293.png`,
  `E:\amugram\Logs\lumia-scroll-293.png`, `E:\amugram\Logs\lumia-chat-open2-293.png`,
  and `E:\amugram\Logs\lumia-chat-return2-293.png`.

This is a tested slice of the modernization plan, not completion of the full GUI
or feature backport. The v13.4 inventory remains the source of the next porting
work.