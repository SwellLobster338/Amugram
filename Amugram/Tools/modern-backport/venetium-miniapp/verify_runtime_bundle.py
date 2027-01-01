"""Verify the ARM application payload of an AppX bundle against a stage manifest."""
import argparse
import hashlib
import io
import json
from pathlib import Path
import re
import struct
import sys
import xml.etree.ElementTree as ET
import zipfile

ASSETS = ("venetium_engine.dll", "venetium_engine.pak", "icudtl.dat",
          "snapshot_blob.bin", "libEGL.dll", "libGLESv2.dll")


def check_release_engine(data):
    # Check the shipped PE, including wide strings, rather than relying on
    # the host never passing a switch that remains enabled in the engine.
    for marker in ("vw-diagnostics", "diagnostics: on (--vw-diagnostics)"):
        if any(marker.encode(encoding) in data for encoding in ("ascii", "utf-16le", "utf-16be")):
            raise ValueError(f"Release engine contains diagnostic switch: {marker}")


def check_release_host_logging(data, name):
    # These filenames belong exclusively to diagnostic writers in the host.
    for marker in ("MiniAppAppLifecycle.txt", "MiniAppBridgeTrace.txt", "tgcalls-managed.log",
                   "MiniAppNativeException.txt", "MiniAppProcessExit.txt", "MiniAppLifecycle.txt",
                   "MiniAppMemory.txt", "MiniAppTrace.txt", "MiniAppPresentation.txt",
                   "MiniAppUnhandled.txt", "MiniAppCycles.txt"):
        if any(marker.encode(encoding) in data for encoding in ("ascii", "utf-16le", "utf-16be")):
            raise ValueError(f"{name} contains diagnostic log filename: {marker}")


def check_release_hosts(app):
    for name in ("Amugram.exe", "Amugram.Venetium.dll"):
        matches = [n for n in app.namelist() if n.replace("\\", "/").rsplit("/", 1)[-1].lower() == name.lower()]
        if len(matches) != 1:
            raise ValueError(f"Expected one release host {name}, found {len(matches)}")
        check_release_host_logging(app.read(matches[0]), name)


def required_exports(native):
    host = (native / "engine" / "EngineHost.cpp").read_text(encoding="utf-8-sig")
    mini = (native / "MiniHost.cpp").read_text(encoding="utf-8-sig")
    fields = re.findall(r"VW_RESOLVE\((\w+)\);", host)
    literals = re.findall(r'"(venetium_w10m_\w+)"', host + "\n" + mini)
    if not fields or not literals:
        raise ValueError("Host export requirements could not be extracted")
    return {"venetium_w10m_" + field for field in fields} | set(literals)


def pe_exports(data):
    def u16(p):
        return struct.unpack_from("<H", data, p)[0]

    def u32(p):
        return struct.unpack_from("<I", data, p)[0]

    if data[:2] != b"MZ":
        raise ValueError("Missing MZ signature")
    pe = u32(0x3c)
    if data[pe:pe + 4] != b"PE\0\0":
        raise ValueError("Missing PE signature")
    machine = u16(pe + 4)
    if machine not in (0x1c0, 0x1c4):
        raise ValueError(f"Expected ARM32 PE, got {machine:#x}")
    sections, optional_size = u16(pe + 6), u16(pe + 20)
    opt = pe + 24
    if u16(opt) != 0x10b or optional_size < 104:
        raise ValueError("Expected PE32 optional header with export directory")
    table = opt + optional_size

    def offset(rva):
        for i in range(sections):
            s = table + 40 * i
            virtual_size, virtual_address, raw_size, raw = struct.unpack_from("<IIII", data, s + 8)
            delta = rva - virtual_address
            if 0 <= delta < max(virtual_size, raw_size) and delta < raw_size:
                pos = raw + delta
                if pos < len(data):
                    return pos
        raise ValueError(f"Unmapped RVA {rva:#x}")

    export_rva = u32(opt + 96)
    if not export_rva:
        return set()
    directory = offset(export_rva)
    count, names_rva = u32(directory + 24), u32(directory + 32)
    if count > len(data) // 4:
        raise ValueError("Invalid export name count")
    names = offset(names_rva) if count else 0
    result = set()
    for i in range(count):
        start = offset(u32(names + 4 * i))
        end = data.find(b"\0", start, min(len(data), start + 4096))
        if end < 0:
            raise ValueError("Unterminated export name")
        result.add(data[start:end].decode("ascii"))
    return result


def check_host_activation(app):
    problems = []
    dll_name = "Amugram.Venetium.dll"
    class_id = "Amugram.Venetium.MiniAppView"
    matches = [n for n in app.namelist() if n.replace("\\", "/").rsplit("/", 1)[-1].lower() == dll_name.lower()]
    if len(matches) != 1:
        problems.append(f"expected one {dll_name}, found {len(matches)}")
        # Diagnose packages produced before the host DLL was renamed.
        old = [n for n in app.namelist() if n.replace("\\", "/").rsplit("/", 1)[-1].lower() == "amugram.native.venetium.dll"]
        if len(old) == 1 and "DllGetActivationFactory" not in pe_exports(app.read(old[0])):
            problems.append("Amugram.Native.Venetium.dll lacks DllGetActivationFactory export")
    else:
        exports = pe_exports(app.read(matches[0]))
        if "DllGetActivationFactory" not in exports:
            problems.append(f"{dll_name} lacks DllGetActivationFactory export")
    package_manifest = ET.fromstring(app.read("AppxManifest.xml"))
    registered = False
    for server in package_manifest.iter():
        if server.tag.rsplit("}", 1)[-1] != "InProcessServer":
            continue
        paths = [child.text or "" for child in server if child.tag.rsplit("}", 1)[-1] == "Path"]
        classes = [child.get("ActivatableClassId") for child in server
                   if child.tag.rsplit("}", 1)[-1] == "ActivatableClass"]
        if any(p.replace("\\", "/").rsplit("/", 1)[-1].lower() == dll_name.lower() for p in paths) and class_id in classes:
            registered = True
    if not registered:
        problems.append(f"missing in-process registration of {class_id} in {dll_name}")
    return problems


def verify(bundle, manifest, native, require_host_activation=False, require_release_engine=False):
    hashes = json.loads(manifest.read_text(encoding="utf-8-sig"))
    if set(hashes) != set(ASSETS):
        raise ValueError("Stage manifest must contain exactly the six runtime assets")
    required = required_exports(native)
    with zipfile.ZipFile(bundle) as outer:
        root = ET.fromstring(outer.read("AppxMetadata/AppxBundleManifest.xml"))
        packages = [p for p in root.iter() if p.tag.rsplit("}", 1)[-1] == "Package"
                    and p.get("Type") == "application" and p.get("Architecture", "").lower() == "arm"]
        if len(packages) != 1:
            raise ValueError("Expected exactly one ARM application package")
        # Seekable buffer allows zipfile to read the nested package without extracting files.
        with zipfile.ZipFile(io.BytesIO(outer.read(packages[0].attrib["FileName"]))) as app:
            if require_release_engine:
                check_release_hosts(app)
            host_problems = check_host_activation(app)
            for problem in host_problems:
                print(f"HOST {'FAIL' if require_host_activation else 'WARN'} {problem}", file=sys.stderr)
            if host_problems and require_host_activation:
                raise ValueError("Native host activation validation failed")
            if not host_problems:
                print("PASS native host activation export and registration")
            for name in ASSETS:
                matches = [n for n in app.namelist() if n.replace("\\", "/").rsplit("/", 1)[-1] == name]
                if len(matches) != 1:
                    raise ValueError(f"{name}: expected one entry, found {len(matches)}")
                data = app.read(matches[0])
                if not data or hashlib.sha256(data).hexdigest().lower() != str(hashes[name]).lower():
                    raise ValueError(f"{name}: SHA256 mismatch")
                if name.endswith(".dll"):
                    exports = pe_exports(data)
                    if name == "venetium_engine.dll":
                        if require_release_engine:
                            check_release_engine(data)
                        missing = required - exports
                        if missing:
                            raise ValueError("Missing engine exports: " + ", ".join(sorted(missing)))
                print(f"PASS {name}")
    print(f"PASS {len(required)} required engine exports")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bundle", type=Path)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--native-source", type=Path,
                        default=Path(__file__).resolve().parents[3] / "Amugram.Native.Venetium")
    parser.add_argument("--require-host-activation", action="store_true",
                        help="fail if native WinRT host activation is unavailable")
    parser.add_argument("--require-release-engine", action="store_true",
                        help="reject the diagnostic switch in the packaged engine")
    args = parser.parse_args()
    try:
        verify(args.bundle, args.manifest, args.native_source, args.require_host_activation,
               args.require_release_engine)
    except (OSError, ValueError, KeyError, TypeError, struct.error, zipfile.BadZipFile, ET.ParseError) as exc:
        print(f"FAIL {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
