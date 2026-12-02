"""Inserts an EXIF APP1 segment holding only an orientation tag into a JPEG file, after its SOI marker.

    python3 -I tools/images/exif_orientation.py <file.jpg> <orientation 1-8> [II|MM]

ImageMagick 7 does not write EXIF for -orient when the image has no EXIF profile, so make-corpus.sh adds it
with this. The byte order alternates in the corpus so that decoders are tested with both.
"""
import struct
import sys

path, orientation = sys.argv[1], int(sys.argv[2])
order = sys.argv[3] if len(sys.argv) > 3 else "MM"
e = "<" if order == "II" else ">"
# TIFF header, IFD0 at offset 8 with one entry (0x0112 SHORT 1 value), next IFD 0.
tiff = order.encode() + struct.pack(e + "HI", 42, 8)
tiff += struct.pack(e + "H", 1) + struct.pack(e + "HHI", 0x0112, 3, 1) + struct.pack(e + "HH", orientation, 0)
tiff += struct.pack(e + "I", 0)
payload = b"Exif\0\0" + tiff
segment = b"\xff\xe1" + struct.pack(">H", len(payload) + 2) + payload
with open(path, "rb") as f:
    data = f.read()
assert data[:2] == b"\xff\xd8", "not a JPEG"
with open(path, "wb") as f:
    f.write(data[:2] + segment + data[2:])
