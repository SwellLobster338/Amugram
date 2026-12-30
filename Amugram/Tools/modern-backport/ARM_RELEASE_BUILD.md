# ARM Release build

Run the wrapper from PowerShell 7.2 or newer. It builds the managed application and reuses the existing ARM native outputs, including Calls. It does not rebuild TDLib or WebRTC.

```powershell
& .\Amugram\Tools\modern-backport\Build-AmugramArmRelease.ps1 -PrepareOnly
& .\Amugram\Tools\modern-backport\Build-AmugramArmRelease.ps1 -LogPath 'E:\amugram\Logs\build-arm-release.log'
```

The wrapper requires the configured Visual Studio MSBuild, native ARM outputs, signing certificate and the checked-in native reference targets. AutoVersion sets the package version during the build. The wrapper removes stale generated StickerSetPopup XAML outputs to force regeneration.

The installed TDLib SDK exposes an older API than the migration sources. During compilation the wrapper adapts the current eight C# files using `AmugramTdlibCompatibility.ps1`. The forum, gift, story and quote calls use the older constructor signatures. The expandable quote and community loading sections use the pinned revision because their newer APIs are unavailable. Other working changes, including Story export and minithumbnail lifetime changes, remain in the build. The adapter stops if an expected source pattern changes. Runtime behavior of the two sections using the pinned revision still needs the newer SDK to verify.

The wrapper saves original bytes and SHA-256 hashes in a backup directory before substitution. It checks hashes before writing and restores files after the build, including on failure. If a file changes during the build, restoration preserves that change and retains the backup. Avoid editing these eight files while the build runs. A terminated process can leave temporary inputs in place. Recover using the backup path printed by the wrapper.

```powershell
& .\Amugram\Tools\modern-backport\Build-AmugramArmRelease.ps1 -RestoreBackup 'C:\path\to\backup'
```

Recovery checks the backup and current source hashes before writing. If a file contains other edits, the wrapper stops for manual reconciliation. Successful restoration after a normal build removes the backup. Verify package signature, block map and native payload hashes before installing an update in place. Check startup trace and the changed screen on the device.
