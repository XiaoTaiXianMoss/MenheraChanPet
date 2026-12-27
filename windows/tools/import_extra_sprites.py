#!/usr/bin/env python3
"""Convert selected 580x580 QQ-channel stickers into 512x512 pet sprites.

Uses only the Python standard library (PNG decode via make_ico, own PNG writer).
Usage: python import_extra_sprites.py <picked_dir>
"""

from __future__ import annotations

import os
import struct
import sys
import zlib

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_ico import read_png_rgba, resize_bilinear  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ASSETS = os.path.join(ROOT, "windows", "MenheraChanPet", "Assets")

# source index (img_NNN.png) -> sprite key
SELECTED = {
    18: "point",
    20: "cheeky",
    22: "blank",
    24: "cheerful",
    28: "hopeful",
    30: "puppy",
    34: "sulk",
    42: "spirit",
    52: "dash",
    54: "starry",
    56: "puzzled",
    58: "hello",
    60: "tired",
    62: "shy",
    72: "drowsy",
    74: "bunny_up",
    80: "hooray",
    84: "run",
}


def resize_premult(rgba: bytearray, sw: int, sh: int, dw: int, dh: int) -> bytearray:
    pm = bytearray(len(rgba))
    for i in range(0, len(rgba), 4):
        a = rgba[i + 3]
        if a == 0:
            continue
        pm[i] = rgba[i] * a // 255
        pm[i + 1] = rgba[i + 1] * a // 255
        pm[i + 2] = rgba[i + 2] * a // 255
        pm[i + 3] = a
    out = resize_bilinear(pm, sw, sh, dw, dh)
    res = bytearray(len(out))
    for i in range(0, len(out), 4):
        a = out[i + 3]
        if a == 0:
            continue
        inv = 255 / a
        res[i] = min(255, int(out[i] * inv + 0.5))
        res[i + 1] = min(255, int(out[i + 1] * inv + 0.5))
        res[i + 2] = min(255, int(out[i + 2] * inv + 0.5))
        res[i + 3] = a
    return res


def write_png(path: str, w: int, h: int, rgba: bytearray) -> None:
    raw = bytearray()
    stride = w * 4
    for y in range(h):
        raw.append(0)
        raw.extend(rgba[y * stride:(y + 1) * stride])

    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


def main() -> None:
    src_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "extra")
    os.makedirs(ASSETS, exist_ok=True)
    for idx, key in sorted(SELECTED.items()):
        src = os.path.join(src_dir, f"img_{idx:03d}.png")
        w, h, rgba = read_png_rgba(src)
        out = resize_premult(rgba, w, h, 512, 512)
        dst = os.path.join(ASSETS, f"pet_{key}.png")
        write_png(dst, 512, 512, out)
        print(f"{os.path.basename(src)} -> {os.path.basename(dst)}")


if __name__ == "__main__":
    main()
