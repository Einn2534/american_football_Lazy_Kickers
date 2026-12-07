"""Run from the Unity project root after building both local Android packages."""
import hashlib
import json
import os
import re
import struct
import subprocess
from collections import Counter
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile


BASE = Path("Builds/Android")
KIT = Path(os.environ.get("SHIBAMACHI_ANDROIDPLAYER", "F:/Unity/Editors/6000.6.9f1/Editor/Data/PlaybackEngines/AndroidPlayer"))
JDK = KIT / "OpenJDK/bin"
TOOLS = KIT / "SDK/build-tools/36.0.0"
JAVA = [JDK / "java.exe", "-Xmx128m", "-Duser.language=en"]
BUNDLE = [*JAVA, "-jar", KIT / "Tools/bundletool-all-1.17.2.jar"]


def command(args):
    result = subprocess.run([str(arg) for arg in args], capture_output=True, check=True)
    return result.stdout.decode("utf-8", errors="replace")


def digest(reader):
    value = hashlib.sha256()
    for chunk in iter(lambda: reader.read(1024 * 1024), b""):
        value.update(chunk)
    return value.hexdigest()


def build_info(path):
    with path.open("rb") as f:
        sha = digest(f)
    return {"path": path.as_posix(), "bytes": path.stat().st_size, "sha256": sha}


def assembly(path):
    name = "lib/arm64-v8a/libil2cpp.so"
    with ZipFile(path) as z, z.open(("base/" if path.suffix == ".aab" else "") + name) as f:
        return digest(f)


def string_literals(path):
    name = "assets/bin/Data/Managed/Metadata/global-metadata.dat"
    with ZipFile(path) as archive:
        data = archive.read(("base/" if path.suffix == ".aab" else "") + name)
    magic, version, table_offset, table_size, offset_count, payload, payload_size, literal_count = struct.unpack_from("<8I", data)
    assert magic == 0xFAB11BAF and version == 108
    assert table_size == offset_count * 4 and literal_count + 1 == offset_count
    offsets = struct.unpack_from(f"<{offset_count}I", data, table_offset)
    assert offsets[0] == 0 and offsets[-1] == payload_size and tuple(sorted(offsets)) == offsets
    strings = Counter(data[payload + a:payload + b] for a, b in zip(offsets, offsets[1:]))
    return strings, hashlib.sha256(data).hexdigest()


def verify_short_label(apk, aab):
    old_dir = BASE / "20261203-ball-drop-before-label"
    old_apk, old_aab = old_dir / apk.name, old_dir / aab.name
    before, old_sha = string_literals(old_apk)
    after, new_sha = string_literals(apk)
    assert (before, old_sha) == string_literals(old_aab)
    assert (after, new_sha) == string_literals(aab)
    removed = [s.decode("utf-8") for s in (before - after).elements()]
    added = [s.decode("utf-8") for s in (after - before).elements()]
    assert removed == ["このまま"] and added == ["残る"]
    return {"previous_packages": [build_info(old_apk), build_info(old_aab)],
            "global_metadata_matching_between_formats_before_sha256": old_sha,
            "global_metadata_matching_between_formats_after_sha256": new_sha,
            "all_differences_in_compiled_string_literals": {"removed": removed, "added": added}}


def compression_groups(path):
    totals = {}
    with ZipFile(path) as z:
        for entry in z.infolist():
            name = entry.filename
            if name.startswith("assets/bin/Data/"):
                category = "unity_data"
            elif name.endswith(".so"):
                category = "native_libraries"
            elif re.fullmatch(r"classes\d*\.dex", name):
                category = "dex"
            elif name.startswith("res/") or name in {"AndroidManifest.xml", "resources.arsc"}:
                category = "android_resources_and_manifest"
            else:
                category = "other"
            totals[category] = totals.get(category, 0) + entry.compress_size
    totals["zip_overhead_alignment_signing"] = path.stat().st_size - sum(totals.values())
    return totals


def apk_delta(candidate, old):
    current = compression_groups(candidate)
    prior = compression_groups(old)
    return {name: current.get(name, 0) - prior.get(name, 0) for name in sorted(current.keys() | prior.keys())}


def check_elf(path):
    values = {}
    with ZipFile(path) as z:
        for name in (n for n in z.namelist() if n.endswith(".so")):
            with z.open(name) as f:
                block = f.read(64)
                assert block[:6] == b"\x7fELF\x02\x01" and int.from_bytes(block[18:20], "little") == 183
                offset = struct.unpack_from("<Q", block, 32)[0]
                size, count = struct.unpack_from("<HH", block, 54)
                f.seek(offset)
                aligns = []
                for _ in range(count):
                    typ, _, file_offset, addr, _, _, _, align = struct.unpack_from("<II6Q", f.read(size))
                    if typ == 1:
                        assert align >= 16384 and (addr - file_offset) % 16384 == 0
                        aligns.append(align)
                assert aligns
                values[name] = min(aligns)
    assert values
    return values


def main():
    apk = BASE / "Shibamachi.apk"
    aab = BASE / "Shibamachi-local.aab"
    old_dir = BASE / "20261203-buttons"
    v5 = BASE / "LazyKickers.apk"
    artifacts = {label: build_info(path) for label, path in {
        "apk": apk, "aab": aab, "old_apk": old_dir / apk.name, "old_aab": old_dir / aab.name, "v5": v5}.items()}
    assert artifacts["old_apk"]["sha256"] == "5744bfb46bada78eef8497d436a9f2cd6d64d3b23297a55fa4544df3ebccd842"
    assert artifacts["old_aab"]["sha256"] == "32a484853b396915eab31e54cbb3e29216d71f31893eaff1cd982ef36a208d33"
    assert artifacts["v5"]["sha256"] == "25e89d89d104cee93a8eb43e336ea60b4b4a571bdf5a61d3ce2565877ce75de5"
    current_il = assembly(apk)
    prior_il = assembly(old_dir / apk.name)
    assert current_il == assembly(aab) and prior_il == assembly(old_dir / aab.name) and prior_il != current_il
    command([*BUNDLE, "validate", "--bundle=" + str(aab)])
    config = json.loads(command([*BUNDLE, "dump", "config", "--bundle=" + str(aab)]))
    alignment = config["optimizations"]["uncompressNativeLibraries"]["alignment"]
    assert alignment == "PAGE_ALIGNMENT_16K"
    command([TOOLS / "zipalign.exe", "-c", "-P", "16", "4", apk])
    libs = check_elf(aab)
    assert {"base/" + key: value for key, value in check_elf(apk).items()} == libs
    output = command([*JAVA, "-jar", TOOLS / "lib/apksigner.jar", "verify", "--verbose", "--print-certs", apk])
    apk_fp = re.search(r"certificate SHA-256 digest: ([a-f0-9]+)", output).group(1)
    assert "jar verified." in command([JDK / "jarsigner.exe", "-J-Xmx128m", "-J-Duser.language=en", "-verify", aab])
    cert = command([JDK / "keytool.exe", "-J-Xmx128m", "-J-Duser.language=en", "-printcert", "-jarfile", aab])
    fp = re.search(r"SHA256:\s*([A-F0-9:]+)", cert).group(1).replace(":", "").lower()
    assert "CN=Android Debug" in cert and fp == apk_fp == "470dbff9155432bacd9112e9fc396d172dd07fac3528da6b31f0fe47ad25d1db"
    ns = "{http://schemas.android.com/apk/res/android}"
    manifest = ElementTree.fromstring(command([*BUNDLE, "dump", "manifest", "--bundle=" + str(aab), "--module=base"]))
    attrs = {"name": manifest.get("package"), "versionCode": manifest.get(ns + "versionCode"), "versionName": manifest.get(ns + "versionName")}
    badging = command([TOOLS / "aapt.exe", "dump", "badging", apk])
    assert all(key + "='" + value + "'" in badging.splitlines()[0] for key, value in attrs.items())
    assert attrs == {"name": "jp.lazykickers.footballidle", "versionCode": "6", "versionName": "1.0.0"}
    target = manifest.find("uses-sdk").get(ns + "targetSdkVersion")
    assert target == "36" and "targetSdkVersion:'36'" in badging
    report = {
        "packages": artifacts, "unity_editor": "6000.6.9f1", "matching_manifest": attrs, "target_sdk": target,
        "notice_short_label": verify_short_label(apk, aab),
        "bundletool_1_17_2_validate": True, "aab_jarsigner_verified": True, "apk_apksigner_verified": True,
        "matching_signer_sha256": fp, "signer": "CN=Android Debug, O=Android, C=US", "verification_key_only": True,
        "current_apk_aab_identical_arm64_libil2cpp_sha256": current_il, "prior_libil2cpp_sha256": prior_il,
        "bundle_native_alignment": alignment, "apk_zipalign_P16": True, "apk_aab_native_elf_min_load_alignment": libs,
        "delta_from_previous_bytes": {key: artifacts[key]["bytes"] - artifacts["old_" + key]["bytes"] for key in ("apk", "aab")},
        "delta_apk_from_v5_bytes": artifacts["apk"]["bytes"] - artifacts["v5"]["bytes"],
        "apk_compressed_delta_bytes_vs_previous": apk_delta(apk, old_dir / apk.name),
        "apk_compressed_delta_bytes_vs_v5": apk_delta(apk, v5),
    }
    path = Path(__file__).with_name("package-verification.json")
    path.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(path)


if __name__ == "__main__":
    main()
