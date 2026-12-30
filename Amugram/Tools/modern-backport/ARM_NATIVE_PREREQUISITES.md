
# ARM native prerequisites

Run Initialize-ArmLegacyInputs.ps1 with -InputRoot pointing to an approved
directory containing Libraries/rlottie/ARM and Libraries/libtgvoip/ARM.
The seven required files are pinned by SHA256 in ArmLegacyInputs.json.
The script verifies all inputs before copying and refuses to replace
different files. No credentials or binaries are downloaded.

These legacy binaries currently have no verified source build recipe in
this repository. Their hashes establish identity only. Obtain a licensed,
approved copy before building. Do not treat this step as a source build.

Build the matching ARM UWP WebRTC archive separately. Pass its source
directory to Build-ArmNativeCiInputs.ps1 using -WebRtcSource. The archive
must exist at out/msvc/uwp/Release/arm/obj/webrtc.lib. The earlier isolated
validation used local snapshot 538788153827ae59b596070197aca6652317c2a5
and an existing archive. Its source-to-binary derivation remains unverified.
The snapshot is local and is not guaranteed available from upstream.

Use Windows SDK 10.0.18362.0 for the validated ARM pipeline. Invoke-AmugramCiBuild
restores NuGet packages before building. Newtonsoft.Json was updated to 13.0.3
after the earlier restore reported NU1903 for 12.0.3.
