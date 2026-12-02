"""Writes the corpus's APNG: 16 x 16, red 100 ms, green 200 ms, blue 300 ms, whole frames, looping forever.

    python3 -I tools/images/apng.py <out.png>

Written by hand because ffmpeg's APNG muxer rounds frame delays to its time base (it gave 120, 200, 280 ms and
a fourth frame) and ImageMagick writes no per-frame delays. The first frame is the default image (IDAT).
"""
import struct
import sys
import zlib


def chunk(kind, data):
    body = kind + data
    return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)


def frame_data(rgb):
    row = b"\0" + bytes(rgb) * 16  # Filter type 0, then 16 RGBA pixels.
    return zlib.compress(row * 16, 9)


size = 16
frames = [((255, 0, 0, 255), 10), ((0, 255, 0, 255), 20), ((0, 0, 255, 255), 30)]  # Delay in 1/100 s.
out = b"\x89PNG\r\n\x1a\n"
out += chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
out += chunk(b"acTL", struct.pack(">II", len(frames), 0))
sequence = 0
for index, (rgba, delay) in enumerate(frames):
    out += chunk(b"fcTL", struct.pack(">IIIIIHHBB", sequence, size, size, 0, 0, delay, 100, 0, 0))
    sequence += 1
    data = frame_data(rgba)
    if index == 0:
        out += chunk(b"IDAT", data)
    else:
        out += chunk(b"fdAT", struct.pack(">I", sequence) + data)
        sequence += 1
out += chunk(b"IEND", b"")
with open(sys.argv[1], "wb") as f:
    f.write(out)
