# Amugram .294 — rich chat-list previews

This is the installed ARM Debug checkpoint for the Unigram v13.4 chat-list
preview backport.

The preview projection follows Unigram's PageBlockHelper summary model. It
supports headings, paragraphs, quotations, lists and their markers, media/file
labels, maps, tables, buttons, rich drafts and custom-emoji offsets. It limits
recursion and visited blocks for ARM32 list performance, caps output, preserves
formatting entities, and avoids clipping through custom emoji. The ordinary full
message renderer remains unchanged.

## Checks

- Rich text and structured preview unit checks passed, including leading empty
  blocks, clipping boundaries, custom-emoji IDs/offsets and styled headings.
- Chat row phase/recycling, batched updates, avatar refresh/control and lazy-list
  checks passed.
- ARM Debug package built and installed on Lumia 640 LTE Dual SIM (RM-1075).
  The client launched; list scrolling, chat opening and return all worked and row
  text remained visible.
- The account had no rich post visible in its list during this device pass, so a
  live channel preview still needs a visual check with an appropriate post.

Package: Amugram_26.10.6012.294_arm_Debug.appxbundle
Build log: E:\amugram\Logs\build294-arm-debug-rich-preview.log
Screenshots: E:\amugram\Logs\lumia-startup-stable-294.png,
E:\amugram\Logs\lumia-scroll-294.png and E:\amugram\Logs\lumia-chat-return3-294.png.