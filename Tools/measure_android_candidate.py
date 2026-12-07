"""Compare the Android v5 APK with a candidate and inspect ELF segment alignment."""
import argparse
import hashlib
import json
import re
import struct
from collections import Counter
from pathlib import Path
from zipfile import ZipFile


def bucket(name):
    if re.fullmatch(r"classes(?:\d+)?\.dex", name):
        return "Dalvik bytecode"
    if name.startswith("lib/"):
        return "Native libraries"
    if name.startswith("res/") or name == "resources.arsc" or name.startswith("META-INF/"):
        return "Android resources and metadata"
    if name.startswith("assets/bin/Data/"):
        return "Unity data and managed metadata"
    return "Other files"


def inspect(path):
    sizes = Counter()
    with ZipFile(path) as archive:
        for entry in archive.infolist():
            sizes[bucket(entry.filename)] += entry.compress_size
    size = path.stat().st_size
    sizes["ZIP headers, alignment and signing"] = size - sum(sizes.values())
    return {"bytes": size, "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
            "compressed_bytes": dict(sizes)}


def elf_load_segments(data):
    if data[:6] != b"\x7fELF\x02\x01":
        raise ValueError("Expected a 64-bit little-endian ELF")
    offset = struct.unpack_from("<Q", data, 32)[0]
    entry_size, count = struct.unpack_from("<HH", data, 54)
    segments = []
    for index in range(count):
        p_type, _, start, address, _, _, _, alignment = struct.unpack_from("<IIQQQQQQ", data, offset + index*entry_size)
        if p_type == 1:
            segments.append({"alignment": alignment, "congruent_16k": (address-start) % 16384 == 0})
    if not segments:
        raise ValueError("No ELF load segments")
    return segments


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("baseline", "apk", "bundle", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    old, new = inspect(args.baseline), inspect(args.apk)
    old_groups, new_groups = old["compressed_bytes"], new["compressed_bytes"]
    delta = {key: new_groups.get(key,0)-old_groups.get(key,0) for key in sorted(old_groups.keys() | new_groups.keys())}
    with ZipFile(args.bundle) as bundle:
        native = {name: elf_load_segments(bundle.read(name)) for name in bundle.namelist()
                  if "/lib/arm64-v8a/" in name and name.endswith(".so")}
    align_ok = bool(native) and all(seg["alignment"] >= 16384 and seg["congruent_16k"]
                                    for segments in native.values() for seg in segments)
    report = {"baseline_v5": old, "candidate_apk": new, "delta_bytes": new["bytes"]-old["bytes"],
              "delta_by_category": delta, "aab_bytes": args.bundle.stat().st_size,
              "aab_sha256": hashlib.sha256(args.bundle.read_bytes()).hexdigest(),
              "arm64_elf_16k": align_ok, "aab_native_segments": native}
    args.output.write_text(json.dumps(report, indent=2)+"\n", encoding="utf8")
    if not align_ok:
        raise SystemExit("Candidate has a native library incompatible with 16 KB pages")


if __name__ == "__main__":
    main()
