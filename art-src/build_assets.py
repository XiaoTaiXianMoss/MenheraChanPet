#!/usr/bin/env python3
"""Build all Menhera-chan Pet art assets from the raw sprites in ./raw.

Outputs (written to ./out):
  pet_<key>.png / pet_<key>_blink.png   512x512 transparent sprites
  pet_sleepy.png, pet_cool.png          (blink frame == base)
  bubble_<key>.png, bubble_pat.png      660x220 speech bubbles
  ic_launcher_foreground.png            432x432 adaptive icon foreground
  ic_launcher.png / ic_launcher_round.png (mipmap sizes for the Android app)
  app_icon.png (1024x1024) / app.ico     Windows icon

Run:  python3 build_assets.py
Deps: Pillow, numpy; Noto Sans CJK Bold for bubble text.
"""

from __future__ import annotations

import os
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
RAW = os.path.join(HERE, "raw")
OUT = os.path.join(HERE, "out")

FONT_PATH = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
FONT_INDEX_SC = 2  # Noto Sans CJK SC

EXPRESSIONS = [
    ("happy", "开心", "今天也要元气满满哦！"),
    ("wink", "眨眼", "偷偷告诉你，最喜欢你啦～"),
    ("curious", "好奇", "咦？你在忙什么呀？"),
    ("surprised", "惊喜", "哇！你终于来看胡桃啦！"),
    ("sleepy", "困困", "哈欠…胡桃要打盹啦…"),
    ("bunny", "兔耳", "兔耳胡桃，蹦蹦跳跳来啦！"),
    ("love", "贴贴", "贴贴！给你一颗小心心～"),
    ("cool", "酷酷", "胡桃是桌面最靓的崽。"),
]
PAT_LINE = "呜～再摸摸胡桃嘛！"

# Expressions whose blink frame is identical to the base sprite (eyes already closed).
NO_BLINK_KEYS = {"sleepy", "cool"}

PET_SIZE = 512
BUBBLE_SIZE = (660, 220)
BUBBLE_TEXT_COLOR = (91, 59, 45)
BUBBLE_TEXT_MAX_W = 470
BUBBLE_TEXT_CENTER = (330, 83)

MIPMAP_SIZES = {
    "mdpi": 48,
    "hdpi": 72,
    "xhdpi": 96,
    "xxhdpi": 144,
    "xxxhdpi": 192,
}


# --------------------------------------------------------------------------- helpers


def ensure_dirs() -> None:
    for sub in ("drawable-nodpi", "mipmap-mdpi", "mipmap-hdpi", "mipmap-xhdpi",
                "mipmap-xxhdpi", "mipmap-xxxhdpi", "windows"):
        os.makedirs(os.path.join(OUT, sub), exist_ok=True)


def premult_resize(im: Image.Image, size: tuple[int, int]) -> Image.Image:
    """Resize straight-alpha RGBA with premultiplied filtering to avoid fringes."""
    arr = np.asarray(im.convert("RGBA")).astype(np.float32) / 255.0
    arr[..., :3] *= arr[..., 3:4]
    pm = Image.fromarray((arr * 255.0 + 0.5).astype(np.uint8), "RGBA")
    pm = pm.resize(size, Image.LANCZOS)
    out = np.asarray(pm).astype(np.float32) / 255.0
    a = out[..., 3:4]
    rgb = np.where(a > 1e-4, out[..., :3] / np.maximum(a, 1e-4), 0.0)
    res = np.concatenate([np.clip(rgb, 0, 1), a], axis=2)
    return Image.fromarray((res * 255.0 + 0.5).astype(np.uint8), "RGBA")


def premult_scale(im: Image.Image, target_h: int) -> Image.Image:
    scale = target_h / im.height
    w = max(1, round(im.width * scale))
    return premult_resize(im, (w, target_h))


def star_points(cx: float, cy: float, outer: float, inner: float, points: int = 4):
    pts = []
    for i in range(points * 2):
        ang = -math.pi / 2 + i * math.pi / points
        r = outer if i % 2 == 0 else inner
        pts.append((cx + math.cos(ang) * r, cy + math.sin(ang) * r))
    return pts


def heart_points(cx: float, cy: float, size: float, steps: int = 40):
    pts = []
    for i in range(steps):
        t = 2 * math.pi * i / steps
        x = 16 * math.sin(t) ** 3
        y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))
        pts.append((cx + x * size / 32.0, cy + y * size / 32.0))
    return pts


def make_icon_master(sprite_path: str) -> Image.Image:
    """1024x1024 rounded-square app icon in a warm pink/peach palette."""
    S = 1024
    # Diagonal gradient background.
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    t = np.clip((xx * 0.35 + yy * 0.65) / (S - 1), 0, 1)[..., None]
    top = np.array([255, 240, 231], dtype=np.float32)
    bot = np.array([255, 198, 198], dtype=np.float32)
    bg = (top * (1 - t) + bot * t).astype(np.uint8)
    base = Image.fromarray(bg, "RGB").convert("RGBA")

    layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse([520, -60, 1070, 490], fill=(255, 255, 255, 62))
    d.ellipse([-160, 560, 420, 1140], fill=(255, 255, 255, 50))
    d.ellipse([690, 700, 990, 1000], fill=(255, 150, 175, 42))
    d.ellipse([120, 120, 330, 330], fill=(255, 255, 255, 35))
    # Sparkles + dots.
    d.polygon(star_points(178, 300, 64, 20), fill=(255, 214, 120, 255))
    d.polygon(star_points(842, 352, 44, 14), fill=(255, 224, 150, 255))
    d.polygon(star_points(232, 640, 24, 8), fill=(255, 214, 120, 230))
    d.polygon(star_points(818, 606, 28, 9), fill=(255, 224, 150, 235))
    d.ellipse([742, 286, 760, 304], fill=(255, 183, 195, 255))
    d.ellipse([262, 420, 274, 432], fill=(255, 183, 195, 255))
    # Pink hearts.
    d.polygon(heart_points(146, 758, 84), fill=(255, 150, 176, 235))
    d.polygon(heart_points(886, 840, 56), fill=(255, 176, 196, 225))
    base.alpha_composite(layer)

    # Character, scaled to fill the icon nicely.
    raw = Image.open(sprite_path).convert("RGBA")
    char = premult_scale(raw, 820)
    x = (S - char.width) // 2
    y = 1024 - 46 - char.height
    base.alpha_composite(char, (x, y))

    # Rounded-square mask (transparent corners).
    mask = Image.new("L", (S * 4, S * 4), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, S * 4 - 1, S * 4 - 1], radius=228 * 4, fill=255)
    mask = mask.resize((S, S), Image.LANCZOS)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.paste(base, (0, 0), mask)
    return out


def make_foreground(sprite_path: str) -> Image.Image:
    """432x432 adaptive-icon foreground (character inside the 66% safe zone)."""
    S = 432
    canvas = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    raw = Image.open(sprite_path).convert("RGBA")
    char = premult_scale(raw, 290)
    # Centre the visible pixels of the sprite inside the safe circle.
    bbox = char.getchannel("A").getbbox()
    cx = (bbox[0] + bbox[2]) / 2 if bbox else char.width / 2
    cy = (bbox[1] + bbox[3]) / 2 if bbox else char.height / 2
    x = round(S / 2 - cx)
    y = round(S / 2 - cy)
    canvas.alpha_composite(char, (x, y))
    # A couple of tiny sparkles, kept well inside the safe zone.
    layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.polygon(star_points(118, 108, 15, 5), fill=(255, 206, 110, 255))
    d.polygon(star_points(326, 146, 11, 4), fill=(255, 214, 130, 255))
    d.polygon(heart_points(318, 322, 20), fill=(255, 150, 176, 235))
    canvas.alpha_composite(layer)
    return canvas


def make_bubble(frame: Image.Image, text: str) -> Image.Image:
    im = frame.copy()
    size = 40
    while True:
        font = ImageFont.truetype(FONT_PATH, size, index=FONT_INDEX_SC)
        probe = Image.new("L", (900, 180), 0)
        ImageDraw.Draw(probe).text((450, 90), text, font=font, fill=255, anchor="mm")
        bb = probe.getbbox()
        if bb is not None and (bb[2] - bb[0]) <= BUBBLE_TEXT_MAX_W or size <= 28:
            break
        size -= 1
    # Render mask with the right vertical centring based on the ink bounding box.
    mask = Image.new("L", im.size, 0)
    d = ImageDraw.Draw(mask)
    cx, cy = BUBBLE_TEXT_CENTER
    d.text((cx, cy), text, font=font, fill=255, anchor="mm")
    bb = mask.getbbox()
    if bb is not None:
        ink_cy = (bb[1] + bb[3]) / 2
        dy = round(cy - ink_cy)
        if dy:
            mask = Image.new("L", im.size, 0)
            d = ImageDraw.Draw(mask)
            d.text((cx, cy + dy), text, font=font, fill=255, anchor="mm")
    ink = Image.new("RGBA", im.size, BUBBLE_TEXT_COLOR + (255,))
    im.paste(ink, (0, 0), mask)
    return im


# --------------------------------------------------------------------------- main


def main() -> None:
    ensure_dirs()
    frame = Image.open(os.path.join(RAW, "bubble_frame.png")).convert("RGBA")
    assert frame.size == BUBBLE_SIZE

    # 1) Sprites + blink frames.
    for key, _name, _phrase in EXPRESSIONS:
        raw = Image.open(os.path.join(RAW, f"pet_{key}.png")).convert("RGBA")
        sprite = premult_resize(raw, (PET_SIZE, PET_SIZE))
        sprite.save(os.path.join(OUT, "drawable-nodpi", f"pet_{key}.png"))
        if key not in NO_BLINK_KEYS:
            sprite.save(os.path.join(OUT, "drawable-nodpi", f"pet_{key}_blink.png"))

    # 2) Bubbles.
    for key, _name, phrase in EXPRESSIONS:
        make_bubble(frame, phrase).save(os.path.join(OUT, "drawable-nodpi", f"bubble_{key}.png"))
    make_bubble(frame, PAT_LINE).save(os.path.join(OUT, "drawable-nodpi", "bubble_pat.png"))

    # 3) Icons.
    master = make_icon_master(os.path.join(RAW, "pet_bunny.png"))
    master.save(os.path.join(OUT, "windows", "app_icon.png"))
    master.resize((256, 256), Image.LANCZOS).save(
        os.path.join(OUT, "windows", "app.ico"),
        sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (24, 24), (16, 16)],
    )

    foreground = make_foreground(os.path.join(RAW, "pet_bunny.png"))
    foreground.save(os.path.join(OUT, "drawable-nodpi", "ic_launcher_foreground.png"))

    circle = Image.new("L", (1024 * 4, 1024 * 4), 0)
    ImageDraw.Draw(circle).ellipse([0, 0, 1024 * 4 - 1, 1024 * 4 - 1], fill=255)
    circle = circle.resize((1024, 1024), Image.LANCZOS)
    round_master = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    round_master.paste(master, (0, 0), circle)

    for density, px in MIPMAP_SIZES.items():
        d = os.path.join(OUT, f"mipmap-{density}")
        master.resize((px, px), Image.LANCZOS).save(os.path.join(d, "ic_launcher.png"))
        round_master.resize((px, px), Image.LANCZOS).save(os.path.join(d, "ic_launcher_round.png"))

    # 4) Preview sheet (not shipped).
    preview = Image.new("RGB", (4 * 360, 2 * 420), (250, 244, 236))
    dr = ImageDraw.Draw(preview)
    for i, (key, _name, _phrase) in enumerate(EXPRESSIONS):
        sprite = Image.open(os.path.join(OUT, "drawable-nodpi", f"pet_{key}.png")).convert("RGBA")
        sprite = premult_resize(sprite, (300, 300))
        bubble = Image.open(os.path.join(OUT, "drawable-nodpi", f"bubble_{key}.png")).convert("RGBA")
        bubble = premult_resize(bubble, (330, 110))
        cell_x = (i % 4) * 360
        cell_y = (i // 4) * 420
        preview.paste(bubble, (cell_x + 15, cell_y + 14), bubble)
        preview.paste(sprite, (cell_x + 30, cell_y + 118), sprite)
        dr.text((cell_x + 14, cell_y + 396), f"{i} {key}", fill=(120, 80, 60))
    preview.save(os.path.join(OUT, "preview_sheet.png"))
    print("assets written to", OUT)


if __name__ == "__main__":
    main()
