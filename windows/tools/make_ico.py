#!/usr/bin/env python3
"""Generate a standard multi-size Windows .ico from the shared launcher PNG.

Uses only the Python standard library so it works without Pillow or numpy.
Input: android/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png (or xxhdpi).
Output: windows/MenheraChanPet/Assets/app.ico
"""

from __future__ import annotations

import os
import struct
import sys
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "android", "app", "src", "main", "res", "mipmap-xxxhdpi", "ic_launcher.png")
DST = os.path.join(ROOT, "windows", "MenheraChanPet", "Assets", "app.ico")
SIZES = (256, 128, 64, 48, 32, 16)


def read_png_rgba(path: str) -> tuple[int, int, bytearray]:
    data = open(path, "rb").read()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a PNG file")
    pos = 8
    idat = bytearray()
    w = h = 0
    bit_depth = color_type = 0
    while pos < len(data):
        length = struct.unpack(">I", data[pos:pos + 4])[0]
        kind = data[pos + 4:pos + 8]
        chunk = data[pos + 8:pos + 8 + length]
        pos += 12 + length
        if kind == b"IHDR":
            w, h, bit_depth, color_type = struct.unpack(">IIBB", chunk[:10])
        elif kind == b"IDAT":
            idat.extend(chunk)
        elif kind == b"IEND":
            break
    if bit_depth != 8 or color_type not in (2, 6):
        raise ValueError(f"unsupported PNG format: depth={bit_depth}, color={color_type}")
    bpp = 4 if color_type == 6 else 3
    stride = w * bpp
    raw = zlib.decompress(bytes(idat))
    out = bytearray(h * stride)
    prev = bytearray(stride)
    p = 0
    for y in range(h):
        filt = raw[p]
        p += 1
        line = bytearray(raw[p:p + stride])
        p += stride
        for i in range(stride):
            a = line[i - bpp] if i >= bpp else 0
            b = prev[i]
            c = prev[i - bpp] if i >= bpp else 0
            if filt == 1:
                line[i] = (line[i] + a) & 255
            elif filt == 2:
                line[i] = (line[i] + b) & 255
            elif filt == 3:
                line[i] = (line[i] + ((a + b) // 2)) & 255
            elif filt == 4:
                pp = a + b - c
                pa, pb, pc = abs(pp - a), abs(pp - b), abs(pp - c)
                pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                line[i] = (line[i] + pr) & 255
            elif filt != 0:
                raise ValueError(f"unknown PNG filter: {filt}")
        out[y * stride:(y + 1) * stride] = line
        prev = line
    rgba = bytearray(w * h * 4)
    if bpp == 4:
        rgba[:] = out
    else:
        for i in range(w * h):
            rgba[i * 4:i * 4 + 3] = out[i * 3:i * 3 + 3]
            rgba[i * 4 + 3] = 255
    return w, h, rgba


def resize_bilinear(rgba: bytearray, sw: int, sh: int, dw: int, dh: int) -> bytearray:
    out = bytearray(dw * dh * 4)
    for y in range(dh):
        sy = (y + 0.5) * sh / dh - 0.5
        y0 = max(0, min(sh - 1, int(sy)))
        y1 = max(0, min(sh - 1, y0 + 1))
        fy = max(0.0, min(1.0, sy - y0))
        for x in range(dw):
            sx = (x + 0.5) * sw / dw - 0.5
            x0 = max(0, min(sw - 1, int(sx)))
            x1 = max(0, min(sw - 1, x0 + 1))
            fx = max(0.0, min(1.0, sx - x0))
            dst = (y * dw + x) * 4
            for c in range(4):
                v00 = rgba[(y0 * sw + x0) * 4 + c]
                v10 = rgba[(y0 * sw + x1) * 4 + c]
                v01 = rgba[(y1 * sw + x0) * 4 + c]
                v11 = rgba[(y1 * sw + x1) * 4 + c]
                top = v00 * (1 - fx) + v10 * fx
                bot = v01 * (1 - fx) + v11 * fx
                out[dst + c] = int(top * (1 - fy) + bot * fy + 0.5)
    return out


def build_ico(sw: int, sh: int, rgba: bytearray, sizes: tuple[int, ...]) -> bytes:
    images: list[tuple[int, bytes]] = []
    for size in sizes:
        px = resize_bilinear(rgba, sw, sh, size, size)
        bmp = bytearray()
        for y in range(size - 1, -1, -1):
            for x in range(size):
                i = (y * size + x) * 4
                r, g, b, a = px[i], px[i + 1], px[i + 2], px[i + 3]
                bmp.extend((b, g, r, a))
        mask_row = ((size + 31) // 32) * 4
        bmp.extend(bytes(mask_row * size))
        header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, len(bmp), 0, 0, 0, 0)
        images.append((size, header + bytes(bmp)))
    entries = bytearray()
    payload = bytearray()
    offset = 6 + 16 * len(images)
    for size, blob in images:
        dim = 0 if size >= 256 else size
        entries.extend(struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(blob), offset))
        payload.extend(blob)
        offset += len(blob)
    return struct.pack("<HHH", 0, 1, len(images)) + bytes(entries) + bytes(payload)


FALLBACK = os.path.join(ROOT, "art-src", "raw", "pet_bunny.png")


def main() -> None:
    src = sys.argv[1] if len(sys.argv) > 1 else SRC
    dst = sys.argv[2] if len(sys.argv) > 2 else DST
    if not os.path.exists(src):
        if os.path.exists(dst):
            print(f"icon source missing, keep existing ICO: {dst}")
            return
        src = FALLBACK
    w, h, rgba = read_png_rgba(src)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(dst, "wb") as f:
        f.write(build_ico(w, h, rgba, SIZES))
    print(f"ICO written: {dst} ({os.path.getsize(dst)} bytes, source {w}x{h})")


if __name__ == "__main__":
    main()
