# WNS readiness

## Source review

- `NotificationsService.RegisterAsync` requests the application channel, attaches foreground delivery, and registers the Windows token with TDLib using `RegisterDevice`. It stores the returned receiver ID and channel per session. Other accounts in the same DC environment are passed as other user IDs.
- `Toast.RegisterBackgroundTasksCore` requests background access and registers an in-process `PushNotificationTrigger`. `App.OnBackgroundActivated` routes raw payloads through `GetPushReceiverId` to the corresponding TDLib session and waits for notification work within a bounded budget.
- Runtime registration uses an in-process trigger. The obsolete out-of-process manifest entry point was removed because it has no corresponding runtime class. The package check verifies the network capability and TDLib runtime. The source check verifies the in-process registration and raw routing. Verify registration and delivery on the phone separately. No server secret belongs in the client or public source.
- Foreground raw delivery is handled separately and filters receiver IDs. A successful channel request or TDLib registration alone does not establish end-to-end notification delivery.

## External prerequisites and verification

1. Associate the package identity with the Store product whose WNS credentials are used by the sender. Verify the installed package identity and signing separately from Store publication.
2. Verify background access and notification settings on the device. Check registration logs for channel acquisition and TDLib receiver registration without sharing channel URIs or secrets.
3. Use a legitimate Telegram message to verify foreground and suspended delivery, tap activation, and account routing. WNS raw delivery is best effort. A third party cannot send Telegram pushes merely by possessing WNS credentials; the sender must have the channel and the correctly encrypted TDLib payload.
4. Verify after restart and package update. Check background activation and processing logs. A local toast only verifies local display. Avoid logging payloads or posting credentials.

Microsoft references

- https://learn.microsoft.com/en-us/windows/uwp/controls-and-patterns/tiles-and-notifications-raw-notification-overview
- https://learn.microsoft.com/en-us/windows/uwp/launch-resume/create-and-register-an-inproc-background-task
- https://learn.microsoft.com/en-us/windows/uwp/launch-resume/declare-background-tasks-in-the-application-manifest
- https://learn.microsoft.com/en-us/windows/uwp/design/shell/tiles-and-notifications/windows-push-notification-services--wns--overview

## Current identity and credential status — 23 December 2026

- The screenshot confirms one masked WNS client secret in the Azure app registration; the earlier setup record says the replacement secret was saved in Telegram at `my.telegram.org`. Secret value must remain outside source and logs. A masked value does not prove that the correct sender is using it.
- Source package identity now matches Partner Center: PFN `SwellLobster338.Amugram_j88w4c9sded1j`. The installed ARM32 `.71` package remains `SwellLobster338.Amugram_26.12.6229.71_arm__5y8gw2zkhyjkg` under its old PFN. The new Store-identity package has not yet been built or tested; preserve the existing app and data.
- TDLib receiver registration and background/foreground code paths have passed their respective checks, but no incoming WNS push has been observed. Next: verify the exact Store product identity against the packaged manifest and signing, then test natural delivery after a valid Store-identity package is installed. Do not change the installed package identity until update/data continuity implications are understood.
- Public Store release is separate from WNS registration. The app currently appears as a Partner Center draft; do not submit/publish without the required explicit approval.

## Device verification .6229.115

The Lumia runs the local legacy identity `SwellLobster338.Amugram_5y8gw2zkhyjkg`. The Store identity is `SwellLobster338.Amugram_j88w4c9sded1j`. These identities have different package SIDs. A channel from the legacy package cannot establish delivery using the Store package's WNS credentials.

The .115 trace records a channel handler attached and an unchanged registration. No foreground or background push was observed. Local notification display and WNS delivery remain separate checks. Test Store-identity delivery with the matching package and credentials while preserving the existing app's LocalState. Do not publish the Store draft as part of this test.

Microsoft identity reference https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details
WNS authentication reference https://learn.microsoft.com/en-us/windows/apps/develop/notifications/push-notifications/wns-overview