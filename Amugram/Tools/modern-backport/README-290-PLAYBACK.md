# Amugram .290 — full-screen music player

Windows 10 Mobile 15063, ARM32. The compact playback bar now opens a dedicated
mobile player page. It uses the existing playback service and playlist, so the
screen does not create a second media session.

## Changes

- The full player has a localized page title, track and artist labels, seek bar,
  elapsed/total time, previous/play/next, repeat, close/clear, volume, playback
  speed and a queue.
- The compact bar is hidden while the full player is open and returns on back
  navigation.
- Tapping the active queue row no longer reassigns the current `MediaPlayer`
  source; that assignment could clear the active item on W10M. If paused, the
  active row resumes playback. Other entries still go through the shared queue.
- Seek commits the thumb position even when W10M reports pointer capture loss
  before the normal pointer-release event.

## Validation

Built the ARM Debug appxbundle at revision `.290`, installed it over USB, and
launched it on Lumia 640 LTE Dual SIM (RM-1075). On-device verification used the
existing `Trans - 666.mp3` message:

- Opened the full player from the chat playback bar; compact bar was not duplicated.
- Tapped the active queue row while playing and while paused; playback remained
  loaded and the paused track resumed.
- Tapped the seek bar and confirmed the displayed position changed immediately.
- Verified pause/play, 1x/2x playback-rate toggle, repeat toggle and back to chat.
- Confirmed the compact player returned in chat and playback state was retained.
- Restored the track to paused, 1x speed and repeat off at the end of validation.

Existing targeted checks passed: `Test-PlaybackQueue.ps1` and
`Test-PlaybackBanner.ps1`.

## Limits

The account's test queue had only one audio item, so moving between different
tracks and next/previous with a multi-item playlist were not verified. The tested
file had no artist metadata, so the player correctly displayed the localized
unknown-artist value. Validation covers the playback page and controls, not every
music/profile screen or full visual parity with the newest Telegram clients.

Build log: `E:\amugram\Logs\build290-arm-debug-playback-final.log`.
Package: `Amugram_26.10.6012.290_arm_Debug.appxbundle`.
Follow-up observation: after restarting the track from its queue row once the track
had ended, that audio bubble was absent in the first chat frame after returning
from the player. It reappeared after leaving and reopening the chat; a subsequent
plain player open/back kept it visible. The server message was not lost, but this
intermittent immediate redraw issue remains unverified and is recorded for the
next media-list pass.