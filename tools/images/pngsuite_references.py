"""Writes the PNG decoder tests' reference pixels, from decoders that are not Fuju's.

    python3 -I tools/images/pngsuite_references.py

tests/data/pngsuite/references-raw.bin.gz
    ImageMagick 7 (libpng), colour management off: for every PngSuite file that is a valid PNG, the stored
    pixels as 8-bit straight RGBA (`magick <file> -depth 8 RGBA:-`; ImageMagick records gAMA, cHRM and iCCP as
    metadata and does not apply them). The PNG decoder's tests compare its unconverted output with these.

tests/data/pngsuite/references-srgb.bin.gz
    ImageIO through tools/images/imageio_reference.swift (compiled and run here): the files with colour chunks
    (gAMA, cHRM, iCCP) drawn into an 8-bit sRGB bitmap, premultiplied RGBA, rendering intent perceptual as
    ImageIO chooses. The tests compare the decoder's converted output with these within a tolerance.

Both files are gzip streams of records: the file name in ASCII, a zero byte, width and height as little-endian
uint32, then width * height * 4 bytes.
"""
import gzip
import os
import struct
import subprocess
import sys
import tempfile

root = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
suite = os.path.join(root, "tests", "data", "pngsuite")
extra = os.path.join(suite, "extra")
names = sorted(n for n in os.listdir(suite) if n.endswith(".png") and not n.startswith("x") and n != "PngSuite.png")
extras = sorted(n for n in os.listdir(extra) if n.endswith(".png")) if os.path.isdir(extra) else []


def size_of(path):
    out = subprocess.run(["magick", "identify", "-format", "%w %h\n", path], check=True, capture_output=True, text=True).stdout
    w, h = out.split("\n")[0].split()
    return int(w), int(h)


def raw(path):
    w, h = size_of(path)
    data = subprocess.run(["magick", path + "[0]", "-depth", "8", "RGBA:-"], check=True, capture_output=True).stdout
    assert len(data) == w * h * 4, path
    return w, h, data


def write(target, records):
    with gzip.GzipFile(target, "wb", 9, mtime=0) as f:
        for name, w, h, data in records:
            f.write(name.encode("ascii") + b"\0" + struct.pack("<II", w, h) + data)


records = []
for n in names:
    w, h, data = raw(os.path.join(suite, n))
    records.append((n, w, h, data))
for n in extras:
    w, h, data = raw(os.path.join(extra, n))
    records.append(("extra/" + n, w, h, data))
write(os.path.join(suite, "references-raw.bin.gz"), records)

# Colour-managed references from ImageIO: every suite file (nearly all carry gAMA) and the iCCP files.
managed = list(names) + ["extra/" + n for n in extras if n.startswith("iccp")]
with tempfile.TemporaryDirectory() as tmp:
    tool = os.path.join(tmp, "imageio_reference")
    subprocess.run(["swiftc", "-O", os.path.join(root, "tools", "images", "imageio_reference.swift"), "-o", tool], check=True)
    srgb = []
    for n in managed:
        path = os.path.join(suite, n)
        out = subprocess.run([tool, path], check=True, capture_output=True).stdout
        w, h = struct.unpack("<II", out[:8])
        assert len(out) == 8 + w * h * 4, n
        srgb.append((n, w, h, out[8:]))
    write(os.path.join(suite, "references-srgb.bin.gz"), srgb)
print(len(records), "raw references,", len(managed), "sRGB references")
