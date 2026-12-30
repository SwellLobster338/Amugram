# Phase24.1a — startup compatibility repair

Reported on the phone: Phase24.1 exits on the logo, before displaying chats.
No on-device exception or crash dump has been supplied; the exact cause of that
startup failure is not yet established. This package needs a phone launch check.

Changes:

- Settings feature entries are declared in XAML. MainPage no longer dynamically
  modifies SettingsFlyout during its constructor; popup creation happens on click.
- ModernFeaturesStore is created lazily and its update errors are isolated from
  the established authorization/chat receive pipeline, with runtime diagnostics.
- Removed direct StackPanel.Spacing access from Phase24 popup/card code and
  Phase24.0 translation. This API requires build 16299 and is absent on 15063.
  MobileStackPanel applies stable child margins, retaining existing margins and
  handling hidden/removed children and orientation changes.
- Debug managed exception handling also saves the complete exception to
  LocalState/PortLastUnhandled.txt before attempting the TDLib logger.

Install the update over the existing application and first verify cold launch,
  chat list, reopening after closing, and switching into/out of a conversation.
Then open Settings → … → Stories / Saved topics / Gifts / Business, and a manual
translation. The full feature checklist remains TEST-PHASE24.1.md.

Checks: Test-MobileStackPanel.ps1 exercises the actual margin code with UI stubs;
Test-Phase24.1.ps1 checks the existing feature logic. Neither substitutes for
an actual ARM32 phone launch or rendered UI check.

Final artifact: 26.10.6012.123 Debug ARM; build and native hash results are recorded
in _chat_archives/phase24.1a-final-build.log and phase24.1a-native-check.txt.
