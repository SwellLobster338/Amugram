# Venetium allocator snapshot

Patch: venetium-allocator-snapshot.patch
Patch SHA256: C036893A52C853EDB7B3EDD77DB512F402E3BE50553408DD21EF7F0730A68BEF
Patched source SHA256: 4F7115E69C695B375E9F54F3C1B09AF27774CF8434DACD87DAA9AEF29BE48A44
ARM32 engine SHA256: 1842B83CB726F876825F82505F1350A1B43B2BBBFFEE7346216466E3E179A6B5
Stage: E:/amugram/venetium-runtime-allocator

Incremental compile/link passed. The generated build flags enable
USE_PARTITION_ALLOC_AS_MALLOC. Two background tasks per authorized document
sample the malloc PartitionAlloc and original allocator, using light DumpStats.
A process-wide atomic flag prevents concurrent snapshots. Callbacks collect
numeric totals only and logging occurs after DumpStats returns.

Log: webapp: memory allocator_sample=N pa_resident=B pa_committed=B pa_active=B

Values are bytes and are not additive. Resident is allocator provisioned memory,
not OS working set. These measurements exclude independent partitions, V8,
system heap, graphics and mapped resources. Compare with process_regions and
V8 samples at matching times. More growth in active indicates live allocations;
resident/committed growth without active growth suggests allocator overhead
or fragmentation. Device behavior has not been verified.