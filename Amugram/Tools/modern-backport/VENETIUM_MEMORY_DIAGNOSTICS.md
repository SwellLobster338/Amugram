# Mini App memory diagnostics

The patch adds four read-only samples at 2, 5, 10 and 20 seconds after
the authorized main-frame script context is created. It does not change
the engine's allocation policy or WebGL. Navigation and destruction cancel
pending samples through existing weak pointers.

Apply to an isolated Chromium checkout containing the matching
venetium_w10m overlay. Run from the checkout root:

```powershell
git apply --check --ignore-space-change <path-to-venetium-webapp-memory-diagnostics.patch>
git apply --ignore-space-change <path-to-venetium-webapp-memory-diagnostics.patch>
git diff --check
```

The whitespace option handles the mixed CRLF/LF files in the Windows checkout.
Rebuild the ARM32 Mini App engine and package using the existing release
procedure. Check the engine log for `webapp: memory sample=` and correlate
timestamps with the shell's AppMemoryUsage/limit measurements. Values are
bytes. V8 external memory may overlap other categories. Skia resource and
font values are cache usage, not all live decoded images or GPU allocations.
No tile-pool total is available through this patch. Missing samples can
mean the document was destroyed or the process exited before the delay.

For unresolved growth, a Chromium memory-infra capture or separate
instrumentation at the compositor resource pool is needed. Avoid logging
URLs, page text or script contents. The patch has been checked for
applicability only. Compilation and device behavior remain unverified.

The shell's OnEngineDiagnostic whitelist must explicitly accept the fixed
`webapp: memory sample=` prefix and numeric fields. The delayed tasks run on
the frame's renderer sequence and enter its isolate with v8::Isolate::Scope
before querying heap statistics.

The .185/.186 runtime was compiled and checked on Lumia. Both pages hit the app quota. The V8 and Skia cache samples did not explain the growth. VirtualQuery totals describe committed virtual regions, not the app quota.

The .187 runtime adds venetium-discardable-cache-32m.patch, applied after the memory diagnostics patch. It limits reusable decoded image cache to 32 MiB on devices with at most 2 GiB physical RAM. Stage: E:/amugram/venetium-runtime-cache32 and its adjacent SHA256 manifest. The build passed; both pages still reached the quota guard on Lumia. Earlier critical pressure was sent, but did not make the pages load.
