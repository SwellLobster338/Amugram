"""Verify diagnostic repacking preserves binaries/resources, allowing signing metadata regeneration."""
import base64
import hashlib
import io
import json
import sys
import zipfile
import xml.etree.ElementTree as ET
from pathlib import Path

CATALOG = "AppxMetadata/CodeIntegrity.cat"
FOOTPRINT = {"AppxSignature.p7x", "AppxBlockMap.xml", "[Content_Types].xml", CATALOG}
BLOCK_NS = "{http://schemas.microsoft.com/appx/2010/blockmap}"


def block_hashes(archive):
    names = {name.replace("\\", "/"): name for name in archive.namelist()}
    for entry in ET.fromstring(archive.read("AppxBlockMap.xml")).findall(BLOCK_NS + "File"):
        data = archive.read(names[entry.get("Name").replace("\\", "/")])
        assert len(data) == int(entry.get("Size")), entry.get("Name")
        blocks = entry.findall(BLOCK_NS + "Block")
        assert len(blocks) == (len(data) + 65535) // 65536, entry.get("Name")
        for index, block in enumerate(blocks):
            assert hashlib.sha256(data[index * 65536:(index + 1) * 65536]).digest() == base64.b64decode(block.get("Hash")), entry.get("Name")


def structure(node):
    return (node.tag, tuple(sorted(node.attrib.items())), (node.text or "").strip(), tuple(structure(child) for child in node))


def identity(root):
    return next(node for node in root if node.tag.endswith("}Identity"))


def verify(source, output, version):
    report = []
    with zipfile.ZipFile(source) as old, zipfile.ZipFile(output) as new:
        block_hashes(new)
        old_bundle = identity(ET.fromstring(old.read("AppxMetadata/AppxBundleManifest.xml")))
        new_bundle = identity(ET.fromstring(new.read("AppxMetadata/AppxBundleManifest.xml")))
        assert new_bundle.get("Version") == version
        for key in ("Name", "Publisher"):
            assert new_bundle.get(key) == old_bundle.get(key)
        packages = {name for name in old.namelist() if name.endswith(".appx")}
        assert packages == {name for name in new.namelist() if name.endswith(".appx")}
        for name in sorted(packages):
            with zipfile.ZipFile(io.BytesIO(old.read(name))) as old_app, zipfile.ZipFile(io.BytesIO(new.read(name))) as new_app:
                block_hashes(new_app)
                old_manifest = ET.fromstring(old_app.read("AppxManifest.xml"))
                new_manifest = ET.fromstring(new_app.read("AppxManifest.xml"))
                old_id, new_id = identity(old_manifest), identity(new_manifest)
                assert new_id.get("Version") == version, name
                new_id.set("Version", old_id.get("Version"))
                assert structure(old_manifest) == structure(new_manifest), name + " manifest differs beyond version"
                old_files = set(old_app.namelist()) - FOOTPRINT - {"AppxManifest.xml"}
                new_files = set(new_app.namelist()) - FOOTPRINT - {"AppxManifest.xml"}
                assert old_files == new_files, name + " file set differs"
                for payload in old_files:
                    assert hashlib.sha256(old_app.read(payload)).digest() == hashlib.sha256(new_app.read(payload)).digest(), name + "/" + payload
                # The signing catalog is rebuilt by SignTool. Record both
                # hashes so this expected exception is visible in the report.
                catalog_hash = lambda app: hashlib.sha256(app.read(CATALOG)).hexdigest() if CATALOG in app.namelist() else None
                report.append({"package": name, "unchanged_files": len(old_files),
                               "source_catalog_sha256": catalog_hash(old_app),
                               "diagnostic_catalog_sha256": catalog_hash(new_app)})
    return report


if __name__ == "__main__":
    source, output, version = sys.argv[1:4]
    result = verify(source, output, version)
    Path(output + ".comparison.json").write_text(json.dumps({"diagnostic_only": True, "target_version": version, "regenerated_signing_files": sorted(FOOTPRINT), "packages": result}, indent=2), encoding="utf-8")
    print(f"PASS diagnostic payload comparison and block hashes for {len(result)} packages.")
