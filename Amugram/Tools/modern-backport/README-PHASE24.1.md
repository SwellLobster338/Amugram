# Phase24.1 — combined W10M ARM32 feature backports

Implemented in the local source tree, building on Phase24.0 and the existing working
Phase23 fixes. Reference remains UWP v12.10.7 / develop snapshot recorded in `upstream/reference.json`.
Native API shapes were checked against the installed ARM TDLib WinMD; upstream translation/Stars
checkout and the primary TDLib schema under `upstream/` informed API usage.

## Included

- Checklists: message cards, completion toggles with rollback on errors, creation,
  edit with stable existing task IDs/completion state, append-only task UI for users
  without edit rights, server limits and event/chat-list summaries. Unchanged rich
  task/title entities are preserved on save.
- Saved Messages source topics: session-scoped updates, ordered/paged browser,
  pin/unpin, topic history, local filtering and server search, message navigation.
- Stories: active feed, per-chat stories, profile/archive paging, existing ARM32
  photo/video viewer/reactions/replies, ready photo/MP4 creation, profile visibility,
  caption/audience edits, delete. Closing a new preview invalidates pending loading.
- Gifts: ordinary/upgraded message cards with sticker visuals, own/other profile
  received-gift lists and paging, own visibility, upgrade quote, transfer and sending.
  Management is gated by owner context; the server remains authoritative.
- Paid media: locked media labels/price, native Stars form with explicit amount
  confirmation, refreshed message after checkout, unlocked photo/video playback.
- Channel DMs: channel enable/price settings, administrator topic inbox and scoped
  histories, subscriber conversation, text sending, price consent, paging and search.
  Admin-only topic APIs are not used for the subscriber conversation.
- Business: start page/address/hours/time zone, quick reply create/add/edit/rename/
  delete/send, greeting/away shortcuts and category recipients, offline/schedule mode,
  Business links and bot connect/disconnect. Unedited individual recipients, exclusions,
  location coordinates, greeting sticker and custom schedule are retained.
- Translation: manual Phase24.0 translation retained; explicit per-account/per-chat
  automatic incoming text/caption translation added following user's specific approval.
  Original message content is preserved; changed text invalidates stale translations;
  old navigation/language responses are ignored. Sequential requests/backoff avoid floods.
  Secret chats are excluded. Premium/group automatic translation capability is checked.
- Speech recognition: explicit per-message voice/video-note action when permitted by
  MessageProperties, pending text/polling, close cleanup, server errors and protected selection.

## Validation and release

- `Test-Phase24.1.ps1` passed. It compiles the actual extracted task/hour methods and
  actual ModernFeaturesStore with small data stubs. Checks IDs, duplicate labels,
  immutability, complete-week/overnight roundtrip, overlap checks, concurrent updates,
  account/topic isolation, shortcut deletion and logout cleanup.
- Debug|ARM build/packaging with `BuildProjectReferences=false`: 0 errors, 66 warnings.
  Log: `_chat_archives/phase24.1-build.log`.
  Final package: `Amugram/AppPackages/Unigram_26.10.6012.121_Debug_Test/Unigram_26.10.6012.121_arm_Debug.appxbundle`.
- All six native DLLs in the combined package match Phase24.0 SHA256 values. This includes
  `Telegram.Td.dll`, `Unigram.Native.dll`, `Unigram.Native.Media.dll`, `libtgvoip.dll`
  and the two ARM crypto libraries. No calls/WebRTC/H264 native sources were edited.
  Final comparison output: `_chat_archives/phase24.1-native-check.txt`.
- Live Telegram responses, real transactions and W10M UI/playback require device testing.
  The device checklist explicitly lists incomplete scenarios; compilation is not runtime verification.

Device checks: `TEST-PHASE24.1.md`. This is an experimental combined release, not a claim
that every feature of current UWP has been fully ported. See that file and ROADMAP for remaining work.
