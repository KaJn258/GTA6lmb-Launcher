"""Reassemble this exact release from its two public GitHub assets and small layout metadata.
No installer is executed. All inputs and the final output are pinned by SHA-256.
"""
import base64
import hashlib
import json
import lzma
import os
import struct
import sys
import zipfile
from io import BytesIO
from pathlib import Path

OLD = "GTA6lmb-1.2.4.0-setup.exe"
PATCH = "GTA6lmb-1.2.4.1-patch.exe"
NEW = "GTA6lmb-1.2.4.1-setup.exe"
HASH = {
    OLD: "0daa25c208465ca08b7681dec1a3e93497df5dca4881b85b2e1a804a9ded22dc",
    PATCH: "cfea712c6ecac5c1988350b9f0a1a76e58ae48e970d45a1ce84e76938d4538c5",
    NEW: "1683b6a1eeff701c7ad678d1ff086042767e77c0a122e5e09390ae79abed9223",
}
# .NET manifest resource offsets in these exact builds, excluding the surrounding PE.
BOUNDS = {OLD: (2184060, 71121), PATCH: (14532, 76046), NEW: (2183972, 70936)}


def verify(path, filename):
    with path.open("rb") as f:
        if hashlib.file_digest(f, "sha256").hexdigest() != HASH[filename]:
            raise ValueError("Wrong SHA-256 for " + filename)


def load(path, filename):
    verify(path, filename)
    start, tail = BOUNDS[filename]
    with path.open("rb") as f:
        head = f.read(start)
        payload = BytesIO(f.read(path.stat().st_size - start - tail))
        return head, zipfile.ZipFile(payload), f.read()


def xor(data, previous):
    return bytes(x ^ y for x, y in zip(data, previous.ljust(len(data), b"\0")))


def body(z, entry):
    z.fp.seek(entry.header_offset + 26)
    name_size, extra_size = struct.unpack("<HH", z.fp.read(4))
    start = entry.header_offset + 30 + name_size + extra_size
    z.fp.seek(start)
    return start, z.fp.read(entry.compress_size)


def layout(old, patch, new):
    head, archive, tail = new
    recipe = []
    fragments = [xor(head, old[0]), xor(tail[::-1], old[2][::-1])]
    cursor = 0
    for entry in archive.infolist():
        start, data = body(archive, entry)
        if cursor != entry.header_offset:
            raise ValueError("Noncontiguous ZIP payload")
        cursor = start + len(data)
        for source, z in enumerate((old[1], patch[1])):
            if entry.filename not in z.NameToInfo:
                continue
            same = z.getinfo(entry.filename)
            if same.CRC != entry.CRC:
                continue
            head_at, original = body(z, same)
            if original != data or start - entry.header_offset != head_at - same.header_offset:
                continue
            recipe.append([source, z.filelist.index(same)])
            break
        else:
            raise ValueError("No identical payload: " + entry.filename)
    archive.fp.seek(cursor)
    fragments.append(archive.fp.read())
    raw = json.dumps(recipe, separators=(",", ":")).encode() + b"\n" + b"".join(fragments)
    return base64.b64encode(lzma.compress(raw)).decode("ascii")


def assemble(old, patch, text, target):
    raw = lzma.decompress(base64.b64decode(text, validate=True), memlimit=64 << 20)
    instructions, fragments = raw.split(b"\n", 1)
    recipe = json.loads(instructions)
    stream = BytesIO(fragments)
    head_size, tail_size = BOUNDS[NEW]
    with target.open("xb") as f:
        f.write(xor(stream.read(head_size), old[0]))
        tail = xor(stream.read(tail_size), old[2][::-1])[::-1]
        for source, key in recipe:
            z = (old[1], patch[1])[source]
            entry = z.filelist[key]
            start, data = body(z, entry)
            z.fp.seek(entry.header_offset)
            f.write(z.fp.read(start - entry.header_offset))
            f.write(data)
        f.write(stream.read())
        f.write(tail)
    verify(target, NEW)
    print("Verified", NEW, HASH[NEW])


if __name__ == "__main__":
    # Run with --prepare next to all three EXEs to create the manual workflow input.
    old = load(Path(OLD), OLD)
    patch = load(Path(PATCH), PATCH)
    if sys.argv[1:] == ["--prepare"]:
        text = layout(old, patch, load(Path(NEW), NEW))
        assemble(old, patch, text, Path("verified-" + NEW))
        Path("layout.txt").write_bytes(text.encode("ascii"))
        print("Layout bytes", len(text))
    elif len(sys.argv) == 1:
        assemble(old, patch, os.environ["ASSEMBLY_LAYOUT"], Path(NEW))
    else:
        raise SystemExit("Expected --prepare or no arguments")
