# Copyright (C) 2026 Pip Desktop contributors
# SPDX-License-Identifier: GPL-3.0-only
"""Bundle committed source and hash existing native builds. Never tag, sign or publish."""

import argparse
import hashlib
import io
import plistlib
import re
import subprocess
import sys
from pathlib import Path
from xml.etree import ElementTree
from zipfile import BadZipFile, ZipFile

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "release"


def require(ok, message):
    if not ok:
        raise ValueError(message)


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def version_label():
    label = (ROOT / "VERSION").read_text(encoding="ascii").strip()
    require(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+-preview\.[0-9]+", label), "Expected a preview VERSION.")
    numeric = label.split("-")[0]
    app = (ROOT / "source/Windows/App.cs").read_text(encoding="utf-8")
    for field, value in (("AssemblyInformationalVersion", label), ("AssemblyVersion", numeric + ".0"),
                         ("AssemblyFileVersion", numeric + ".0")):
        require(f'[assembly: {field}("{value}")]' in app, f"Windows {field} differs from VERSION.")
    product = ElementTree.parse(ROOT / "source/Windows/Setup.wxs").find("{*}Product")
    require(product is not None and product.get("Version") == numeric, "MSI version differs from VERSION.")
    info = plistlib.loads((ROOT / "source/Mac/Info.plist").read_bytes())
    require(info["PipVersion"] == label and info["CFBundleShortVersionString"] == numeric,
            "Mac version differs from VERSION.")
    return label


def verify_checkout(label, tag):
    require(not git("status", "--porcelain", "--untracked-files=normal"), "Use a clean, committed checkout.")
    require(not git("ls-files", "--cached", "--ignored", "--exclude-per-directory=.gitignore"),
            "A tracked file violates the repository ignore rules. Review the source tree.")
    commit = git("rev-parse", "HEAD").strip().decode("ascii")
    if tag is not None:
        require(tag == "v" + label, "The requested tag must be v followed by VERSION.")
        ref = "refs/tags/" + tag
        require(git("cat-file", "-t", ref).strip() == b"tag", "The existing tag must be annotated.")
        tagged = git("rev-parse", ref + "^{commit}").strip().decode("ascii")
        require(tagged == commit, "The annotated tag must point at this checkout.")
    return commit


def source_archive(prefix, commit):
    names = {s.decode("utf-8") for s in git("ls-files", "-z").split(b"\0") if s}
    required = {"LICENSE", "VERSION", "PRIVACY.md", "README.md", "BuildMac.sh", "BuildWindows.ps1",
                "source/Shared/feeds.txt", "source/Windows/Setup.wxs", "source/Mac/Pip.m"}
    require(required <= names, "Required source, build scripts or notices are missing.")
    data = git("archive", "--format=zip", "--prefix=" + prefix + "/", commit)
    with ZipFile(io.BytesIO(data)) as archive:
        require(archive.comment == commit.encode("ascii"), "Source commit ID mismatch.")
        files = [item for item in archive.infolist() if not item.is_dir()]
        expected = {prefix + "/" + name for name in names}
        require(len(files) == len(names) and {item.filename for item in files} == expected,
                "The source ZIP must contain exactly the tracked files.")
        for name in names:
            path = ROOT / name
            require(path.is_file() and not path.is_symlink(), f"Not a regular source file: {name}")
            require(archive.read(prefix + "/" + name) == path.read_bytes(), f"Source differs: {name}")
    return data


def check_mac(path):
    # The Mac job has already run lipo and codesign on the app and checked the extracted ZIP.
    base = "Pip Desktop.app/Contents/"
    files = {
        "Info.plist": "source/Mac/Info.plist",
        "Resources/feeds.txt": "source/Shared/feeds.txt",
        "Resources/walk.png": "source/Shared/pip.png",
        "Resources/return.png": "source/Mac/return.png",
        "Resources/Pip.icns": "source/Mac/Pip.icns",
        "Resources/LICENSE.txt": "LICENSE",
        "Resources/PRIVACY.txt": "PRIVACY.md",
    }
    with ZipFile(path) as archive:
        require(archive.testzip() is None, "Corrupt Mac ZIP.")
        paths = archive.namelist()
        require(len(paths) == len(set(paths)), "Duplicate Mac ZIP entry.")
        for inside, source in files.items():
            require(archive.read(base + inside) == (ROOT / source).read_bytes(), f"Mac mismatch: {inside}")
        require(archive.getinfo(base + "_CodeSignature/CodeResources").file_size > 0, "Missing Mac seal.")
        program = archive.getinfo(base + "MacOS/Pip")
        require(program.file_size > 0 and (program.external_attr >> 16) & 0o111, "Missing Mac executable mode.")


def prepare(windows_only=False, tag=None):
    require(not (windows_only and tag is not None), "A tagged draft requires both native packages.")
    label = version_label()
    commit = verify_checkout(label, tag)
    prefix = "Pip-Desktop-" + label
    msi = OUT / (prefix + ".msi")
    mac = OUT / (prefix + "-macOS.zip")
    source = OUT / (prefix + "-source.zip")
    sums = OUT / (prefix + "-SHA256.txt")
    require(not OUT.is_symlink(), "Use a local release directory.")
    require(not source.exists() and not sums.exists(), "Outputs already exist. Use a fresh build folder.")
    packages = [msi] if windows_only else [msi, mac]
    for item in packages:
        require(item.is_file() and not item.is_symlink(), f"Missing native build: {item.name}")
    # The Windows job extracts and compares all three MSI payloads before upload.
    with msi.open("rb") as binary:
        require(binary.read(8) == bytes.fromhex("d0cf11e0a1b11ae1") and msi.stat().st_size > 512,
                "Expected an MSI compound file.")
    if not windows_only:
        check_mac(mac)
    archive = source_archive(prefix, commit)
    digests = {item.name: hashlib.sha256(item.read_bytes()).hexdigest() for item in packages}
    digests[source.name] = hashlib.sha256(archive).hexdigest()
    checksums = "".join(f"{digests[name]}  {name}\n" for name in sorted(digests))
    created = []
    try:
        for path, data in ((source, archive), (sums, checksums.encode("ascii"))):
            with path.open("xb") as output:
                created.append(path)
                output.write(data)
    except OSError:
        for path in created:
            path.unlink(missing_ok=True)
        raise
    print(f"Verified source at {commit}. Wrote {source.name} and {sums.name}.")
    if windows_only:
        print("Local Windows review only. No macOS package or release draft.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--windows-only", action="store_true", help="Local Windows review, never a tagged draft")
    mode.add_argument("--tag", help="Require this existing annotated tag to match VERSION and HEAD")
    args = parser.parse_args()
    try:
        prepare(args.windows_only, args.tag)
    except (OSError, ValueError, KeyError, BadZipFile, ElementTree.ParseError, subprocess.CalledProcessError) as exc:
        sys.exit(f"Cannot prepare preview: {exc}")


if __name__ == "__main__":
    main()
