# Phase23.9 — no substitute emoji while a status loads

Use an empty placeholder for emoji/gift statuses in member lists and shared
chat/user/profile status controls. Show the actual custom emoji/gift when its
sticker finishes loading; do not display the ordinary sparkle glyph first.
Keep the reserved status dimensions to avoid shifting the name during loading.
Fallback glyphs for custom emoji inside message text remain unchanged.

## Device feedback

The user confirmed Phase23.8 member-list statuses work. The earlier private-chat
header fix, expandable quotes and shared media are also confirmed working.
Those reported issues are closed; no further ordered roadmap is available in
the retrieved conversation preview/local notes.

Call/WebRTC/H264 sources are unchanged.
Build log: `_chat_archives/phase23.9-empty-status-arm32.log`.

Validation: Debug|ARM build and packaging succeeded (exit code 0).
Output: `Amugram/AppPackages/Unigram_26.10.6012.108_Debug_Test/Unigram_26.10.6012.108_arm_Debug.appxbundle`.
