# Venetium discardable cache experiment

Patch: venetium-discardable-cache-32m.patch

- Base source SHA256: 3F504C04E84758C0FF15CCE2893427B0F512452231266DF027FB7CD9DE116EFC
- Patched source SHA256: 0C5997D1A6A829B488B089BD6044D7E2D69EC3187F11BE6A189426178FD2A43B
- Patch SHA256: D00FBB0BCCE611C66810ACFBB210A60DC2CBC920CAAAFD41502D82FCC771B1E2
- Built ARM32 engine SHA256: DFADC51346BB081D79AD5DE3C5AF0168B4F4A1021194AC2999FEBE86241F11AC
- Incremental target: venetium_miniapp_engine in out/w10m-miniapp; compile and link passed.
- Staged runtime: E:/amugram/venetium-runtime-cache32

The limit applies to discardable shared memory, not all process memory. Locked
segments can exceed it. Lowering the limit may cause additional decoding.
Physical RAM at or below 2 GiB selects 32 MiB; other devices retain 64 MiB.
Gamee memory impact and responsiveness require a device A/B comparison.

Apply with git -C Q:/src apply --ignore-space-change <patch-path>.
Check with git -C Q:/src apply --reverse --check --ignore-space-change <patch-path>.