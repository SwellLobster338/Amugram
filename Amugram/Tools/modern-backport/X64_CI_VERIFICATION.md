# x64 CI verification

The clean checkout of `4859d2fb0` passed solution restore, the x64 native producer with provenance, and `Invoke-AmugramCiBuild.ps1 -Architecture x64` in isolation on Windows SDK 10.0.26100.0. The StoreUpload build reported 0 errors and 92 warnings. The artifact verifier passed Store identity and block-map integrity for 26 embedded packages, 741 files and 3110 blocks. The bundle was unsigned for Store-side signing. Nothing was published.

The tested upload was `Amugram_26.12.6229.159_x64_bundle.appxupload` (85,648,236 bytes). Local logs are `E:/amugram/Logs/x64-4859-native.log` and `E:/amugram/Logs/x64-4859-ci.log`.

The diff from `4859d2fb0` to `875e90064` contains no changes to native projects, native libraries, the x64 producer or the provenance script. Native outputs can be reused by content after verifying the same native inputs. The provenance file records the full application revision, so CI rejects the old provenance for a new checkout. Regenerate provenance only after confirming equivalent native source and build inputs. The app package version and managed UI changed and need a new StoreUpload build. Runtime behavior on an x64 device was not verified by this build.

For x64, an operator may explicitly rebind existing native inputs with `Test-NativeInputProvenance.ps1 -Rebind` using the same arguments as verification. This requires a clean checkout, an ancestor revision, changes confined to the managed source directories or designated documentation, and matching hashes and toolchain settings. Any other change requires rebuilding native inputs. Normal CI verification never rebinds automatically. Run `Test-NativeRevisionCompatibilityContract.ps1` to exercise the revision gate in a temporary Git repository.
