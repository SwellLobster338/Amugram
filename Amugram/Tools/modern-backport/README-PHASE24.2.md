# Phase24.2 — translation, paid private messages, feature placement

Reference UI: UnigramDev/Unigram develop snapshot b6eeb455251aa34cda8ba2256679cecf1fec4a03.
Additional ChatView/MainPage/SettingsPage/ProfilePage and payment preparation sources
were saved under upstream/Telegram for inspection; they are not compiled into W10M.

- Manual translation used null for TranslateMessageText.Tone. Changed to an empty
  string required by WinRT string marshaling. The popup displays detailed TDLib
  error codes/messages or exception text instead of discarding the diagnostic.
  UpdateChatIsTranslatable is now applied to the cached chat so the top translation
  button appears when TDLib detects a translatable chat after initial loading.
- Premium is checked before checklist creation/sending. The user's failed checklist
  was sent from a non-Premium account. Failed messages now expose their exact server
  error through a contextual action.
- Paid private/group messages: outgoing price hint next to/in the composer;
  explicit recipient/count/total confirmation, price-limited approval scoped to a
  send batch and chat; amount provided in message options, album amounts summed.
  Declining confirmation happens before clearing the text composer. Navigation,
  changed prices, exempt users/admins, retries and unsupported scheduling are handled.
  Quick reply sends in paid chats remain explicitly unsupported because their native
  shortcut-send API lacks a payment authorization field.
- Removed common Phase24 menu entries. Checklist/gift/quick replies are in attachments;
  chat translation and Saved topics have their own top buttons; Business/my stories/
  own profile are settings rows; gifts/stories/channel messages are profile actions.
  Existing main story strip, native calls, codecs and rich rendering are retained.

This changes entry-point placement, not full modern-client page parity. Profile
actions still open the existing simple mobile dialogs; true modern profile tabs,
Business pages and story editor remain future work.

Verification: Test-Translation.ps1 compiles actual translation/error methods against
UI/data stubs; Test-PaidMessages.ps1 compiles actual payment preparation and price
helper with service/dialog stubs. Existing Phase24.1/preview tests are retained.
Build/device verification and package hash logs: _chat_archives/phase24.2-release-build.log
and phase24.2-native-check.txt. Final package: 26.10.6012.129 Debug ARM.
Phone testing checklist: TEST-PHASE24.2.md. No on-device validation claimed.
