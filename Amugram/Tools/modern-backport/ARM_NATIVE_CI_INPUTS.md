# ARM native CI inputs

Use a clean checkout and a matching ARM UWP WebRTC build. The WebRTC source
must be a clean Git checkout containing out/msvc/uwp/Release/arm/obj/webrtc.lib.
The output directory must not already exist. Supply the same MSBuild and SDK
version to the producer and CI consumer.

    pwsh -File Build-ArmNativeCiInputs.ps1 -MSBuildPath <MSBuild.exe> -WindowsSdkVersion 10.0.26100.0 -WebRtcSource <webrtc/src> -OutputDirectory <new-directory>

The producer builds the native projects, copies the required outputs and
creates native-inputs-ARM.json and native-provenance-ARM.json. The latter
records source revisions, tool identity and hashes. Supply the output directory
to Invoke-AmugramCiBuild.ps1 as NativeInputRoot. This attestation does not
independently prove binary derivation. A clean checkout and pinned toolchain
are required for reproduction. Existing RLottie and libtgvoip binaries are
copied from the checkout; their source build provenance requires separate
verification.
