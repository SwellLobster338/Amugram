"""Relink the existing Venetium ARM32 target, grouping code by loader writes.

Run after Build-VenetiumIncremental.ps1. No input object or Ninja file is
modified. Output is a new directory suitable for Stage-MiniAppEngineRuntime.
The reported page coverage is a proxy. Measure AppMemoryUsage on a phone.
"""
import argparse
from bisect import bisect_left
import json
from pathlib import Path
import shutil
import struct
import subprocess


def inspect_pe(path):
    data = path.read_bytes()

    def u32(offset):
        return struct.unpack_from("<I", data, offset)[0]

    pe = u32(60)
    if data[pe:pe+6] != b"PE\0\0\xc4\x01" or data[pe+24:pe+26] != b"\x0b\x01":
        raise ValueError("Expected ARMNT PE32")
    opt = pe + 24
    count = struct.unpack_from("<H", data, pe+6)[0]
    table = opt + struct.unpack_from("<H", data, pe+20)[0]
    sections = [struct.unpack_from("<8sIIII", data, table + i*40) for i in range(count)]
    name, text_size, text_start, _, _ = sections[0]
    if name.rstrip(b"\0") != b".text":
        raise ValueError("Expected .text as section 1")
    flags = struct.unpack_from("<H", data, opt+70)[0]
    if flags & 0x140 != 0x140:
        raise ValueError("Expected ASLR and NX")
    rva, size = struct.unpack_from("<II", data, opt+96+5*8)
    pos = next(raw+rva-start for _, _, start, length, raw in sections
               if start <= rva and rva+size <= start+length)
    end = pos+size
    pages, offsets = set(), []
    while pos < end:
        page, length = struct.unpack_from("<II", data, pos)
        if length < 8 or length % 2 or pos+length > end or page % 4096:
            raise ValueError("Invalid relocation block")
        for (entry,) in struct.iter_unpack("<H", data[pos+8:pos+length]):
            if entry >> 12:
                pages.add(page)
                addr = page + (entry & 4095)
                if text_start <= addr < text_start + text_size:
                    offsets.append(addr)
        pos += length
    if not offsets:
        raise ValueError("Missing .text relocations")
    return len(pages)*4096, sorted(offsets), text_start, text_size, flags


def write_order(link_map, output, info):
    _, offsets, start, size, _ = info
    symbols = {}
    with link_map.open("rb") as stream:
        for line in stream:
            if not line.startswith(b" 0001:") or line[14:21] != b"       ":
                continue
            name = line[21:].split(None, 1)[0]
            if name.startswith((b"$", b";")):
                continue
            addr = start + int(line[6:14], 16)
            if start <= addr < start + size:
                symbols.setdefault(addr, []).append(name)
    if not symbols:
        raise ValueError("No matching COFF symbols in map")
    bounds = sorted(symbols) + [start + size]
    # Keep nearby functions within each 8 MiB band to limit ARM branch thunks.
    # Preserve aliases from identical code folding and stable address order.
    order = []
    for addr, stop in zip(bounds, bounds[1:]):
        dirty = bisect_left(offsets, addr) != bisect_left(offsets, stop)
        order.append((addr // (8*1024*1024), dirty, addr))
    with output.open("wb") as stream:
        for _, _, addr in sorted(order):
            for name in symbols[addr]:
                stream.write(name + b"\n")


def relink(build, ninja, dest, order=None):
    rows = json.loads(subprocess.check_output(
        [str(ninja), "-t", "compdb", "-x", "solink"], cwd=build))
    row, = [r for r in rows if Path(r["output"]).name == "venetium_engine.dll"]
    # This pinned GN toolchain quotes the entire expanded response file.
    # Fail on a different link rule rather than writing into the live output.
    command = row["command"]
    head, tail = command.split('"d3d11.lib ', 1)
    linker, args = head.split(" ", 1)
    if (Path(linker).name != "lld-link.exe" or not tail.endswith('"')
            or head.count("./venetium_engine.dll") != 3):
        raise ValueError("Unexpected Ninja solink rule")
    for option in ('/OUT:./venetium_engine.dll"', '/IMPLIB:./venetium_engine.dll.lib"',
                   '/PDB:./venetium_engine.dll.pdb"'):
        if option not in args:
            raise ValueError("Missing link option " + option)
    dest.mkdir()
    args = args.replace("./venetium_engine.dll", dest.as_posix()+"/venetium_engine.dll")
    args += 'd3d11.lib ' + tail[:-1] + ' /demangle:no /threads:5'
    args += ' "/map:' + (dest/"layout.txt").as_posix() + '"'
    if order:
        args += ' "/order:@' + order.as_posix() + '" /ignore:4037'
    rsp = dest / "link.rsp"
    rsp.write_text(args, encoding="utf-8")
    subprocess.run([str((build/linker).resolve()), "@"+str(rsp)], cwd=build, check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path, help="New directory for maps and both images")
    parser.add_argument("--build", type=Path, default=Path("Q:/src/out/w10m-miniapp"))
    parser.add_argument("--ninja", type=Path, default=Path("Q:/tools/ninja/ninja.exe"))
    options = parser.parse_args()
    build, work = options.build.resolve(), options.work.resolve()
    work.mkdir(parents=True)
    baseline, compact = work/"names", work/"compact"
    relink(build, options.ninja, baseline)
    original = inspect_pe(baseline/"venetium_engine.dll")
    write_order(baseline/"layout.txt", work/"compact.txt", original)
    relink(build, options.ninja, compact, work/"compact.txt")
    packed = inspect_pe(compact/"venetium_engine.dll")
    if original[-1] != packed[-1] or packed[0] >= original[0]:
        raise ValueError("Image flags changed or relocation coverage did not improve")
    for name in ("venetium_engine.pak", "icudtl.dat", "snapshot_blob.bin", "libEGL.dll", "libGLESv2.dll"):
        shutil.copyfile(build/name, compact/name)
    print(f"Relocation pages in bytes: {original[0]} -> {packed[0]}. Runtime: {compact}")


if __name__ == "__main__":
    main()
