# Phase24.14 — Amugram source migration

The solution is now located in C:\Projects\UnigramMobile\Amugram.
Open AmugramMobile.sln; the managed application is Amugram/Amugram.csproj.
The managed namespace, assembly, XAML types, project references and build/test scripts use Amugram.

Package identity, phone product ID and signing certificate remain unchanged for in-place updates.
Native WinRT namespaces (Unigram.Native and Unigram.Native.Media) and binary names remain unchanged to preserve the existing ARM32 ABI. Original attribution, vendored code and release archives retain historical names.

Build Debug / ARM with BuildProjectReferences=false to reuse native libraries.
The verified build uses BaseIntermediateOutputPath=objAmugram/ and OutputPath=bin/ARM/DebugAmugram/ after Restore.

Backup before source migration: _chat_archives/phase24.14-source-before.zip.
Previous ready-to-install package: Amugram_26.10.6012.191_ARM_test.zip.

Device checklist (no Premium or purchases required):
1. Install the new bundle over the existing app; check that your account and settings remain.
2. Check Amugram name/icon on the app list, tile, login page and dialogs.
3. Open Channel and confirm amugram_mobile.
4. Open chats/profiles, view stories and switch proxy routes; TG WS Proxy must run only when selected.
5. Check QR contrast on light/dark themes using an unused test login slot.
6. Check voice, group and video calls, including outgoing camera on Lumia 640.
7. Confirm both sides hear audio; no gift purchases are needed.

Remaining limitations: application identity and native ABI retain historical names; upstream clients and archived release notes are not rewritten. No new feature parity is claimed by this rename.

Publisher display name: SwellLobster338. The signing publisher remains CN=SwellLobster338 and the installed application identity is unchanged.
