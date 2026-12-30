# Amugram .296 — poll answer photos

This slice follows the poll media affordance and draft model in the pinned
Unigram v13.4 source (`Telegram/Controls/PollMediaButton` and
`Telegram/Entities/PollMediaDraft`). A photo can now be attached to an individual
answer, previewed, replaced or removed. The poll editor carries the `InputPollMediaPhoto`
through the existing `InputMessagePoll` adapter. Picked files are copied into
app-owned temporary storage before the existing message photo factory prepares
the TDLib upload; the row preview decodes at 72 pixels for ARM32.

The editor prevents submission if an answer still has a photo but no text. It
shows that validation beside the answer list instead of opening a second modal
dialog over the poll editor. The file picker accepts JPEG and PNG only.

## Validation

- ARM Debug build succeeded at `26.10.6012.296`; the bundle was updated on Lumia
  640 LTE Dual SIM (RM-1075).
- The app launched and list/chat navigation rendered at `.296`.
- `Test-PollOptionMedia.ps1` checks XAML/resource parsing and the production
  upload-to-poll wiring.
- I did not reach the poll editor or choose a photo on the device in this pass.
  The Telegram request and server-side display therefore remain unverified.

## Not included in this slice

Videos, stickers, links and locations on answer options; media in the question,
description or quiz explanation; country restrictions and the complete modern
poll editor are still outstanding. These controls are not shown as implemented.

Build log: `E:\amugram\Logs\build296-arm-debug-poll-media.log`.
Package: `Amugram_26.10.6012.296_arm_Debug.appxbundle`.
Reference: [Unigram v13.4](https://github.com/TelegramMessenger/Unigram/tree/v13.4).
