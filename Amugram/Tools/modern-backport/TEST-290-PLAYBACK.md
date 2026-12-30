# .290 playback device checklist

Device used: Lumia 640 LTE Dual SIM (RM-1075), connected through WpMirror.

- [x] Package reports version 26.10.6012.290 and launches to chat list.
- [x] Existing `Trans - 666.mp3` message plays.
- [x] Compact playback bar opens “Музыкальный плеер”.
- [x] Compact bar is hidden on the full-player page.
- [x] Active queue-row tap does not clear the current track.
- [x] Active row resumes the track when it is paused.
- [x] Seek-bar tap changes playback position.
- [x] Pause/play, 1x/2x and repeat controls respond.
- [x] Back navigation returns to chat and restores the compact bar.
- [ ] Multi-track queue: unavailable in the test chat; next/previous across tracks
      still needs a playlist with at least two playable audio messages.

Targeted host checks passed: `Test-PlaybackQueue.ps1`, `Test-PlaybackBanner.ps1`.
- [!] After restarting the ended track from its queue row, its bubble was missing in one immediate return frame, then restored after reopening the chat. A plain open/back retest did not reproduce it; verify redraw after end/restart in later media regression work.
