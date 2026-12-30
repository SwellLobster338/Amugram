# x64 TDLib inputs

The producer builds TDLib 1.8.67, OpenSSL 1.1.1l and zlib 1.2.11 from pinned sources. Use PowerShell 7.2 or newer, Visual Studio 2022 with C++/CX and UWP tools, Windows SDK 10.0.18362.0, CMake 3.31, Perl and JOM. The source archives must match the SHA-512 values in the producer. The TD checkout must contain the pinned commit. The producer uses a fresh working directory and never changes the source checkout.

```powershell
./Build-X64TdInputs.ps1 -TdSource $tdCheckout `
  -OpenSslArchive $opensslTar -ZlibArchive $zlibTar `
  -CMakePath $cmake -VisualStudioRoot $vs `
  -MsvcStoreLibDirectory "$vs/VC/Tools/MSVC/$toolset/lib/x64/store" `
  -PerlPath $perl -JomPath $jom -WorkDirectory $newWorkDir `
  -OutputDirectory $newOutputDir -Jobs 4
./Test-X64TdInputs.ps1 -InputDirectory $newOutputDir
```

The overlay qualifies a generated C++/CX type that otherwise collides with a property name. It also uses pinned MIME tables and explicitly links WindowsApp. The CMake projects use Windows Store MSBuild globals because CMake's legacy Store registry check can fail on relocated Visual Studio installations. The Store runtime library directory is required to select the AppContainer CRT. Inspecting the resulting PE headers verifies x64 and AppContainer flags. The output manifest records source and overlay revisions and file hashes.

Pass the output directory to `Build-X64NativeCiInputs.ps1 -TdInputDirectory`. CI consumes the resulting pinned native input directory. Build from the same clean application revision used by CI. The generated DLLs require the Microsoft VCLibs UWP framework.
