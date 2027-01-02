import argparse
import os
from pathlib import Path
import re
import struct
import subprocess
import tempfile
import xml.etree.ElementTree as ET


def create_uninstall_manifest(publish_dir: Path, manifest: Path) -> None:
    entries = sorted(publish_dir.rglob("*"))
    for entry in entries:
        relative = entry.relative_to(publish_dir)
        if entry.is_symlink() or any(not re.fullmatch(r"[\w .+-]+", part, re.ASCII) for part in relative.parts):
            raise ValueError(f"Unsupported payload path: {relative}")
        if not entry.is_file() and not entry.is_dir():
            raise ValueError(f"Unsupported payload entry: {relative}")

    with manifest.open("w", encoding="utf-8") as output:
        for entry in entries:
            if entry.is_file():
                relative = "\\".join(entry.relative_to(publish_dir).parts)
                output.write(f'Delete "$INSTDIR\\{relative}"\n')

        for directory in sorted((entry for entry in entries if entry.is_dir()), key=lambda path: len(path.parts), reverse=True):
            relative = "\\".join(directory.relative_to(publish_dir).parts)
            output.write(f'RMDir "$INSTDIR\\{relative}"\n')


def is_amd64_executable(path: Path) -> bool:
    with path.open("rb") as executable:
        dos_header = executable.read(64)
        if len(dos_header) != 64 or not dos_header.startswith(b"MZ"):
            return False
        pe_offset, = struct.unpack_from("<I", dos_header, 0x3C)
        executable.seek(pe_offset)
        return executable.read(6) == b"PE\x00\x00\x64\x86"


def main() -> None:
    parser = argparse.ArgumentParser(description="Build the Windows x64 installer from a self-contained publish directory.")
    parser.add_argument("publish_dir", type=Path)
    parser.add_argument("--makensis", default="makensis")
    args = parser.parse_args()

    installer_dir = Path(__file__).resolve().parent
    repo = installer_dir.parent
    publish_dir = args.publish_dir.resolve()
    for required in ("QuietOnTheSetUI.exe", "QuietOnTheSetUI.dll", "coreclr.dll", "hostfxr.dll", "System.Windows.Forms.dll"):
        if not (publish_dir / required).is_file():
            parser.error(f"{required} is missing from the self-contained publish directory")
    if not is_amd64_executable(publish_dir / "QuietOnTheSetUI.exe"):
        parser.error("The published app must be a Windows x64 executable")

    project = ET.parse(repo / "QuietOnTheSetUI" / "QuietOnTheSetUI.csproj")
    version = project.findtext(".//Version")
    if not version or not re.fullmatch(r"\d+\.\d+\.\d+", version):
        parser.error("Expected a three-part version in the application project")

    output_dir = repo / "artifacts" / "installer"
    output_dir.mkdir(parents=True, exist_ok=True)
    output = output_dir / f"Quiet-on-the-Set-{version}-Setup-win-x64.exe"
    option = "/" if os.name == "nt" else "-"
    with tempfile.TemporaryDirectory(prefix="quiet-nsis-", dir=output_dir) as scratch:
        manifest = Path(scratch) / "RemovePayload.nsh"
        create_uninstall_manifest(publish_dir, manifest)
        defines = {
            "APP_VERSION": version,
            "PAYLOAD_DIR": publish_dir,
            "UNINSTALL_MANIFEST": manifest,
            "INSTALLER_EXE": output,
        }
        subprocess.run(
            [args.makensis, *(f"{option}D{name}={value}" for name, value in defines.items()), installer_dir / "QuietOnTheSet.nsi"],
            cwd=installer_dir,
            check=True,
        )

    print(output)


if __name__ == "__main__":
    main()
