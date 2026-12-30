"""Enable compact ARM code for the pinned Chromium Mini Apps build only."""
import argparse
from hashlib import sha256
from pathlib import Path
import re


BASE = "5e09b8f68b837e9a2daeb979999805872cc61d83cb227163b4295ec3bf1b981e"
FLAG = "amugram_arm_size"
SWITCH = b"""
    if (amugram_arm_size && is_clang && current_cpu == "arm" &&
        current_toolchain == default_toolchain && !is_debug) {
      cflags += [ "/clang:-Oz" ]
    }"""
DECL = b"""declare_args() {
  # Opt in only for the Amugram ARM32 Mini App. Keep host and speed
  # critical targets (V8, hot Blink paths) on their original settings.
  amugram_arm_size = false
}

"""


def edit(original):
    if sha256(original).hexdigest() != BASE:
        raise ValueError("Unrecognized Chromium compiler config")
    result = original
    for name in (b"optimize", b"optimize_max"):
        anchor = b'config("' + name + b'") {'
        if result.count(anchor) != 1:
            raise ValueError("Missing optimization config")
        start = result.index(anchor)
        end = result.index(b"\n}", start)
        marker = b"] + common_optimize_on_cflags"
        at = result.index(marker, start, end) + len(marker)
        result = result[:at] + SWITCH + result[at:]
    at = result.index(b'config("optimize") {')
    return result[:at] + DECL + result[at:]


def enable(src, output):
    args = src / "out" / output / "args.gn"
    settings = args.read_text(encoding="utf-8")
    for key, value in (("target_cpu", '"arm"'), ("is_w10m", "true"),
                       ("vw_miniapp_only", "true"), ("is_debug", "false")):
        if not re.search(rf"^{key}\s*=\s*{value}\s*(?:#.*)?$", settings, re.M):
            raise ValueError(f"Unexpected {key} in {args}")
    configured = re.findall(rf"^{FLAG}\s*=\s*(\w+)", settings, re.M)
    if configured and configured != ["true"]:
        raise ValueError("Conflicting size flag")
    path = src / "build/config/compiler/BUILD.gn"
    current = path.read_bytes()
    if DECL in current:
        if edit(current.replace(DECL, b"").replace(SWITCH, b"")) != current:
            raise ValueError("Unexpected local config edits")
    else:
        path.write_bytes(edit(current))
    if not configured:
        with args.open("ab") as out:
            out.write(f"\n{FLAG} = true\n".encode())
    print(f"Enabled {FLAG} in {args}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--src", type=Path, default=Path("Q:/src"))
    parser.add_argument("--output", default="w10m-miniapp")
    options = parser.parse_args()
    if not re.fullmatch(r"[a-zA-Z0-9_-]+", options.output):
        parser.error("Expected a single output name")
    enable(options.src, options.output)
