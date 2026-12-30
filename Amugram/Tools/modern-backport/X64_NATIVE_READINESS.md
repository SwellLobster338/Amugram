# x64 native readiness

Release|x64 builds of Amugram.Native (including libwebp) and Amugram.Native.Media (including Opus dependencies) completed with exit 0. Both DLLs and the supplied RLottie and libtgvoip DLLs have PE machine 0x8664. Build-X64NativeCore.ps1 repeats the incremental core builds and checks the DLLs.

## Isolated WebRTC build

Build-IsolatedWebRtcX64.ps1 creates a new overlay, copies the build configuration, and junctions the remaining source directories. It changes SDK pins and the three VPX wrapper guards only in the overlay. It requires an existing source tree with the three UNIGRAM_ARM32_AUDIO_ONLY_LIBVPX_STUB guards, a complete SDK, Visual Studio, GN, Ninja and Python. The overlay must be new and outside the source tree.

    pwsh -File Tools/modern-backport/Build-IsolatedWebRtcX64.ps1 -SourceRoot <webrtc/src> -OverlayRoot <new-directory> -VisualStudioRoot <VS-root> -NinjaPath <ninja.exe> -PythonDirectory <directory-containing-python3.exe> -SdkVersion 10.0.26100.0 -Jobs 4

On this host GN generation and Ninja completed with exit 0 using SDK 26100 in E:/amugram/staging/webrtc-x64-sdk26100-v2. The resulting out/msvc/uwp/Release/x64/obj/webrtc.lib contains 1805 COFF members of machine 0x8664, SHA256 6284DCFBFBBB99A3D64955B9D3B925EEE83C8275A655B083E4F00DEB56F2FE0F. The shared ARM source and outputs were preserved.

This is an audio-first build. VPX interface, VP8 and VP9 wrapper sources are excluded when rtc_build_libvpx=false. libaom and dav1d are disabled. The existing ARM build uses equivalent VPX guards. Video calling is unverified and full VP8/VP9 support is unavailable in this configuration.

## Remaining Calls blocker

Build-X64NativeCiInputs.ps1 can accept -WindowsSdkVersion 10.0.26100.0 and -UseLegacyCppWinRTCompatibility. It directs Calls C++/WinRT generated files into the x64 output tree. The optional compatibility target forward-declares wait_for for the old C++/WinRT projection, matching the ARM source workaround.

Calls failed after the SDK override and wait_for workaround. Its desktop source branch requires missing include paths for libavutil/timestamp.h and rnnoise.h, and UwpScreenCapturer.cpp reports winrt::guid/IID conversion errors and a 19-argument ConvertToI420 call against a 14-argument libyuv declaration. The ARM configuration excludes this desktop source. Calls linkage, full x64 packaging and device behavior remain unverified. Resolve the desktop dependency/API mismatch or establish a separately validated audio-only x64 Calls configuration before using these inputs for a package.