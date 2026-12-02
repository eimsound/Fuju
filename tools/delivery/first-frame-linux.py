"""Checks that a window's first frame was drawn, from a screenshot: that it is not one flat colour but has at least 50
pixels in strong contrast (96 or more in a channel) with its most common colour, which any drawn text, edge or image
gives (as tools/delivery/first-frame.ps1 does on Windows). The most common colour's share is printed, not required: a
window full of content has less than half of it. Used by tools/delivery/e2e-linux.sh.

  python3 -I first-frame-linux.py sway <get_tree.json> <grim.ppm> <app_id>   the window of that app_id in sway's tree
  python3 -I first-frame-linux.py xwd <window.xwd>                          a window captured with xwd -id

Prints the window's size, the background's share and the number of contrasting pixels; exits 1 if the frame is empty.
"""
import json
import struct
import sys
from collections import Counter


def read_ppm(path):
    data = open(path, "rb").read()
    tokens, position = [], 0
    while len(tokens) < 4:
        while data[position:position + 1].isspace():
            position += 1
        if data[position:position + 1] == b"#":
            while data[position:position + 1] != b"\n":
                position += 1
            continue
        start = position
        while not data[position:position + 1].isspace():
            position += 1
        tokens.append(data[start:position])
    position += 1
    if tokens[0] != b"P6" or tokens[3] != b"255":
        raise SystemExit("not an 8-bit binary PPM")
    width, height = int(tokens[1]), int(tokens[2])
    return width, height, 3, data[position:position + width * height * 3]


def read_xwd(path):
    data = open(path, "rb").read()
    fields = struct.unpack(">25I", data[:100])
    header_size, depth, width, height = fields[0], fields[3], fields[4], fields[5]
    bits_per_pixel, bytes_per_line, colours = fields[11], fields[12], fields[19]
    if bits_per_pixel != 32:
        raise SystemExit("expected 32 bits per pixel, got %d (depth %d)" % (bits_per_pixel, depth))
    start = header_size + colours * 12
    rows = [data[start + y * bytes_per_line:start + y * bytes_per_line + width * 4] for y in range(height)]
    # Keep three channels (the order does not matter for the check).
    pixels = bytearray()
    for row in rows:
        for x in range(width):
            pixels += row[x * 4:x * 4 + 3]
    return width, height, 3, bytes(pixels)


def find_view(node, app_id):
    if node.get("app_id") == app_id:
        return node
    for child in node.get("nodes", []) + node.get("floating_nodes", []):
        found = find_view(child, app_id)
        if found:
            return found
    return None


def check(width, height, channels, pixels, rect):
    x0, y0, w, h = rect
    samples = []
    for y in range(max(0, y0), min(height, y0 + h)):
        row = (y * width) * channels
        for x in range(max(0, x0), min(width, x0 + w)):
            i = row + x * channels
            samples.append(pixels[i:i + 3])
    if not samples:
        raise SystemExit("the window lies outside the screenshot")
    background, count = Counter(samples).most_common(1)[0]
    share = count / len(samples)
    contrast = sum(1 for p in samples if max(abs(p[c] - background[c]) for c in range(3)) >= 96)
    print("%dx%d, background %s over %.0f%%, %d contrasting pixels" % (w, h, bytes(background).hex(), share * 100, contrast))
    if contrast < 50:
        raise SystemExit("the window has no drawn frame")


def main():
    if sys.argv[1] == "sway":
        tree = json.load(open(sys.argv[2]))
        view = find_view(tree, sys.argv[4])
        if view is None:
            raise SystemExit("no window with app_id " + sys.argv[4])
        # The content of the view (sway's window_rect is relative to the container's rect).
        r, wr = view["rect"], view["window_rect"]
        rect = (r["x"] + wr["x"], r["y"] + wr["y"], wr["width"], wr["height"])
        check(*read_ppm(sys.argv[3]), rect)
    elif sys.argv[1] == "xwd":
        width, height, channels, pixels = read_xwd(sys.argv[2])
        check(width, height, channels, pixels, (0, 0, width, height))
    else:
        raise SystemExit(__doc__)


main()
