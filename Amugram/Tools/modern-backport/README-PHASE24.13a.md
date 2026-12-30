# Phase24.13a — Amugram branding

Renames visible application/package/tile/protocol names to Amugram and updates
the drawer Channel destination to https://t.me/amugram_mobile. Local app name is
kept independent of Telegram language packs. Login logos, fallback window/contact
labels, version notice and assembly product/title use the new brand.

All 55 scale/target-size logo resources use the supplied transparent artwork.
Tile and splash dimensions match the original resources. The lock-screen badge
uses a white alpha silhouette, as required for badge rendering. Largest PNGs are
optimized to comply with the UWP 200 KiB logo limit; the largest square uses an
indexed palette. The original image is stored in ../branding/Amugram-source.png.
Pre-branding logos are backed up in _chat_archives/phase24.13-original-logos.zip.

UpdateManifest.ps1 also writes the new display name; otherwise pre-build restored
the old name. Internal package identities, publisher and phone product ID remain
unchanged so this installs over .190 or the working .187 without creating a second app.
Technical namespaces/executable names and existing storage paths remain stable.

Native libraries, calls/WebRTC/H264 and proxy routes are unchanged from .190.
The user confirmed .187 connects on the phone; rebranding does not change its
network code. No new Premium or paid requests are introduced.

Validation: ARM32 build, bundle signature, package blockmap hashes, logo dimensions
and package/phone identities against .190. Native DLL hashes must all match .190.
Device checklist: install over .190; confirm Amugram in app list and Start tile,
account retained, startup/login logo, Channel opens @amugram_mobile, and chosen
proxy reconnects. Existing pinned tiles may need unpinning/re-pinning to refresh
Windows' cached artwork.
