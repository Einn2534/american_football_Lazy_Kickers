"""Run from the project root after the Android APK and local AAB have been built."""
import json
import re
import runpy
from pathlib import Path
from xml.etree import ElementTree


android_play = Path(__file__).resolve().parents[2]
previous_checks = runpy.run_path(str(android_play / "BallDrop/build/verify.py"))
command = previous_checks["command"]
assembly = previous_checks["assembly"]
build_info = previous_checks["build_info"]
BASE, BUNDLE, JDK, JAVA, TOOLS = [previous_checks[k] for k in ("BASE", "BUNDLE", "JDK", "JAVA", "TOOLS")]
apk, aab = BASE / "Shibamachi.apk", BASE / "Shibamachi-local.aab"
old_dir = BASE / "20261203-supply-notices"
old_apk, old_aab = old_dir / apk.name, old_dir / aab.name
v5 = BASE / "LazyKickers.apk"


def main():
    packages = {key: build_info(value) for key, value in
                {"apk": apk, "aab": aab, "old_apk": old_apk, "old_aab": old_aab, "v5": v5}.items()}
    assert packages["old_apk"]["sha256"] == "0426d10f379c55d6a829cc9388a7011b62aa025162b39e42afe4f48d7b3881fc"
    assert packages["old_aab"]["sha256"] == "30ad3923dfab8d8999540ea4182aa13822cc552cf147827c4f20f4620567fbad"
    assert packages["v5"]["sha256"] == "25e89d89d104cee93a8eb43e336ea60b4b4a571bdf5a61d3ce2565877ce75de5"

    old_il, new_il = assembly(old_apk), assembly(apk)
    assert assembly(old_aab) == old_il and assembly(aab) == new_il and new_il != old_il
    old_strings, old_meta = previous_checks["string_literals"](old_apk)
    new_strings, new_meta = previous_checks["string_literals"](apk)
    assert previous_checks["string_literals"](aab) == (new_strings, new_meta)
    assert previous_checks["string_literals"](old_aab) == (old_strings, old_meta)

    command([*BUNDLE, "validate", "--bundle=" + str(aab)])
    manifest = ElementTree.fromstring(command([*BUNDLE, "dump", "manifest", "--bundle=" + str(aab), "--module=base"]))
    ns = "{http://schemas.android.com/apk/res/android}"
    package = {"name": manifest.get("package"), "versionCode": manifest.get(ns + "versionCode"), "versionName": manifest.get(ns + "versionName")}
    target = manifest.find("uses-sdk").get(ns + "targetSdkVersion")
    badging = command([TOOLS / "aapt.exe", "dump", "badging", apk])
    assert all(k + "='" + v + "'" in badging.splitlines()[0] for k, v in package.items())
    assert package == {"name": "jp.lazykickers.footballidle", "versionCode": "6", "versionName": "1.0.0"}
    assert target == "36" and "targetSdkVersion:'36'" in badging

    spec = command([*JAVA, "-jar", TOOLS / "lib/apksigner.jar", "verify", "--verbose", "--print-certs", apk])
    apk_fp = re.search(r"certificate SHA-256 digest: ([a-f0-9]+)", spec).group(1)
    assert "jar verified." in command([JDK / "jarsigner.exe", "-J-Xmx128m", "-J-Duser.language=en", "-verify", aab])
    cert = command([JDK / "keytool.exe", "-J-Xmx128m", "-J-Duser.language=en", "-printcert", "-jarfile", aab])
    fp = re.search(r"SHA256:\s*([A-F0-9:]+)", cert).group(1).replace(":", "").lower()
    assert fp == apk_fp == "470dbff9155432bacd9112e9fc396d172dd07fac3528da6b31f0fe47ad25d1db" and "CN=Android Debug" in cert

    config = json.loads(command([*BUNDLE, "dump", "config", "--bundle=" + str(aab)]))
    alignment = config["optimizations"]["uncompressNativeLibraries"]["alignment"]
    assert alignment == "PAGE_ALIGNMENT_16K"
    command([TOOLS / "zipalign.exe", "-c", "-P", "16", "4", apk])
    libs = previous_checks["check_elf"](aab)
    assert {"base/" + key: value for key, value in previous_checks["check_elf"](apk).items()} == libs
    result = {
        "packages": packages, "matching_manifest": package, "target_sdk": target, "unity_editor": "6000.6.9f1",
        "bundletool_1_17_2_validate": True, "apk_apksigner_verified": True, "aab_jarsigner_verified": True,
        "matching_signer_sha256": fp, "signer": "CN=Android Debug, O=Android, C=US", "verification_key_only": True,
        "bundle_native_alignment": alignment, "apk_zipalign_P16": True, "apk_aab_native_elf_min_load_alignment": libs,
        "current_apk_aab_identical_arm64_libil2cpp_sha256": new_il, "prior_libil2cpp_sha256": old_il,
        "current_apk_aab_identical_metadata_sha256": new_meta, "prior_metadata_sha256": old_meta,
        "delta_from_previous_bytes": {key: packages[key]["bytes"] - packages["old_" + key]["bytes"] for key in ("apk", "aab")},
        "delta_apk_from_v5_bytes": packages["apk"]["bytes"] - packages["v5"]["bytes"],
        "apk_compressed_delta_bytes_vs_previous": previous_checks["apk_delta"](apk, old_apk),
        "apk_compressed_delta_bytes_vs_v5": previous_checks["apk_delta"](apk, v5),
    }
    path = Path(__file__).with_name("package-verification.json")
    path.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(path)


if __name__ == "__main__":
    main()
