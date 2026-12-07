"""Validate the ball-carry verification build without using a device. Run from project root."""
import hashlib
import io
import json
import os
import re
import struct
import subprocess
import tempfile
from pathlib import Path
from zipfile import ZipFile
from xml.etree import ElementTree
from PIL import Image


OUT = Path(__file__).resolve().parent
BUILDS = Path("Builds/Android")
KIT = Path(os.getenv("SHIBAMACHI_ANDROIDPLAYER", "F:/Unity/Editors/6000.6.9f1/Editor/Data/PlaybackEngines/AndroidPlayer"))
JDK = KIT / "OpenJDK/bin"
BT = KIT / "SDK/build-tools/36.0.0"
BUNDLE = [JDK / "java.exe", "-jar", KIT / "Tools/bundletool-all-1.17.2.jar"]
SPEC = Path("Evidence/AndroidPlay/device-spec.json")
OLD_ART_COMMIT = "a4a30e2df6a9d06ba4c713ef586f8042531323eb"
EXPECTED = {
    "apk": "b2ec8e8b3f4e486aa118c87cb45a8e3d9d3ef0d49d44830fc465780858722567",
    "aab": "baaf75740ea99ad0eb0fea5bd03d2218be99ba2e365874bbfb8b9ad38b2343db",
    "old_apk": "263b42ec8ea14926bad57e5fb82a2d644b3216a2be34e4a755b86077ac7473fd",
    "old_aab": "13feb7cb9c88684d2acf197d397c8c569045eb65f076afe7e5cf2ea84d13d521",
    "v5": "25e89d89d104cee93a8eb43e336ea60b4b4a571bdf5a61d3ce2565877ce75de5",
}
PATHS = {
    "apk": BUILDS / "Shibamachi.apk", "aab": BUILDS / "Shibamachi-local.aab",
    "old_apk": BUILDS / "20261202/Shibamachi.apk", "old_aab": BUILDS / "20261202/Shibamachi-local.aab",
    "v5": BUILDS / "LazyKickers.apk"
}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def record(path):
    return {"path": path.as_posix(), "bytes": path.stat().st_size, "sha256": sha(path.read_bytes())}


def run(args):
    result = subprocess.run([str(x) for x in args], capture_output=True)
    log = (result.stdout + result.stderr).decode("utf-8", errors="replace")
    if result.returncode:
        raise RuntimeError(log[-3000:])
    return log


def save(name, data):
    (OUT / name).write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def category(path):
    if path.startswith("assets/bin/Data/"):
        return "Unity game data and metadata"
    if path.endswith(".so"):
        return "Native libraries"
    if re.fullmatch(r"classes\d*\.dex", path):
        return "Android executable code (DEX)"
    if path.startswith("res/") or path in ("AndroidManifest.xml", "resources.arsc"):
        return "Android manifest and resources"
    return "Other ZIP entries"


def compressed(path):
    sizes = {}
    with ZipFile(path) as z:
        for e in z.infolist():
            cat = category(e.filename)
            sizes[cat] = sizes.get(cat, 0) + e.compress_size
    sizes["ZIP headers, alignment and signing"] = path.stat().st_size - sum(sizes.values())
    return sizes


def normalized(image):
    # Transparent RGB can be dilated by Unity during import. Ignore RGB only at alpha = 0.
    pixels = bytearray(image.convert("RGBA").tobytes())
    for alpha in range(3, len(pixels), 4):
        if pixels[alpha] == 0:
            pixels[alpha-3:alpha] = bytes(3)
    return bytes(pixels)


def sprite(raw, png):
    img = Image.open(io.BytesIO(png)).convert("RGBA")
    source = normalized(img)
    size = len(source)
    offsets = []
    for marker in re.finditer(re.escape(struct.pack("<I", size)), raw):
        pos = marker.end()
        if pos + size > len(raw):
            continue
        decoded = Image.frombytes("RGBA", img.size, raw[pos:pos+size]).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
        if normalized(decoded) == source:
            offsets.append(pos)
    assert len(offsets) == 1, offsets
    return {"png_sha256": sha(png), "decoded_visible_rgba_sha256": sha(source), "rgba_start_byte": offsets[0],
            "dimensions": list(img.size), "matched_all_alpha_and_visible_colors": True, "unity_entry_sha256": sha(raw)}


def assets(apk, aab, old):
    out = {}
    with ZipFile(apk) as az, ZipFile(aab) as bz:
        for role in ["RBHolding", "QBHolding", "WRHolding"]:
            png = Path("Assets/Resources/Art") / (role + ".png")
            original = subprocess.check_output(["git", "show", OLD_ART_COMMIT + ":" + png.as_posix()]) if old else png.read_bytes()
            guid = re.search(r"^guid: (\w+)$", Path(str(png) + ".meta").read_text(), re.M)[1]
            entry = "assets/bin/Data/" + guid
            serialized = az.read(entry)
            assert bz.read("base/" + entry) == serialized
            out[role] = dict(entry=entry, source=png.as_posix(), **sprite(serialized, original))
        for name in ("lib/arm64-v8a/libil2cpp.so", "assets/bin/Data/Managed/Metadata/global-metadata.dat"):
            raw = az.read(name)
            assert raw == bz.read("base/" + name)
            out[name] = {"sha256": sha(raw), "bytes": len(raw)}
    return out


def elf_alignment(raw):
    assert raw[:6] == b"\x7fELF\x02\x01"
    assert struct.unpack_from("<H", raw, 18)[0] == 183  # ELF machine AArch64
    off = struct.unpack_from("<Q", raw, 32)[0]
    stride, count = struct.unpack_from("<HH", raw, 54)
    loads = []
    for idx in range(count):
        typ, _, offset, vaddr, _, _, _, align = struct.unpack_from("<II6Q", raw, off + stride * idx)
        if typ == 1:
            assert align >= 16384 and (vaddr - offset) % 16384 == 0
            loads.append({"p_align": align, "offset": offset, "vaddr": vaddr})
    assert loads
    return loads


def apk_signer(path):
    result = run([JDK / "java.exe", "-jar", BT / "lib/apksigner.jar", "verify", "--verbose", "--print-certs", path])
    fp = re.search(r"certificate SHA-256 digest: ([0-9a-f]{64})", result)[1]
    assert "CN=Android Debug" in result
    return fp


def main():
    files = {n: record(p) for n, p in PATHS.items()}
    assert all(files[k]["sha256"] == v for k, v in EXPECTED.items())
    categories = {k: compressed(PATHS[k]) for k in ("v5", "old_apk", "apk")}
    deltas = {}
    for previous in ("v5", "old_apk"):
        delta = {c: v - categories[previous][c] for c, v in categories["apk"].items()}
        actual = files["apk"]["bytes"] - files[previous]["bytes"]
        assert sum(delta.values()) == actual
        deltas[previous] = {"bytes": actual, "percent": round(actual * 100 / files[previous]["bytes"], 5),
                            "by_category": delta}
    old = assets(PATHS["old_apk"], PATHS["old_aab"], True)
    new = assets(PATHS["apk"], PATHS["aab"], False)
    for role in ("RBHolding", "QBHolding", "WRHolding"):
        assert old[role]["decoded_visible_rgba_sha256"] != new[role]["decoded_visible_rgba_sha256"]
    compare = {"old_source_commit": OLD_ART_COMMIT, "old": old, "candidate": new,
               "binary_change": {n: old[n]["sha256"] != new[n]["sha256"] for n in new if "sha256" in new[n]},
               "same_per_generation_across_apk_and_aab": True,
               "render_source_input": record(Path("Assets/Scripts/UI/FieldGraphic.cs"))}
    bee = Path("Library/Bee")
    gradle_source = bee / "Android/Prj/IL2CPP/Gradle/unityLibrary/src/main"
    compiled = gradle_source / "jniLibs/arm64-v8a/libil2cpp.so"
    metadata = gradle_source / "assets/bin/Data/Managed/Metadata/global-metadata.dat"
    ui_assembly = bee / "artifacts/Android/ManagedStripped/LazyKickers.UI.dll"
    backup = bee / "Android/Prj/IL2CPP/Il2CppBackup/Managed/LazyKickers.UI.dll"
    if all(path.is_file() for path in (compiled, metadata, ui_assembly, backup)):
        assert sha(compiled.read_bytes()) == new["lib/arm64-v8a/libil2cpp.so"]["sha256"]
        assert sha(metadata.read_bytes()) == new["assets/bin/Data/Managed/Metadata/global-metadata.dat"]["sha256"]
        assert ui_assembly.read_bytes() == backup.read_bytes()
        compare["candidate_build_inputs"] = [record(p) for p in (ui_assembly, backup, compiled, metadata)]
        cpp = bee / "artifacts/Android/il2cppOutput/cpp/LazyKickers.UI__1.cpp"
        method = re.search(r"IL2CPP_METHOD_ATTR void FieldBallLayer_OnPopulateMesh_\w+ [^\n]+\n\{.*?\n\}", cpp.read_text(encoding="utf-8"), re.S)[0]
        assert ".___active;" in method and ".___state;" in method and "((uint32_t)2)" in method
        assert "enum BallState { Held, Preparing, Flying }" in Path("Assets/Scripts/Simulation/FootballSimulation.cs").read_text(encoding="utf-8")
        compare["il2cpp_mesh_method"] = {"cpp": cpp.as_posix(), "sha256": sha(method.encode("utf-8")),
            "field_ball_mesh_state_filter": "active and Flying (enum value 2)"}
    save("asset-provenance.json", compare)
    bundle = PATHS["aab"]
    run([*BUNDLE, "validate", "--bundle=" + str(bundle)])
    config = json.loads(run([*BUNDLE, "dump", "config", "--bundle=" + str(bundle)]))
    assert config["optimizations"]["uncompressNativeLibraries"]["alignment"] == "PAGE_ALIGNMENT_16K"
    manifest = ElementTree.fromstring(run([*BUNDLE, "dump", "manifest", "--bundle=" + str(bundle), "--module=base"]))
    a = "{http://schemas.android.com/apk/res/android}"
    info = {"package": manifest.get("package"), "version_code": manifest.get(a+"versionCode"),
            "target_sdk": manifest.find("uses-sdk").get(a+"targetSdkVersion")}
    jar_verify = run([JDK / "jarsigner.exe", "-J-Duser.language=en", "-verify", bundle])
    assert "jar verified." in jar_verify
    cert = run([JDK / "keytool.exe", "-J-Duser.language=en", "-printcert", "-jarfile", bundle])
    bundle_fp = re.search(r"SHA256:\s*([A-F\d:]{95})", cert)[1].replace(":", "").lower()
    assert "CN=Android Debug" in cert and apk_signer(PATHS["apk"]) == bundle_fp
    run([BT / "zipalign.exe", "-c", "-P", "16", "4", PATHS["apk"]])
    with ZipFile(bundle) as z:
        native = {n: elf_alignment(z.read(n)) for n in z.namelist() if n.endswith(".so")}
    assert native
    with tempfile.TemporaryDirectory() as tmp:
        apks = Path(tmp) / "carry.apks"
        run([*BUNDLE, "build-apks", "--bundle=" + str(bundle), "--output=" + str(apks), "--device-spec=" + str(SPEC)])
        splits = []
        with ZipFile(apks) as z:
            for n in z.namelist():
                if not n.endswith(".apk"):
                    continue
                block = z.read(n)
                path = Path(tmp) / Path(n).name
                path.write_bytes(block)
                assert apk_signer(path) == bundle_fp
                run([BT / "zipalign.exe", "-c", "-P", "16", "4", path])
                with ZipFile(path) as piece:
                    for so in (s for s in piece.namelist() if s.endswith(".so")):
                        assert elf_alignment(piece.read(so)) == native["base/" + so]
                splits.append({"name": n, "sha256": sha(block), "bytes": len(block), "zipalign_P16": True})
        assert {Path(s["name"]).name for s in splits} == {"base-master.apk", "base-arm64_v8a.apk"}
    save("packages.json", {"exact_inputs": files, "compressed_zip_entry_bytes": categories, "apk_deltas": deltas,
         "bundletool": "1.17.2", "bundletool_validate": True, "bundle_manifest": info,
         "bundle_zip_alignment": "PAGE_ALIGNMENT_16K", "standalone_apk_zipalign_P16": True,
         "all_aab_arm64_native_LOAD": native, "saved_device_spec": record(SPEC), "derived_splits": splits,
         "aab_jarsigner_verified": True, "apk_and_splits_apksigner_verified": True,
         "signer_subject": "CN=Android Debug, O=Android, C=US", "signer_SHA256": bundle_fp,
         "owner_release_signing_verified": False, "runtime_16K_test_in_this_check": False})
    print("PASS", files["apk"], files["aab"], deltas)


if __name__ == "__main__":
    main()
