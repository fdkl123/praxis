#!/usr/bin/env python3
"""Build a .unitypackage from the com.praxis.runtime UPM package, without Unity.

A .unitypackage is a gzip-compressed tar keyed by asset GUID: each asset lives in a
`<guid>/` entry holding `pathname` (project-relative path), `asset` (file bytes, omitted
for folders) and `asset.meta` (the .meta yaml). Since a .unitypackage imports into
Assets/, we remap Packages/com.praxis.runtime/* -> Assets/Praxis/*.

Dev-only content is excluded so the shipped package is just the product runtime.
Run: python Tools/pack-unitypackage.py
"""
import io
import os
import re
import sys
import gzip
import tarfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PKG = os.path.join(ROOT, "Packages", "com.praxis.runtime")
DEST_PREFIX = "Assets/Praxis"
OUT = os.path.join(ROOT, "dist", "Praxis.unitypackage")

# Excluded from the shipped product package (dev/QA/build-only).
EXCLUDE_PREFIXES = ("Tests/", "Samples~", "Tests")
EXCLUDE_FILES = {"Editor/DevAutomation.cs"}
GUID_RE = re.compile(rb"guid:\s*([0-9a-fA-F]{32})")


def excluded(rel):
    rel = rel.replace("\\", "/")
    if "/bin/" in rel or "/obj/" in rel or rel.startswith("bin/") or rel.startswith("obj/"):
        return True
    if rel in EXCLUDE_FILES:
        return True
    for p in EXCLUDE_PREFIXES:
        if rel == p or rel.startswith(p.rstrip("/") + "/") or rel.startswith(p):
            return True
    return False


def guid_of(meta_path):
    with open(meta_path, "rb") as f:
        m = GUID_RE.search(f.read())
    return m.group(1).decode() if m else None


def add_bytes(tar, name, data):
    ti = tarfile.TarInfo(name)
    ti.size = len(data)
    ti.mode = 0o644
    ti.mtime = 0
    tar.addfile(ti, io.BytesIO(data))


def add_dir(tar, name):
    ti = tarfile.TarInfo(name)
    ti.type = tarfile.DIRTYPE
    ti.mode = 0o755
    ti.mtime = 0
    tar.addfile(ti)


def main():
    if not os.path.isdir(PKG):
        sys.exit("package folder not found: " + PKG)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)

    included, skipped = [], []
    raw = io.BytesIO()
    tar = tarfile.open(fileobj=raw, mode="w")

    for dirpath, dirnames, filenames in os.walk(PKG):
        dirnames.sort()
        for name in sorted(filenames):
            if name.endswith(".meta"):
                continue
            full = os.path.join(dirpath, name)
            rel = os.path.relpath(full, PKG).replace("\\", "/")
            if excluded(rel):
                skipped.append(rel)
                continue
            meta = full + ".meta"
            if not os.path.exists(meta):
                skipped.append(rel + " (no .meta)")
                continue
            guid = guid_of(meta)
            if not guid:
                skipped.append(rel + " (no guid)")
                continue
            pathname = DEST_PREFIX + "/" + rel
            with open(full, "rb") as f:
                data = f.read()
            with open(meta, "rb") as f:
                metadata = f.read()
            add_dir(tar, guid)
            add_bytes(tar, guid + "/pathname", (pathname + "\n").encode())
            add_bytes(tar, guid + "/asset", data)
            add_bytes(tar, guid + "/asset.meta", metadata)
            included.append(pathname)

    # folder assets (so Unity recreates the tree with stable GUIDs)
    for dirpath, dirnames, filenames in os.walk(PKG):
        dirnames.sort()
        rel = os.path.relpath(dirpath, PKG).replace("\\", "/")
        if rel == ".":
            continue
        if excluded(rel):
            continue
        meta = os.path.join(PKG, rel) + ".meta"
        if not os.path.exists(meta):
            continue
        guid = guid_of(meta)
        if not guid:
            continue
        with open(meta, "rb") as f:
            metadata = f.read()
        add_dir(tar, guid)
        add_bytes(tar, guid + "/pathname", (DEST_PREFIX + "/" + rel + "\n").encode())
        add_bytes(tar, guid + "/asset.meta", metadata)

    tar.close()
    with gzip.GzipFile(OUT, "wb", mtime=0) as gz:
        gz.write(raw.getvalue())

    print("included %d assets, skipped %d" % (len(included), len(skipped)))
    print("skipped:")
    for s in skipped:
        print("  -", s)
    print("wrote", OUT, "(%d bytes)" % os.path.getsize(OUT))


if __name__ == "__main__":
    main()
