# Phase23.8 — emoji and gift statuses in member lists

Continues Phase23.7. Existing calls, WebRTC ARM32 and H264 payload types are unchanged.

Member templates previously displayed only the plain name, without requesting an emoji status. The shared UserCell already had a status control, but these pages used their own templates.

## Changes

- Add CustomEmojiInlineHelper.UpdateNameStatus for a name followed by an inline status in a RichTextBlock.
- Invalidate old inline holder IDs before rebinding a virtualized row, so late downloads cannot replace a new user's status.
- Use the renderer in the embedded/full member list and search, administrator list, banned-user list, permission exceptions, and the member/search results used when adding administrators or restrictions.
- Keep existing subtitle, avatar, role/tag columns and item-click/context-menu behavior.

## Device checks

1. Check ordinary custom emoji and upgraded-gift statuses in group/channel members and search results.
2. Check administrators, banned members and permission exceptions.
3. Scroll repeatedly between users with different statuses and users without a status; verify no old icon remains after recycling.
4. Check long names, role/tag columns, profile navigation and context menus.

Build log: `_chat_archives/phase23.8-member-status-arm32.log`.

Validation: Debug|ARM build completed with exit code 0, including C# and XAML
compilation and package generation. Output:
`Amugram/AppPackages/Unigram_26.10.6012.107_Debug_Test/Unigram_26.10.6012.107_arm_Debug.appxbundle`.
Subsequent device feedback: the user confirmed member-list statuses display
correctly. Sparkle placeholders during loading are removed in Phase23.9.

## Proposed next verification

The user subsequently confirmed quotes and shared media work correctly.
These checks are closed. No older roadmap is reconstructed from assumptions here.
