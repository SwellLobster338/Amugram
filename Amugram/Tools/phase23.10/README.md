# Phase23.10 — empty custom-emoji slots and profile/settings audit

Continues Phase23.9; no calls, WebRTC or H264 source changes.

## Custom emoji

- Central placeholder policy: show no ordinary fallback glyph while a custom
  emoji or gift downloads. Ordinary emoji without a custom entity are preserved.
- Apply the empty policy to message text, album captions, reactions, statuses,
  drawer cells and forum topic icons through CustomEmojiInlineHelper.
- Chat previews now render custom emoji for emoji-only messages, messages with
  more than four emoji and long messages. Previously these cases switched to
  plain text and displayed the fallback glyphs permanently.
- Limit rich chat previews to 120 UTF-16 units for ARM32 list performance,
  cutting before an emoji entity or surrogate pair crossing the boundary.
- Mask custom-emoji entity ranges in plain chat previews, including drafts and
  forum brief text, without changing text offsets or unrelated ordinary emoji.
  These plain-only paths do not gain a new animated renderer in this change.
- Clear recycled pack-icon content and binding IDs in the emoji drawer.

## Profile and settings (main pages)

- Refresh/clear both profile emoji-status hosts when the current chat changes,
  rather than retaining the previous user's status on group/channel profiles.
- Reset the shared-media extra tab when changing profiles and when a user has
  no common chats, to avoid showing an old common-chat tab.
- Update the compact header subtitle for user status, basic groups and
  supergroups, alongside the main subtitle.
- Ignore private-user/full-info updates queued for another profile.
- Show the current user's actual emoji/gift status beside their name on the
  settings landing page, using the same empty loading policy.
- Inspected the landing-page navigation handlers and conditional API-contract
  XAML. Phone/device interaction with settings subpages remains unverified.

## Validation

`verify-preview-text.ps1` compiles the actual pure masking method extracted from
the source with minimal TDLib-shape stubs. It checks ordinary emoji retention,
custom surrogate pairs, ZWJ sequences, UTF-16 length, malformed ranges and null
input. Run with PowerShell 7. All checks passed.

ARM32 build log: `_chat_archives/phase23.10-emoji-profile-arm32.log`.
Debug|ARM compilation and packaging succeeded (exit code 0).
Output: `Amugram/AppPackages/Unigram_26.10.6012.109_Debug_Test/Unigram_26.10.6012.109_arm_Debug.appxbundle`.
Device checks below remain unverified for this phase.

## Device checks

1. Scroll a chat list with uncached custom emoji, emoji-only messages, more than
   four custom emoji, long captions, drafts and forum chats.
2. Check custom emoji in messages, album captions, reactions and the drawer;
   check that ordinary emoji in mixed text remain visible.
3. Open a user with a gift/status, then a group/channel and another user with no
   common chats. Check both profile headers and the extra shared-media tab.
4. Scroll the profile into its compact header and check online/last-seen and
   member/subscriber text. Open settings and check the current user's status.
