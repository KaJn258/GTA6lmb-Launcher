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
import zlib
from io import BytesIO
from pathlib import Path

OLD = "GTA6lmb-1.2.3.4-setup.exe"
PATCH = "GTA6lmb-1.2.4.0-patch.exe"
NEW = "GTA6lmb-1.2.4.0-setup.exe"
HASH = {
    OLD: "97069635fc3fc23aa9b83a4b36779cc92d1d063bcb780257764a74a7fae8907c",
    PATCH: "d54c4a86307fee28070019f5738059611a2fc95aff301dba1f5c3cc4cd7f2241",
    NEW: "0daa25c208465ca08b7681dec1a3e93497df5dca4881b85b2e1a804a9ded22dc",
}
# .NET manifest resource offsets in these exact builds, excluding the surrounding PE.
BOUNDS = {OLD: (2184020, 70856), PATCH: (16268, 79124), NEW: (2184060, 71121)}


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


def deflate(data):
    c = zlib.compressobj(5, zlib.DEFLATED, -15)
    return c.compress(data) + c.flush()


def layout(old, patch, new):
    head, archive, tail = new
    recipe = []
    fragments = [xor(head, old[0]), xor(tail[::-1], old[2][::-1])]
    cursor = 0
    for entry in archive.infolist():
        start, data = body(archive, entry)
        archive.fp.seek(cursor)
        header = archive.fp.read(start - cursor)
        fragments.append(header)
        cursor = start + len(data)
        for source, z in enumerate((old[1], patch[1])):
            if entry.filename not in z.NameToInfo:
                continue
            same = z.getinfo(entry.filename)
            if same.CRC != entry.CRC:
                continue
            if body(z, same)[1] == data:
                recipe.append([len(header), source, same.header_offset])
                break
            if deflate(z.read(same)) == data:
                recipe.append([len(header), source + 2, same.header_offset])
                break
        else:
            # Fresh-install defaults are deliberately omitted from the upgrade.
            if entry.filename != "options.ini":
                raise ValueError("Unexpected literal file: " + entry.filename)
            fragments.append(data)
            recipe.append([len(header), 4, len(data)])
    archive.fp.seek(cursor)
    fragments.append(archive.fp.read())
    raw = json.dumps(recipe, separators=(",", ":")).encode() + b"\n" + b"".join(fragments)
    return base64.b64encode(lzma.compress(raw)).decode("ascii")


def assemble(old, patch, text, target):
    raw = lzma.decompress(base64.b64decode(text, validate=True), memlimit=64 << 20)
    instructions, fragments = raw.split(b"\n", 1)
    recipe = json.loads(instructions)
    stream = BytesIO(fragments)
    entries = [{e.header_offset: e for e in z.infolist()} for z in (old[1], patch[1])]
    head_size, tail_size = BOUNDS[NEW]
    with target.open("xb") as f:
        f.write(xor(stream.read(head_size), old[0]))
        tail = xor(stream.read(tail_size), old[2][::-1])[::-1]
        for header_size, source, key in recipe:
            f.write(stream.read(header_size))
            if source == 4:
                f.write(stream.read(key))
                continue
            i = source % 2
            z = (old[1], patch[1])[i]
            entry = entries[i][key]
            f.write(body(z, entry)[1] if source < 2 else deflate(z.read(entry)))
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
