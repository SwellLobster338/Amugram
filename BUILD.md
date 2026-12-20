# Build workflow

## Prerequisites

- Visual Studio with the Universal Windows Platform workload and C++/CX ARM32 components.
- Windows SDK support for the Windows 10 Mobile 15063 target; keep the project at C# 7.3.
- A local `Constants.Secret.cs`, created from `Amugram/Amugram/Constants.Secret.cs.example`, with the Telegram API credentials for your own application. This file is intentionally ignored by Git.
- Optional Foursquare client credentials belong in that same local file only when you enable the `USE_FOURSQUARE` build symbol. No shared service credentials are included in source.
- The included upstream source snapshot has its own blank `Unigram/Unigram/Constants.Secret.cs.example`; its Foursquare integration also reads only local configuration.
- ARM native outputs for TDLib, calls/WebRTC, media, and the pinned FFmpeg runtime. Generated `.dll`, `.lib`, `.winmd`, and package files are not tracked; build the corresponding native projects or provide matching, legally distributable artifacts before packaging the app.

## Batch builds

Group related changes into a reviewable package before building. A package can
cover several small features, a set of related fixes, connected screens, or one
larger module. Size it according to dependencies, risk, and build time. Do not
run a full build after every small edit or visual adjustment.

For Lumia validation, build and package ARM32. Reuse unchanged dependencies and
native binaries; do not rebuild native projects unless their source, inputs, or
build settings changed. Prefer incremental project builds and the existing
package/install tooling. Avoid `Clean`/`Rebuild`, repeated restores, and extra
architectures unless there is a specific reason such as dependency/toolchain
changes or release reproducibility.

## Before and after a build

Before compiling, review the whole batch for API availability on Windows 10
Mobile 15063, XAML/resource consistency, and interactions between changed
components. Resolve static or markup errors first where possible. Then do one
shared ARM32 build and package, fix compile/package failures as a group, and
record the package version and reused native/dependency artifacts. Do not use
stale outputs when an input that affects them has changed.

After packaging, verify the package signature and install the exact package
that was built. See [TESTING.md](TESTING.md) for device validation and reporting.

## Exceptional builds

An extra build is appropriate when isolating a critical crash, checking a risky
prototype before scaling it up, or after changes to Telegram protocol code,
TDLib/native binaries, database format, authorization, manifest, build
configuration, or another compatibility-critical boundary. Keep this exception
specific; it is not a reason to build after routine edits.
