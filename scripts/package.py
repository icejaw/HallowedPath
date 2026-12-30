#!/usr/bin/env python3
"""Build and inspect the Release plugin, then assemble a local r2modman archive."""
import json
from pathlib import Path
import re
import struct
import subprocess
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "src/HallowedPath"
META = ROOT / "thunderstore"


def require(condition, message):
    if not condition:
        raise SystemExit(message)


def main():
    manifest = json.loads((META / "manifest.json").read_text())
    version = manifest["version_number"]
    require(manifest["name"] == "HallowedPath", "Unexpected mod name")
    require(re.fullmatch(r"\d+\.\d+\.\d+", version), "Expected a three-part version")
    project = ET.parse(SOURCE / "HallowedPath.csproj")
    require(project.findtext("PropertyGroup/Version") == version, "Project/manifest version mismatch")
    require(0 < len(manifest["description"]) <= 250, "Invalid package description")
    require("bbepis-BepInExPack-5.4.2122" in manifest["dependencies"], "Missing BepInEx")
    icon = (META / "icon.png").read_bytes()
    require(icon[:8] == b"\x89PNG\r\n\x1a\n" and struct.unpack(">II", icon[16:24]) == (256, 256),
            "Expected a 256x256 PNG")

    subprocess.run(["dotnet", "msbuild", "tests/HallowedPath.Tests", "-t:Verify",
                    "-p:Configuration=Release", "-m:1"], cwd=ROOT, check=True)
    files = {name: (META / name).read_bytes()
             for name in ("manifest.json", "README.md", "CHANGELOG.md", "icon.png")}
    files["LICENSE"] = (ROOT / "LICENSE").read_bytes()
    files["BepInEx/plugins/HallowedPath/HallowedPath.dll"] = (
        SOURCE / "bin/Release/netstandard2.1/HallowedPath.dll").read_bytes()

    output = ROOT / "dist" / f"HallowedPath-{version}.zip"
    output.parent.mkdir(exist_ok=True)
    with zipfile.ZipFile(output, "w") as archive:
        for name, data in sorted(files.items()):
            entry = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
            entry.external_attr = 0o100644 << 16
            archive.writestr(entry, data, compress_type=zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(output) as archive:
        require(archive.namelist() == sorted(files), "Unexpected package contents")
        require(all(archive.read(name) == data for name, data in files.items()), "Failed ZIP verification")
    print(f"Verified {output}")


if __name__ == "__main__":
    main()
