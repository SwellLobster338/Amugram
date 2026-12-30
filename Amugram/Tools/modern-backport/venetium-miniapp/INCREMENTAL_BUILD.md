# Incremental Venetium builds on Windows

Run Build-VenetiumIncremental.ps1 to launch Ninja with PYTHONUTF8=1 in its process environment. The previous environment value is restored after the command. The default is 12 jobs. Use -Jobs to change it and -DryRun for Ninja's read-only explanation.

The inspector protocol generator resolves its script path through realpath. When Q: is a SUBST drive under a non-ASCII Windows user directory, it can emit physical C: paths into dependency files. With the default Windows Python encoding, these files can be CP1251 while Ninja expects UTF-8. Ninja then repeatedly reports missing dependencies. UTF-8 mode makes the generator write valid UTF-8 dependency files without altering Chromium sources or the GN graph.

After switching to this launcher, existing invalid dependency files may cause one rebuild. Run -DryRun again after a successful build to check that the repeated inspector dependency actions are gone. Other genuinely dirty targets may still need rebuilding. Do not delete the build directory or .ninja_deps to address this encoding issue.
## Native scrollbar theme

The overlay pins the Chromium 150.0.7871.222 Aura scrollbar source and checks its upstream SHA256 before replacement. It supplies Amugram colors only for default native scrollbars, preserving explicit page colors and forced-color mode. The engine is rebuilt with Build-VenetiumIncremental.ps1 and staged using Stage-MiniAppEngineRuntime.ps1. Run Test-ScrollbarTheme.ps1 to verify the overlay hash and guards, then verify the staged runtime hashes using Test-MiniAppRuntimeStage.ps1.

The tested ARM32 stage is E:/amugram/staging/venetium-runtime-scrollbar-144 with its adjacent .sha256.json manifest. Engine DLL SHA256 is 7266E3BED0E03F7343005E9E4E9CEF2ADFEA9C6FCCE368060F60EC197977D05F. Native compilation passed. Device visual verification remains pending.


## Compact ARM32 compiler profile

Run the following command once after configuring the isolated ARM32 graph and
before Build-VenetiumIncremental.ps1. The source config must match the pinned
Chromium revision. The script checks the graph settings and rejects conflicting
local edits. It can be run again without changing an already patched config.

```powershell
& Q:/tools/python312/python.exe -B ./enable_arm_size.py
```

This enables amugram_arm_size in out/w10m-miniapp/args.gn. Only the default
Windows ARM Clang release toolchain gets -Oz for optimize and optimize_max.
Explicit optimize_speed targets retain the final -O3 override. The host,
debug builds and other output trees retain their previous defaults.
Remove the amugram_arm_size line in args.gn to revert to upstream codegen.
Changing this option recompiles affected ARM objects. Preserve .ninja_deps,
the staged .220 reference, and the snapshot matching each new engine.
Repeat the loader layout step below after linking.

## ARM32 loader memory (.220)

After the incremental engine build, use a fresh output directory for each relink.
Keep the Ninja output intact. Run from this directory in PowerShell.

```powershell
$work = 'E:/amugram/Logs/miniapp-layout-NEW'
& Q:/tools/python312/python.exe -B ./optimize_arm_layout.py $work
if ($LASTEXITCODE) { throw 'Relink failed' }
& ./Stage-MiniAppEngineRuntime.ps1 -BuildDirectory "$work/compact" -OutputDirectory 'E:/amugram/venetium-runtime-NEW'
```

Pass that staged directory as -VenetiumRuntimeDir to the application build.
The two links use the same objects. The second groups functions by ARM relocation
coverage in 8 MiB bands. Compare imports, exports and real phone usage around
LoadPackagedLibrary. Relocation coverage alone does not measure peak app memory.
