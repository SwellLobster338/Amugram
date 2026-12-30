# Mini App memory attribution on Lumia

Use this only with an opt-in local diagnostics build. It does not require a
Chromium rebuild. Do not use the diagnostics build as a Store package. Native
instrumentation adds work during collection, so compare only captures made with
the same build and sampling procedure.

## Capture procedure

1. Install the local diagnostics package and start Amugram. Keep the same chat
   open throughout the capture.
2. Leave the app idle for 30 seconds. Save a Windows Device Portal Processes
   sample and copy `MiniAppMemory.txt` from the package's LocalState directory.
3. Open Gamee and wait for its board to finish loading. Do not start a game or
   interact with account features. After 30 seconds, save another WDP sample
   and copy the native log.
4. Close Gamee. Keep the app in the same chat and do not navigate elsewhere.
   The native trace records post-close snapshots at 1, 5, and 15 seconds. Save
   WDP samples at those same elapsed times if the portal allows it, then copy
   the log again.
5. Run the analyzer on each copied native log:

   ```powershell
   .\Analyze-MiniAppMemory.ps1 .\MiniAppMemory.txt -Tail 100
   ```

## Reading the result

- Compare `app_commit private` and `system_memory physical_available` across
  baseline, loaded, and post-close phases. WDP Commit Size and Working Set are
  useful corroborating process-level observations.
- Compare `post_close_memory` fields at 1, 5, and 15 seconds with
  `process_regions` and `allocation_types`. These describe process address
  space categories. Private, mapped, and image regions do not identify their
  owner.
- Read `engine_v8_memory`, `allocator_memory`, and other allocator records as
  separate observations. Their values can overlap with one another and with
  process totals. They are not additive attribution buckets.
- A persistent process commit with low V8/allocator counters narrows the
  search to allocations outside those reported counters. It does not prove a
  particular component owns the remainder.
- If process commit falls while physical availability remains low, other
  processes or system resources may contribute. A single device snapshot
  cannot assign global memory to Amugram.

The historical logs under `E:/amugram/Logs`, including `363-MiniAppMemory.txt`,
are useful for validating the analyzer format only. They are from older builds
and should not be treated as evidence about the current package.
