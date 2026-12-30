# Phase23.12 — privacy and notification settings preservation

Continues the settings audit after Phase23.11. No call, WebRTC ARM32 or H264
source changes. Account settings are only changed by the app's existing UI
actions; development validation uses shape stubs and local builds.

## Notifications

- Retain SoundId, story mute/default/sound/poster settings, mention and pinned
  flags when the user changes alerts or message previews.
- Preserve a timed mute when editing preview; explicitly turning alerts off
  still sets a permanent mute and turning them on unmutes the scope.
  Subtract elapsed time since the snapshot was received, so preview edits do
  not restart a timed mute or restore one that has already expired.
- Keep the fetched snapshot immutable; server updates no longer set mention
  and pinned flags to false.
- Disable the two editable scope checkboxes until a snapshot loads and while a
  save is pending. Show a TDLib error and restore the last known values on failure.
- Wait for successful server reset before resetting local in-app settings and
  refreshing scopes/exceptions, rather than optimistically claiming success.
- Use OneWay bindings for asynchronously fetched exception counts and vibration
  availability. Refresh contact/pinned event toggles after corresponding options
  arrive from TDLib.

Scope fields/constructor order were verified from the actual local
Telegram.Td.winmd metadata, rather than inferred from a newer API version.

## Privacy

- Preserve rule types not represented by the legacy UI and their positions
  relative to existing exceptions/base rules when saving edited known rules.
- Replace known rules in place; retain unknown objects without recreating them.
  New exceptions are inserted before the base rule; deleted exceptions are omitted.
- Reject saves before rules have loaded instead of sending default rules.
- Display TDLib errors on general privacy pages and the combined phone page.
  The combined page stops before its second save if its first save fails. Its
  two server requests are not atomic; a second-request failure leaves the page
  open for retry and shows the error.

## Validation

`verify-settings-preservation.ps1` runs actual extracted pure methods using
minimal TDLib-shaped stubs on PowerShell 7. Passed: hidden notification fields,
64-bit sound IDs, timed/permanent/expired mute and unmute, elapsed time, snapshot immutability,
unknown privacy rules, rule ordering, new and deleted exceptions.

Build log: `_chat_archives/phase23.12-privacy-notifications-arm32.log`.
Final Debug|ARM compilation and packaging succeeded (exit code 0).
Output: `Amugram/AppPackages/Unigram_26.10.6012.113_Debug_Test/Unigram_26.10.6012.113_arm_Debug.appxbundle`.
Device checks below remain unverified for this phase.

## Device checks

1. Open notifications and wait for exception counts and vibration availability.
   Change preview/alerts separately in private/group/channel scopes and re-open.
2. Configure a custom sound/timed mute using another client, then change only
   preview here. Verify the other parameters remain intact.
3. Save privacy exceptions and re-open the page; check that special rules from
   newer clients persist. Try a save while offline and check that errors appear
   and the page stays open.
4. Test the existing notification reset action only when intentionally resetting
   the account's settings; check that a failed request does not claim success.
