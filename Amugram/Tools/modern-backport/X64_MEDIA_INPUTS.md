# x64 media inputs

The x64 Calls link was verified with WebRTC VP8/VP9, FFmpeg 4.1 and Chromium zlib. This does not verify a desktop app package or live calls.

Use the isolated WebRTC overlay produced by `Build-IsolatedWebRtcX64.ps1`. Run `Build-X64WebRtcVpx.ps1` against that overlay with the Ninja executable, Python executable and Visual Studio root. The script creates a new `x64-vpx` output and adjusts only generated Ninja files for the UWP libvpx configuration and the Calls coroutine ABI.

Use FFmpeg tag `n4.1`, commit `10506de9ad1fb050737ef79cf4853742b793c37d`. Chromium zlib comes from the matching WebRTC source under `third_party/zlib`. Run `Build-X64MediaInputs.ps1` with those source directories, a new output directory, Visual Studio root, Git Bash executable and GNU Make directory. Git Bash must provide the standard Unix tools. The verified environment used GNU Make 4.4.1 and Visual Studio 2022 MSVC 14.44. The FFmpeg configuration enables the demuxers and decoders used by group streaming. It disables network protocols and programs.

The successful Calls build used SDK 10.0.26100.0, the x64-vpx WebRTC archive, the six generated media libraries and the x64 C++/WinRT compatibility targets. Link evidence is in `E:/amugram/Logs/x64-calls-final.log`. The corresponding WebRTC and FFmpeg logs are `x64-webrtc-vpx-await.log` and `ffmpeg-x64-build.log`. Runtime group streaming and camera behavior remain unverified.

Pass the WebRTC output directory and media directory to `Build-X64NativeCiInputs.ps1` using `-WebRtcOutputDirectory` and `-MediaDirectory`. The producer passes `AmugramX64MediaLibDir` to MSBuild, copies the six archives and their manifest into the native input bundle, and pins the manifest hash. CI validates every archive before building and passes the bundled directory through the same property. The media directory must remain available until the native build finishes. Run `Test-X64MediaCiContract.ps1 -MediaDirectory <directory>` to check the contract and actual archives.

## WebRTC provenance

Prepare a new checkout with `Prepare-X64WebRtcSource.ps1`. It checks out upstream revision `801b01361857fd9afd40f0efd29034b0e48001c7` and applies `webrtc-x64-source.patch`. Synchronize the dependencies pinned by WebRTC's DEPS before building. Use this patched checkout as `-WebRtcSource` and the isolated output of `Build-IsolatedWebRtcX64.ps1` as `-WebRtcOverlay`. The VPX output must be the overlay's `out/msvc/uwp/Release/x64-vpx` directory.

`Test-X64WebRtcSource.ps1` checks the exact tracked patch, overlay links, copied build files and deterministic SDK and video coding changes. Native provenance binds the recipe fingerprint, GN arguments and archive hash. The same source, overlay and output arguments are required for x64 CI verification. The Amugram repository must have clean tracked sources when creating or verifying provenance. Dependency synchronization and the actual build remain necessary to reproduce the archive.
