# Local JIT probe

The default Venetium host remains jitless. This mode is for a local ARM
comparison only. It adds the foundation `codeGeneration` capability to the
temporary legacy manifest and sets `params.jit = true` in the temporary
MiniHost source while building. Both files are backed up and restored by the
build wrapper. The normal Store and jitless builds do not enable this mode.

Use PowerShell 7 with the existing ARM runtime directory.

```powershell
& .\Build-AmugramArmRelease.ps1 -LocalLegacyIdentity -LocalJitProbe -VenetiumRuntimeDir '<absolute runtime directory>'
```

The wrapper requires the legacy signing key and rejects StoreUpload and
CompileOnly. It writes a recovery backup before changing sources. If interrupted,
use the backup directory printed by the wrapper with
`-RestoreBackup '<backup directory>'`. The recovery logic rejects unexpected
source edits. Do not run another build or edit the temporarily changed files
while the wrapper is active.

Verify the signed package identity and version with the existing Lumia deploy
preflight. Update only a matching installed package and retain LocalState.
Prepare a higher-version jitless rollback package before device testing.
A capability declaration alone does not establish that the phone grants
executable memory. JIT can fail at startup, increase resource consumption and
expand the attack surface. No device unlock or security setting changes are
performed by this mode. Compare a local Wasm self-test, Gamee rendering, memory,
CPU and crash logs. Keep the default jitless package if the probe fails.

The source contract test is `Test-LocalJitProbeContract.ps1`. It exercises
in-memory transforms and temporary manifest recovery without building or
changing the live manifest.
